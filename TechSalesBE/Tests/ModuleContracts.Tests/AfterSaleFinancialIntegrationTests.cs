using AfterSaleModule.Application.Ports;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class AfterSaleFinancialIntegrationTests
{
    [Theory]
    [InlineData("success", true)]
    [InlineData("pending", false)]
    [InlineData("failed", false)]
    [InlineData("wrong-ticket", false)]
    [InlineData("wrong-order", false)]
    [InlineData("cancellation", false)]
    [InlineData("short", false)]
    [InlineData("inventory-missing", false)]
    [InlineData("source-failure", false)]
    [InlineData("handover-missing", false)]
    public async Task Return_completion_requires_real_refund_for_exact_ticket_and_finished_goods(string scenario, bool completed)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync(services =>
        {
            if (scenario == "source-failure")
            {
                services.AddScoped<IAfterSaleFinancialStatus, UnavailableFinances>();
            }
        });
        Guid ticket = Guid.NewGuid();
        Guid order = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            ReturnTicketDbModel row = new ReturnTicketDbModel
            {
                Id = ticket, OrderId = order, CustomerId = Guid.NewGuid(), CreatedBy = Guid.NewGuid(),
                ContactName = "Contact", ContactPhone = "0900000000", ReasonDescription = "Return",
                Status = ReturnTicketStatus.PROCESSING, ReviewedBy = Guid.NewGuid(), ReviewedAt = now,
                CreatedAt = now, UpdatedAt = now
            };
            row.Items.Add(new ReturnTicketItemDbModel
            {
                Id = Guid.NewGuid(), ReturnTicketId = ticket, ProductId = Guid.NewGuid(), SerialNumber = "RETURN-FINANCE",
                Decision = ReturnItemDecision.ACCEPTED, RefundAmount = 100000, StockDisposition = ReturnStockDisposition.IN_STOCK,
                InventoryProcessedAt = scenario == "inventory-missing" ? null : now
            });
            if (scenario == "handover-missing")
            {
                row.Items.Add(new ReturnTicketItemDbModel
                {
                    Id = Guid.NewGuid(), ReturnTicketId = ticket, ProductId = Guid.NewGuid(), SerialNumber = "REJECTED-FINANCE",
                    Decision = ReturnItemDecision.REJECTED, RefundAmount = 0, CheckingDescription = "Rejected"
                });
            }
            db.ReturnTickets.Add(row);
            await db.SaveChangesAsync();
        });
        await app.WithDatabaseAsync<PaymentRefundDbContext>(async db =>
        {
            db.Refunds.Add(new RefundDbModel
            {
                Id = Guid.NewGuid(), Type = scenario == "cancellation" ? RefundType.ORDER_CANCELATION : RefundType.ORDER_RETURN,
                ReturnTicketId = scenario == "wrong-ticket" ? Guid.NewGuid() : ticket,
                OrderId = scenario == "wrong-order" ? Guid.NewGuid() : order,
                Status = scenario == "pending" ? TransactionStatus.PENDING : scenario == "failed" ? TransactionStatus.FAILED : TransactionStatus.SUCCESS,
                Amount = scenario == "short" ? 99999 : 100000, CompletedAt = now, CreatedAt = now, UpdatedAt = now
            });
            await db.SaveChangesAsync();
        });
        string route = $"/api/after-sale/returns/management/{ticket}/complete";
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, route);
        Assert.Equal(scenario == "source-failure" ? HttpStatusCode.InternalServerError : HttpStatusCode.OK, response.StatusCode);
        DateTimeOffset? firstTimestamp = null;
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            ReturnTicketDbModel row = await db.ReturnTickets.SingleAsync();
            Assert.Equal(completed ? ReturnTicketStatus.COMPLETED : ReturnTicketStatus.PROCESSING, row.Status);
            firstTimestamp = row.CompletedAt;
        });
        if (completed)
        {
            Assert.NotNull(firstTimestamp);
            using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Post, route);
            Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(firstTimestamp, (await db.ReturnTickets.SingleAsync()).CompletedAt));
        }
    }

    [Theory]
    [InlineData("success", true)]
    [InlineData("pending", false)]
    [InlineData("wrong-type", false)]
    [InlineData("source-failure", false)]
    [InlineData("wrong-ticket", false)]
    [InlineData("short", false)]
    public async Task Paid_repair_delivery_requires_success_for_exact_reference_and_amount(string scenario, bool allowed)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync(services =>
        {
            if (scenario == "source-failure")
            {
                services.AddScoped<IAfterSaleFinancialStatus, UnavailableFinances>();
            }
        });
        Guid ticket = Guid.NewGuid();
        Guid item = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketDbModel row = new RepairTicketDbModel
            {
                Id = ticket, CustomerId = Guid.NewGuid(), CreatedBy = Guid.NewGuid(), ContactName = "Contact",
                ContactPhone = "0900000000", CreatedAt = now, UpdatedAt = now
            };
            row.Items.Add(new RepairTicketItemDbModel
            {
                Id = item, RepairTicketId = ticket, OrderId = Guid.NewGuid(), ProductId = Guid.NewGuid(), SerialNumber = "PAID-REPAIR",
                Status = RepairTicketItemStatus.READY_FOR_PICKUP, RepairType = RepairType.REPAIR,
                ProblemDescription = "Fault", ReceivedCondition = "Intact", CheckingResult = "Checked", SolutionDescription = "Fixed",
                TotalAmount = 100000, CustomerApprovedAt = now, CustomerApprovalRecordedBy = Guid.NewGuid(), RepairFinishedAt = now, UpdatedAt = now
            });
            db.RepairTickets.Add(row);
            await db.SaveChangesAsync();
        });
        await app.WithDatabaseAsync<PaymentRefundDbContext>(async db =>
        {
            Guid method = Guid.NewGuid();
            db.TransactionMethods.Add(new TransactionMethodDbModel { Id = method, Name = "Cash", Code = "CASH", Type = TransactionMethodType.CASH });
            db.Payments.Add(new PaymentDbModel
            {
                Id = Guid.NewGuid(), TransactionMethodId = method, Type = scenario == "wrong-type" ? PaymentType.ORDER : PaymentType.REPAIR,
                OrderId = scenario == "wrong-type" ? ticket : null,
                RepairRequestId = scenario == "wrong-ticket" ? Guid.NewGuid() : ticket,
                Status = scenario == "pending" ? TransactionStatus.PENDING : TransactionStatus.SUCCESS,
                Amount = scenario == "short" ? 99999 : 100000, CreatedAt = now, UpdatedAt = now, CompletedAt = now
            });
            await db.SaveChangesAsync();
        });
        string route = $"/api/after-sale/repairs/management/{ticket}/items/deliver";
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, route, new { repairTicketItemIds = new List<Guid> { item } });
        Assert.Equal(scenario == "source-failure" ? HttpStatusCode.InternalServerError : allowed ? HttpStatusCode.OK : HttpStatusCode.Conflict, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel row = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(allowed ? RepairTicketItemStatus.COMPLETED : RepairTicketItemStatus.READY_FOR_PICKUP, row.Status);
            Assert.Equal(allowed, row.DeliveredToCustomerAt.HasValue);
            Assert.Equal(allowed, (await db.RepairTickets.SingleAsync()).CompletedAt.HasValue);
        });
    }
    private sealed class UnavailableFinances : IAfterSaleFinancialStatus
    {
        public Task<long> GetSuccessfulReturnRefundAmountAsync(Guid ticketId, Guid orderId, CancellationToken cancellationToken)
        {
            throw new HttpRequestException("Financial provider unavailable");
        }
        public Task<bool> IsRepairPaidAsync(Guid ticketId, long amount, CancellationToken cancellationToken)
        {
            throw new HttpRequestException("Financial provider unavailable");
        }
    }
}
