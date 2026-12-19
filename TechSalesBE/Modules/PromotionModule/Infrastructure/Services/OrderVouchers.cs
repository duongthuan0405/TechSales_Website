using CommonModule.BusinessExceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PromotionModule.Application.Exceptions;
using PromotionModule.Application.Services;
using PromotionModule.Application.UseCases.ProcessOrderVoucher;
using PromotionModule.Contracts;
using PromotionModule.Domain.Rules;
using PromotionModule.Infrastructure.Persistence;
using PromotionModule.Infrastructure.Persistence.Models;

namespace PromotionModule.Infrastructure.Services;

internal sealed class OrderVouchers : IOrderVouchers, IOrderVoucherStore
{
    private readonly PromotionDbContext _db;
    private readonly ISender _sender;
    private readonly IExecuteAtomically _transaction;

    public OrderVouchers(PromotionDbContext db, ISender sender, IExecuteAtomically transaction)
    {
        _db = db;
        _sender = sender;
        _transaction = transaction;
    }

    public async Task<OrderVoucherSnapshot?> GetAsync(string code, CancellationToken cancellationToken = default)
    {
        string normalized = VoucherRules.NormalizeCode(code);
        var row = await _db.Vouchers.AsNoTracking().SingleOrDefaultAsync(voucher => voucher.Code == normalized, cancellationToken);
        if (row == null)
        {
            return null;
        }
        return new OrderVoucherSnapshot(row.Id, row.Code, row.IsActive, row.StartDate, row.EndDate,
            row.MaxUsage, row.UsedCount ?? 0, row.MinOrderAmount ?? 0, row.Type.ToString(), row.Value ?? 0, row.MaximumDiscountAmount);
    }

    public async Task UseAsync(Guid voucherId, Guid orderId, Guid customerId, long productAmount, long discountAmount, CancellationToken cancellationToken = default)
    {
        await _sender.Send(new ProcessOrderVoucher_UCInput(orderId, false, voucherId, customerId, productAmount, discountAmount), cancellationToken);
    }

    public async Task RestoreAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        await _sender.Send(new ProcessOrderVoucher_UCInput(orderId, true, Guid.Empty, Guid.Empty, 0, 0), cancellationToken);
    }

    public async Task ExecuteAsync(ProcessOrderVoucher_UCInput input, CancellationToken cancellationToken)
    {
        await _transaction.ExecuteAtomicallyAsync(async () =>
        {
            await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({input.OrderId.ToString()}, 732))", cancellationToken);
            var use = await _db.OrderVouchers.AsNoTracking().SingleOrDefaultAsync(row => row.OrderId == input.OrderId, cancellationToken);
            if (input.Restore && (use == null || use.Restored))
            {
                return true;
            }
            if (!input.Restore && use != null)
            {
                if (use.Restored || use.VoucherId != input.VoucherId || use.CustomerId != input.CustomerId
                    || use.ProductAmount != input.ProductAmount || use.DiscountAmount != input.DiscountAmount)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, VoucherUsageMessage.Conflict);
                }
                return true;
            }

            Guid voucherId = input.Restore ? use!.VoucherId : input.VoucherId;
            VoucherDbModel? voucher = await _db.Vouchers.FromSqlInterpolated($"SELECT * FROM promotion.\"Voucher\" WHERE \"Id\" = {voucherId} FOR UPDATE")
                .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            if (voucher == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, VoucherUsageMessage.NotFound);
            }
            int used = voucher.UsedCount ?? 0;
            if (input.Restore)
            {
                if (used <= 0)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, VoucherUsageMessage.Conflict);
                }
                await _db.Vouchers.Where(row => row.Id == voucherId).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UsedCount, used - 1), cancellationToken);
                await _db.OrderVouchers.Where(row => row.OrderId == input.OrderId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Restored, true), cancellationToken);
            }
            else
            {
                long expected = VoucherUsageRules.GetDiscount(voucher.IsActive, voucher.StartDate, voucher.EndDate,
                    voucher.MaxUsage, used, voucher.MinOrderAmount ?? 0, voucher.Type, voucher.Value, input.ProductAmount, DateTimeOffset.UtcNow, voucher.MaximumDiscountAmount);
                if (input.DiscountAmount != expected)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, VoucherUsageMessage.Conflict);
                }
                await _db.Vouchers.Where(row => row.Id == voucherId).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UsedCount, used + 1), cancellationToken);
                _db.OrderVouchers.Add(new OrderVoucherDbModel
                {
                    OrderId = input.OrderId, VoucherId = voucherId, CustomerId = input.CustomerId,
                    ProductAmount = input.ProductAmount, DiscountAmount = input.DiscountAmount
                });
            }
            return true;
        }, cancellationToken);
    }
}
