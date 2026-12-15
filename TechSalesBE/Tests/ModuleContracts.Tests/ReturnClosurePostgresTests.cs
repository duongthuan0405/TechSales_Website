using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.UseCases.CancelReturnTicket;
using AfterSaleModule.Application.UseCases.CreateReturnTicket;
using AfterSaleModule.Application.UseCases.ReviewReturnTicket;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using CommonModule.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using PostgresStore = ModuleContracts.Tests.ReturnIntakePostgresTests.PostgresStore;

namespace ModuleContracts.Tests;

public sealed class ReturnClosurePostgresTests
{
    [RealContractsPostgresFact]
    public async Task Concurrent_cancel_and_review_cannot_both_commit()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        CreateReturnTicket_UCOutput ticket = await store.CreateTicketAsync(false);
        await using AsyncServiceScope holdScope = store.Services.CreateAsyncScope();
        IAfterSaleTicketTransaction transaction = holdScope.ServiceProvider.GetRequiredService<IAfterSaleTicketTransaction>();
        TaskCompletionSource<bool> entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<bool> holding = transaction.ExecuteAsync(ticket.Id, async () =>
        {
            entered.TrySetResult(true);
            return await release.Task;
        }, CancellationToken.None);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        async Task<bool> ActAsync(bool cancel)
        {
            await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            try
            {
                if (cancel)
                {
                    await sender.Send(new CancelReturnTicket_UCInput(Guid.NewGuid(), ticket.Id, "Khách đổi ý", true));
                }
                else
                {
                    await sender.Send(new ReviewReturnTicket_UCInput(Guid.NewGuid(), ticket.Id, ticket.Items.Select(item =>
                        new ReturnReviewRequestItem(item.Id, "ACCEPTED", "Đã kiểm tra", "DAMAGED")).ToList()));
                }
                return true;
            }
            catch (DomainException error)
            {
                Assert.Equal(AfterSaleModule.Domain.Exceptions.DomainExceptionCode.InvalidReturnState, error.Code);
                return false;
            }
        }
        Task<bool> cancelling = ActAsync(true);
        Task<bool> reviewing = ActAsync(false);
        try
        {
            await store.WaitForLockAsync(ticketLock: true);
            Assert.False(cancelling.IsCompleted);
            Assert.False(reviewing.IsCompleted);
        }
        finally
        {
            release.TrySetResult(true);
            await holding.WaitAsync(TimeSpan.FromSeconds(10));
        }
        bool[] results = await Task.WhenAll(cancelling, reviewing).WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Single(results, success => success);
        await using AsyncServiceScope verify = store.Services.CreateAsyncScope();
        var stored = await verify.ServiceProvider.GetRequiredService<AfterSaleDbContext>().ReturnTickets.Include(row => row.Items).SingleAsync();
        if (stored.Status == ReturnTicketStatus.CANCELLED)
        {
            Assert.NotNull(stored.CancelledAt);
            Assert.Null(stored.ReviewedAt);
            Assert.All(stored.Items, item =>
            {
                Assert.Equal(ReturnItemDecision.PENDING, item.Decision);
                Assert.NotNull(item.ReturnedToCustomerAt);
            });
        }
        else
        {
            Assert.Equal(ReturnTicketStatus.PROCESSING, stored.Status);
            Assert.NotNull(stored.ReviewedAt);
            Assert.Null(stored.CancelledAt);
            Assert.All(stored.Items, item => Assert.Null(item.ReturnedToCustomerAt));
        }
    }
}
