using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.UseCases.CreateReturnTicket;
using AfterSaleModule.Application.UseCases.ReviewReturnTicket;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using CommonModule.BusinessExceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using PostgresStore = ModuleContracts.Tests.ReturnIntakePostgresTests.PostgresStore;

namespace ModuleContracts.Tests;

public sealed class ReturnReviewPostgresTests
{
    [RealContractsPostgresFact]
    public async Task Concurrent_identical_reviews_wait_and_keep_original_approval_and_audit()
    {
        await ConcurrentReviewAsync(changeSecond: false);
    }

    [RealContractsPostgresFact]
    public async Task Concurrent_different_reviews_wait_then_report_conflict_without_overwriting()
    {
        await ConcurrentReviewAsync(changeSecond: true);
    }

    private static async Task ConcurrentReviewAsync(bool changeSecond)
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        CreateReturnTicket_UCOutput ticket = await store.CreateTicketAsync(false);
        store.Data.PauseFirstPrice = true;
        ReviewReturnTicket_UCInput firstInput = Input(ticket);
        Task<ReviewReturnTicket_UCOutput> first = ReviewAsync(store, firstInput);
        try
        {
            await store.Data.PriceEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            ReviewReturnTicket_UCInput nextInput = Input(ticket);
            if (changeSecond)
            {
                nextInput.Items[0] = nextInput.Items[0] with { StockDisposition = "DAMAGED" };
            }
            Task<ReviewReturnTicket_UCOutput> second = ReviewAsync(store, nextInput);
            await store.WaitForLockAsync(ticketLock: true);
            Assert.False(second.IsCompleted);
            store.Data.ReleasePrice.TrySetResult(true);
            ReviewReturnTicket_UCOutput approved = await first.WaitAsync(TimeSpan.FromSeconds(10));
            if (changeSecond)
            {
                BusinessException conflict = await Assert.ThrowsAsync<BusinessException>(() => second.WaitAsync(TimeSpan.FromSeconds(10)));
                Assert.Equal(BusinessExceptionCode.CONFLICT, conflict.Code);
            }
            else
            {
                ReviewReturnTicket_UCOutput retry = await second.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.Equal(approved.ReviewedBy, retry.ReviewedBy);
                Assert.Equal(approved.ReviewedAt, retry.ReviewedAt);
                Assert.Equal(approved.Items, retry.Items);
            }
            Assert.Equal(1, store.Data.PriceReads);
            await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
            var stored = await scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>().ReturnTickets.Include(row => row.Items).SingleAsync();
            Assert.Equal(ReturnTicketStatus.PROCESSING, stored.Status);
            Assert.Equal(firstInput.ActorId, stored.ReviewedBy);
            Assert.All(stored.Items, item => Assert.Equal(ReturnStockDisposition.IN_STOCK, item.StockDisposition));
        }
        finally
        {
            store.Data.ReleasePrice.TrySetResult(true);
        }
    }

    [RealContractsPostgresFact]
    public async Task Review_sql_rollback_leaves_checking_and_cancelled_lock_wait_releases_cleanly()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        CreateReturnTicket_UCOutput ticket = await store.CreateTicketAsync(false);
        store.SaveFailure.FailAfterSave = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReviewAsync(store, Input(ticket)));
        await using (AsyncServiceScope scope = store.Services.CreateAsyncScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>().ReturnTickets.Include(row => row.Items).SingleAsync();
            Assert.Equal(ReturnTicketStatus.CHECKING, stored.Status);
            Assert.Null(stored.ReviewedAt);
            Assert.All(stored.Items, item => Assert.Null(item.RefundAmount));
        }
        store.SaveFailure.FailAfterSave = false;
        await using AsyncServiceScope lockScope = store.Services.CreateAsyncScope();
        IAfterSaleTicketTransaction transaction = lockScope.ServiceProvider.GetRequiredService<IAfterSaleTicketTransaction>();
        TaskCompletionSource<bool> entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<bool> holding = transaction.ExecuteAsync(ticket.Id, async () =>
        {
            entered.TrySetResult(true);
            return await release.Task;
        }, CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Task<ReviewReturnTicket_UCOutput> waiting = ReviewAsync(store, Input(ticket), cancellation.Token);
            await store.WaitForLockAsync(ticketLock: true);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }
        finally
        {
            cancellation.Cancel();
            release.TrySetResult(true);
            await holding.WaitAsync(TimeSpan.FromSeconds(10));
        }
        Assert.Equal("PROCESSING", (await ReviewAsync(store, Input(ticket)).WaitAsync(TimeSpan.FromSeconds(10))).Status);
    }

    private static ReviewReturnTicket_UCInput Input(CreateReturnTicket_UCOutput ticket)
    {
        return new ReviewReturnTicket_UCInput(Guid.NewGuid(), ticket.Id, ticket.Items.Select(item =>
            new ReturnReviewRequestItem(item.Id, "ACCEPTED", "Đã kiểm tra", "IN_STOCK")).ToList());
    }

    private static async Task<ReviewReturnTicket_UCOutput> ReviewAsync(PostgresStore store, ReviewReturnTicket_UCInput input,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(input, cancellationToken);
    }
}
