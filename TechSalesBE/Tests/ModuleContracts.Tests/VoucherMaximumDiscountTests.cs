using CommonModule.Domain.Exceptions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Domain.Rules;
using OrderingModule.Domain.ValueObjects;
using PromotionModule.Domain.Entities;
using PromotionModule.Domain.Enums;
using PromotionModule.Domain.Rules;
using PromotionModule.Infrastructure.Persistence;
using PromotionModule.Infrastructure.Repositories;
using PromotionModule.Infrastructure.Services;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class VoucherMaximumDiscountTests
{
    [Theory]
    [InlineData(1_000_000L, 200_000L, 100_000L)]
    [InlineData(2_000_000L, 200_000L, 200_000L)]
    [InlineData(5_000_000L, 200_000L, 200_000L)]
    [InlineData(5_000_000, null, 500_000)]
    public async Task Stored_cap_reaches_order_and_matches_promotion_usage(long amount, long? cap, long expected)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new PromotionDbContext(new DbContextOptionsBuilder<PromotionDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var repository = new VoucherRepository(db);
        var now = DateTimeOffset.UtcNow;
        var voucher = Voucher.Create("SAVE10", "PERCENT", 10, null, 500_000, null, null, now, cap);
        await repository.SaveAsync(voucher, default);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(cap, (await repository.GetByIdAsync(voucher.Id, false, default))!.MaximumDiscountAmount);
        var provider = new OrderVouchers(db, null!, null!);
        var adapter = new OrderingPromotionsAdapter(provider);
        var source = (await adapter.GetVoucherAsync("SAVE10", default))!;
        Assert.Equal(cap, source.MaximumDiscountAmount);
        var policy = new CheckoutVoucher(source.Id, source.IsActive, source.StartsAt, source.EndsAt,
            source.RemainingUses, source.MinimumProductAmount, source.DiscountKind, source.DiscountValue,
            source.MaximumDiscountAmount, source.Scope);
        Assert.Equal(expected, CheckoutRules.GetDiscount(policy, amount, 35_000, now));
        Assert.Equal(expected, VoucherUsageRules.GetDiscount(true, null, null, null, 0,
            500_000, VoucherType.PERCENT, 10, amount, now, cap));

        var restored = (await repository.GetByIdAsync(voucher.Id, false, default))!;
        restored.Update("SAVE10", "PERCENT", 10, null, 500_000, null, null, now, 50_000);
        await repository.SaveAsync(restored, default);
        await db.SaveChangesAsync();
        Assert.Equal(50_000, (await provider.GetAsync("SAVE10"))!.MaximumDiscountAmount);
        restored.Update("SAVE10", "PERCENT", 10, null, 500_000, null, null, now, null);
        await repository.SaveAsync(restored, default);
        await db.SaveChangesAsync();
        Assert.Null((await provider.GetAsync("SAVE10"))!.MaximumDiscountAmount);
    }

    [Theory]
    [InlineData("PERCENT", 0)]
    [InlineData("PERCENT", -1)]
    [InlineData("FIXED", 200_000)]
    public void Invalid_cap_is_rejected_by_definition_and_usage(string type, long cap)
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<DomainException>(() => Voucher.Create("SAVE", type, 10, null, null, null, null, now, cap));
        Assert.Throws<DomainException>(() => VoucherUsageRules.GetDiscount(true, null, null, null, 0,
            0, Enum.Parse<VoucherType>(type), 10, 1_000_000, now, cap));
    }

    [Fact]
    public void Cap_does_not_bypass_minimum_order_and_large_amount_does_not_overflow()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<DomainException>(() => VoucherUsageRules.GetDiscount(true, null, null, null, 0,
            500_000, VoucherType.PERCENT, 10, 499_999, now, 200_000));
        Assert.Equal(200_000, VoucherUsageRules.GetDiscount(true, null, null, null, 0,
            0, VoucherType.PERCENT, 100, long.MaxValue, now, 200_000));
    }
}
