using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.UseCases.ApproveRepairQuote;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MediatR;
using Npgsql;
using Xunit;
using PostgresStore = ModuleContracts.Tests.ReturnIntakePostgresTests.PostgresStore;

namespace ModuleContracts.Tests;

public sealed class RepairTicketTransactionPostgresTests
{
    [RealContractsPostgresFact]
    public async Task Repair_transaction_locks_repair_header_and_distinguishes_lock_kind()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        Guid repairTicketId = Guid.NewGuid();
        await using (AsyncServiceScope seedScope = store.Services.CreateAsyncScope())
        {
            AfterSaleDbContext db = seedScope.ServiceProvider.GetRequiredService<AfterSaleDbContext>();
            db.RepairTickets.Add(new RepairTicketDbModel
            {
                Id = repairTicketId,
                CustomerId = Guid.NewGuid(),
                ContactName = "Người mang máy",
                ContactPhone = "0901234567",
                CreatedBy = Guid.NewGuid(),
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        TaskCompletionSource<bool> firstEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> releaseFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> secondEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task first = ExecuteHoldingRepairLockAsync(store, repairTicketId, firstEntered, releaseFirst.Task);
        try
        {
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Task second = ExecuteRepairAsync(store, repairTicketId, secondEntered);
            await WaitForRepairRowLockAsync(store);
            Assert.False(secondEntered.Task.IsCompleted);
            releaseFirst.TrySetResult(true);
            await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(secondEntered.Task.IsCompletedSuccessfully);
        }
        finally
        {
            releaseFirst.TrySetResult(true);
            await first.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [RealContractsPostgresFact]
    public async Task Concurrent_quote_approvals_keep_one_persisted_actor_and_timestamp()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        Guid repairTicketId = Guid.NewGuid();
        Guid repairTicketItemId = Guid.NewGuid();
        await using (AsyncServiceScope seedScope = store.Services.CreateAsyncScope())
        {
            AfterSaleDbContext db = seedScope.ServiceProvider.GetRequiredService<AfterSaleDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            db.RepairTickets.Add(new RepairTicketDbModel
            {
                Id = repairTicketId,
                CustomerId = Guid.NewGuid(),
                ContactName = "Người mang máy",
                ContactPhone = "0901234567",
                CreatedBy = Guid.NewGuid(),
                CreatedAt = now,
                UpdatedAt = now,
                Items = new List<RepairTicketItemDbModel>
                {
                    new RepairTicketItemDbModel
                    {
                        Id = repairTicketItemId,
                        RepairTicketId = repairTicketId,
                        OrderId = Guid.NewGuid(),
                        ProductId = Guid.NewGuid(),
                        SerialNumber = "APPROVE-POSTGRES-1",
                        Status = RepairTicketItemStatus.CHECKING,
                        ProblemDescription = "Không lên nguồn",
                        ReceivedCondition = "Có vết xước nhẹ",
                        RepairType = RepairType.REPAIR,
                        CheckingResult = "Lỗi nguồn",
                        SolutionDescription = "Thay cụm nguồn",
                        TotalAmount = 125000,
                        UpdatedAt = now
                    }
                }
            });
            await db.SaveChangesAsync();
        }

        TaskCompletionSource<bool> lockEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> releaseLock = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task blocker = HoldRepairLockAsync(store, repairTicketId, lockEntered, releaseLock.Task);
        Guid firstActor = Guid.NewGuid();
        Guid secondActor = Guid.NewGuid();
        try
        {
            await lockEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Task<ApproveRepairQuote_UCOutput> first = SendApprovalAsync(store, firstActor,
                repairTicketId, repairTicketItemId);
            await WaitForRepairRowLockAsync(store);
            Task<ApproveRepairQuote_UCOutput> second = SendApprovalAsync(store, secondActor,
                repairTicketId, repairTicketItemId);

            releaseLock.TrySetResult(true);
            ApproveRepairQuote_UCOutput[] results = await Task.WhenAll(first, second)
                .WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(results[0].CustomerApprovedAt, results[1].CustomerApprovedAt);
            Assert.Equal(results[0].CustomerApprovalRecordedBy, results[1].CustomerApprovalRecordedBy);
            Assert.Contains(results[0].CustomerApprovalRecordedBy, new[] { firstActor, secondActor });

            await using AsyncServiceScope verifyScope = store.Services.CreateAsyncScope();
            AfterSaleDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<AfterSaleDbContext>();
            RepairTicketItemDbModel storedItem = await verifyDb.RepairTicketItems
                .SingleAsync(item => item.Id == repairTicketItemId);
            Assert.Equal(results[0].CustomerApprovedAt, storedItem.CustomerApprovedAt);
            Assert.Equal(results[0].CustomerApprovalRecordedBy, storedItem.CustomerApprovalRecordedBy);
            Assert.Equal(RepairTicketItemStatus.CHECKING, storedItem.Status);
        }
        finally
        {
            releaseLock.TrySetResult(true);
            await blocker.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private static async Task ExecuteHoldingRepairLockAsync(PostgresStore store, Guid ticketId,
        TaskCompletionSource<bool> entered, Task release)
    {
        await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
        IAfterSaleTicketTransaction transaction = scope.ServiceProvider.GetRequiredService<IAfterSaleTicketTransaction>();
        await transaction.ExecuteRepairAsync(ticketId, async () =>
        {
            transaction.EnsureRepairLocked(ticketId);
            Assert.Throws<InvalidOperationException>(() => transaction.EnsureLocked(ticketId));
            entered.TrySetResult(true);
            await release;
            return true;
        }, CancellationToken.None);
    }

    private static async Task ExecuteRepairAsync(PostgresStore store, Guid ticketId,
        TaskCompletionSource<bool> entered)
    {
        await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
        IAfterSaleTicketTransaction transaction = scope.ServiceProvider.GetRequiredService<IAfterSaleTicketTransaction>();
        await transaction.ExecuteRepairAsync(ticketId, () =>
        {
            transaction.EnsureRepairLocked(ticketId);
            entered.TrySetResult(true);
            return Task.FromResult(true);
        }, CancellationToken.None);
    }

    private static async Task HoldRepairLockAsync(PostgresStore store, Guid ticketId,
        TaskCompletionSource<bool> entered, Task release)
    {
        await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
        IAfterSaleTicketTransaction transaction = scope.ServiceProvider.GetRequiredService<IAfterSaleTicketTransaction>();
        await transaction.ExecuteRepairAsync(ticketId, async () =>
        {
            transaction.EnsureRepairLocked(ticketId);
            entered.TrySetResult(true);
            await release;
            return true;
        }, CancellationToken.None);
    }

    private static async Task<ApproveRepairQuote_UCOutput> SendApprovalAsync(PostgresStore store,
        Guid actorId, Guid ticketId, Guid itemId)
    {
        await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        return await sender.Send(new ApproveRepairQuote_UCInput(actorId, ticketId, itemId),
            CancellationToken.None);
    }

    private static async Task WaitForRepairRowLockAsync(PostgresStore store)
    {
        await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
        IConfiguration configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        string connectionString = configuration["AFTERSALE:DbConnectionString"]!;
        await using NpgsqlConnection observer = new NpgsqlConnection(connectionString);
        await observer.OpenAsync();
        await using NpgsqlCommand query = new NpgsqlCommand("""
            SELECT EXISTS (SELECT FROM pg_stat_activity
                WHERE datname = current_database()
                    AND wait_event_type = 'Lock'
                    AND query LIKE '%RepairTicket%FOR UPDATE%')
            """, observer);
        using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!Equals(await query.ExecuteScalarAsync(timeout.Token), true))
        {
            await Task.Delay(20, timeout.Token);
        }
    }
}
