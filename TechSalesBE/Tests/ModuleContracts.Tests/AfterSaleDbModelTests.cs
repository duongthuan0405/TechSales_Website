using AfterSaleModule.Contracts;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class AfterSaleDbModelTests
{
    [Fact]
    public async Task Reporting_reads_all_machines_for_tickets_linked_by_delivery_or_payment()
    {
        await using Database database = await Database.CreateAsync();
        DateTimeOffset from = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset to = from.AddDays(1);
        RepairTicketDbModel handedOver = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel delivered = NewRepairItem(handedOver.Id, "REPORT-HANDED", 150_000);
        delivered.Status = RepairTicketItemStatus.COMPLETED;
        delivered.DeliveredToCustomerAt = from;
        handedOver.Items.Add(delivered);
        handedOver.Items.Add(NewRepairItem(handedOver.Id, "REPORT-TODO", null));

        RepairTicketDbModel paid = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel oldItem = NewRepairItem(paid.Id, "REPORT-PAID", 0);
        oldItem.Status = RepairTicketItemStatus.CANCELLED;
        oldItem.DeliveredToCustomerAt = from.AddDays(-1);
        paid.Items.Add(oldItem);

        RepairTicketDbModel next = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel nextItem = NewRepairItem(next.Id, "REPORT-NEXT", 50_000);
        nextItem.Status = RepairTicketItemStatus.COMPLETED;
        nextItem.DeliveredToCustomerAt = to;
        next.Items.Add(nextItem);
        database.Db.RepairTickets.AddRange(handedOver, paid, next);
        ReturnTicketDbModel returned = NewReturnTicket();
        database.Db.ReturnTickets.AddRange(returned, NewReturnTicket());
        await database.Db.SaveChangesAsync();
        database.Db.ChangeTracker.Clear();

        AfterSaleReportingQuery query = new AfterSaleReportingQuery(database.Db);
        List<RepairReportingTicket> rows = await query.GetRepairCandidatesAsync(from, to, [paid.Id],
            CancellationToken.None);

        Assert.Equal(2, rows.Count);
        RepairReportingTicket first = Assert.Single(rows, row => row.Id == handedOver.Id);
        Assert.Equal(2, first.Items.Count);
        Assert.Contains(first.Items, item => item.IsCompletedOrCancelled && item.FinalAmount == 150_000
            && item.DeliveredToCustomerAt == from);
        Assert.Contains(first.Items, item => !item.IsCompletedOrCancelled && item.FinalAmount == null);
        Assert.True(Assert.Single(Assert.Single(rows, row => row.Id == paid.Id).Items).IsCompletedOrCancelled);
        List<ReturnReportingLink> links = await query.GetReturnLinksAsync([returned.Id, Guid.NewGuid()],
            CancellationToken.None);
        Assert.Equal(new ReturnReportingLink(returned.Id, returned.OrderId), Assert.Single(links));
        Assert.Empty(database.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Multiple_machines_can_belong_to_different_orders_and_billing_waits_for_all_quotes()
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel ticket = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel first = NewRepairItem(ticket.Id, "REPAIR-A", 150000);
        RepairTicketItemDbModel second = NewRepairItem(ticket.Id, "REPAIR-B", null);
        ticket.Items.AddRange(new[] { first, second });
        database.Db.RepairTickets.Add(ticket);
        await database.Db.SaveChangesAsync();
        Assert.NotEqual(first.OrderId, second.OrderId);

        RepairPaymentQuery query = new RepairPaymentQuery(database.Db);
        Assert.Null((await query.GetAsync(ticket.Id))!.Amount);
        second.TotalAmount = 75000;
        Assert.Null((await query.GetAsync(ticket.Id))!.Amount);
        first.Status = RepairTicketItemStatus.READY_FOR_PICKUP;
        second.Status = RepairTicketItemStatus.READY_FOR_PICKUP;
        first.RepairFinishedAt = DateTimeOffset.UtcNow;
        second.RepairFinishedAt = DateTimeOffset.UtcNow;
        await database.Db.SaveChangesAsync();
        Assert.Equal(225000, (await query.GetAsync(ticket.Id))!.Amount);
        second.TotalAmount = 0;
        second.RepairType = RepairType.WARRANTY;
        await database.Db.SaveChangesAsync();
        Assert.Equal(150000, (await query.GetAsync(ticket.Id))!.Amount);
    }

    [Fact]
    public async Task No_machines_is_not_a_free_bill_and_zero_is_a_finalized_free_quote()
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel ticket = NewRepairTicket(Guid.NewGuid());
        database.Db.RepairTickets.Add(ticket);
        await database.Db.SaveChangesAsync();
        RepairPaymentQuery query = new RepairPaymentQuery(database.Db);
        Assert.Null((await query.GetAsync(ticket.Id))!.Amount);
        database.Db.RepairTicketItems.Add(NewRepairItem(ticket.Id, "FREE-REPAIR", 0));
        await database.Db.SaveChangesAsync();
        Assert.Equal(0, (await query.GetAsync(ticket.Id))!.Amount);
        Assert.Null(await query.GetAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Payment_query_waits_for_customer_approval_of_every_repair_item()
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel ticket = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel item = NewRepairItem(ticket.Id, "WAITING-APPROVAL", 120000);
        item.CustomerApprovedAt = null;
        item.CustomerApprovalRecordedBy = null;
        ticket.Items.Add(item);
        database.Db.RepairTickets.Add(ticket);
        await database.Db.SaveChangesAsync();

        RepairPaymentQuery query = new RepairPaymentQuery(database.Db);
        Assert.Null((await query.GetAsync(ticket.Id))!.Amount);

        item.CustomerApprovedAt = DateTimeOffset.UtcNow;
        item.CustomerApprovalRecordedBy = Guid.NewGuid();
        item.Status = RepairTicketItemStatus.READY_FOR_PICKUP;
        item.RepairFinishedAt = DateTimeOffset.UtcNow;
        await database.Db.SaveChangesAsync();

        Assert.Equal(120000, (await query.GetAsync(ticket.Id))!.Amount);
    }

    [Fact]
    public async Task Payment_query_accepts_valid_cancelled_item_without_approval_or_delivery()
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel ticket = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel item = NewRepairItem(ticket.Id, "CANCELLED-FREE", 0);
        item.Status = RepairTicketItemStatus.CANCELLED;
        item.RepairType = null;
        item.CheckingResult = null;
        item.SolutionDescription = null;
        item.CustomerApprovedAt = null;
        item.CustomerApprovalRecordedBy = null;
        item.RepairFinishedAt = null;
        item.DeliveredToCustomerAt = DateTimeOffset.UtcNow;
        ticket.Items.Add(item);
        database.Db.RepairTickets.Add(ticket);
        await database.Db.SaveChangesAsync();

        RepairPaymentQuery query = new RepairPaymentQuery(database.Db);
        RepairPaymentSnapshot? result = await query.GetAsync(ticket.Id);

        Assert.NotNull(result);
        Assert.Equal(ticket.CustomerId, result.CustomerId);
        Assert.Equal(0, result.Amount);
    }

    [Fact]
    public async Task Payment_query_returns_null_amount_for_invalid_quote_data()
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel ticket = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel item = NewRepairItem(ticket.Id, "INVALID-QUOTE", 100);
        item.SolutionDescription = "  ";
        ticket.Items.Add(item);
        database.Db.RepairTickets.Add(ticket);
        await database.Db.SaveChangesAsync();

        RepairPaymentQuery query = new RepairPaymentQuery(database.Db);
        RepairPaymentSnapshot? result = await query.GetAsync(ticket.Id);

        Assert.NotNull(result);
        Assert.Null(result.Amount);
    }

    [Fact]
    public async Task Payment_query_returns_null_amount_when_total_overflows()
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel ticket = NewRepairTicket(Guid.NewGuid());
        ticket.Items.Add(NewRepairItem(ticket.Id, "OVERFLOW-A", long.MaxValue));
        ticket.Items.Add(NewRepairItem(ticket.Id, "OVERFLOW-B", 1));
        database.Db.RepairTickets.Add(ticket);
        await database.Db.SaveChangesAsync();

        RepairPaymentQuery query = new RepairPaymentQuery(database.Db);
        RepairPaymentSnapshot? result = await query.GetAsync(ticket.Id);

        Assert.NotNull(result);
        Assert.Equal(ticket.CustomerId, result.CustomerId);
        Assert.Null(result.Amount);
    }

    [Fact]
    public void Payment_query_contract_and_snapshot_keep_the_existing_shape()
    {
        System.Reflection.MethodInfo? method = typeof(IRepairPaymentQuery).GetMethod(nameof(IRepairPaymentQuery.GetAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(Task<RepairPaymentSnapshot?>), method.ReturnType);
        Assert.Equal(new[] { "repairId", "cancellationToken" },
            method.GetParameters().Select(parameter => parameter.Name).ToArray());
        Assert.Equal(typeof(Guid), typeof(RepairPaymentSnapshot).GetProperty(nameof(RepairPaymentSnapshot.CustomerId))!.PropertyType);
        Assert.Equal(typeof(long?), typeof(RepairPaymentSnapshot).GetProperty(nameof(RepairPaymentSnapshot.Amount))!.PropertyType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Same_machine_cannot_be_added_twice_to_one_or_two_active_repair_tickets(bool anotherTicket)
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel first = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel item = NewRepairItem(first.Id, "SAME-MACHINE", null);
        first.Items.Add(item);
        database.Db.RepairTickets.Add(first);
        await database.Db.SaveChangesAsync();
        Guid nextTicketId = first.Id;
        if (anotherTicket)
        {
            RepairTicketDbModel next = NewRepairTicket(first.CustomerId);
            database.Db.RepairTickets.Add(next);
            await database.Db.SaveChangesAsync();
            nextTicketId = next.Id;
        }
        RepairTicketItemDbModel duplicate = NewRepairItem(nextTicketId, item.SerialNumber, null);
        duplicate.ProductId = item.ProductId;
        database.Db.RepairTicketItems.Add(duplicate);
        await Assert.ThrowsAsync<DbUpdateException>(() => database.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task Completed_machine_can_be_received_again_without_overwriting_previous_repair()
    {
        await using Database database = await Database.CreateAsync();
        RepairTicketDbModel oldTicket = NewRepairTicket(Guid.NewGuid());
        RepairTicketItemDbModel oldItem = NewRepairItem(oldTicket.Id, "REPEAT-REPAIR", 0);
        oldItem.Status = RepairTicketItemStatus.COMPLETED;
        oldItem.DeliveredToCustomerAt = DateTimeOffset.UtcNow;
        oldTicket.Items.Add(oldItem);
        database.Db.RepairTickets.Add(oldTicket);
        await database.Db.SaveChangesAsync();

        RepairTicketDbModel next = NewRepairTicket(oldTicket.CustomerId);
        RepairTicketItemDbModel nextItem = NewRepairItem(next.Id, oldItem.SerialNumber, null);
        nextItem.ProductId = oldItem.ProductId;
        next.Items.Add(nextItem);
        database.Db.RepairTickets.Add(next);
        await database.Db.SaveChangesAsync();
        Assert.Equal(2, await database.Db.RepairTicketItems.CountAsync());
    }

    [Fact]
    public async Task Duplicate_return_serial_in_same_ticket_is_rejected()
    {
        await using Database database = await Database.CreateAsync();
        ReturnTicketDbModel ticket = NewReturnTicket();
        Guid product = Guid.NewGuid();
        ticket.Items.Add(NewReturnItem(ticket.Id, product));
        database.Db.ReturnTickets.Add(ticket);
        await database.Db.SaveChangesAsync();
        database.Db.ReturnTicketItems.Add(NewReturnItem(ticket.Id, product));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.Db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Negative_fees_and_refunds_cannot_be_persisted(bool repair)
    {
        await using Database database = await Database.CreateAsync();
        if (repair)
        {
            RepairTicketDbModel ticket = NewRepairTicket(Guid.NewGuid());
            ticket.Items.Add(NewRepairItem(ticket.Id, "NEGATIVE-FEE", -1));
            database.Db.RepairTickets.Add(ticket);
        }
        else
        {
            ReturnTicketDbModel ticket = NewReturnTicket();
            ReturnTicketItemDbModel item = NewReturnItem(ticket.Id, Guid.NewGuid());
            item.RefundAmount = -1;
            ticket.Items.Add(item);
            database.Db.ReturnTickets.Add(ticket);
        }
        await Assert.ThrowsAsync<DbUpdateException>(() => database.Db.SaveChangesAsync());
    }

    internal static RepairTicketDbModel NewRepairTicket(Guid customerId)
    {
        return new RepairTicketDbModel
        {
            Id = Guid.NewGuid(), CustomerId = customerId, CreatedBy = Guid.NewGuid(),
            ContactName = "Người đại diện gửi máy", ContactPhone = "0901234567", ContactNote = "Liên hệ người mang máy",
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    internal static RepairTicketItemDbModel NewRepairItem(Guid ticketId, string serial, long? amount)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new RepairTicketItemDbModel
        {
            Id = Guid.NewGuid(), RepairTicketId = ticketId, OrderId = Guid.NewGuid(), ProductId = Guid.NewGuid(),
            SerialNumber = serial, ProblemDescription = "Máy không khởi động", ReceivedCondition = "Nhận máy và sạc",
            RepairType = amount == 0 ? RepairType.WARRANTY : RepairType.REPAIR, CheckingResult = "Đã kiểm tra thiết bị",
            SolutionDescription = "Thay linh kiện bị lỗi", TotalAmount = amount,
            CustomerApprovedAt = now, CustomerApprovalRecordedBy = Guid.NewGuid(), UpdatedAt = now
        };
    }

    private static ReturnTicketDbModel NewReturnTicket()
    {
        return new ReturnTicketDbModel
        {
            Id = Guid.NewGuid(), OrderId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), CreatedBy = Guid.NewGuid(),
            ContactName = "Người đại diện trả hàng", ContactPhone = "0901234567",
            ReasonDescription = "Sản phẩm lỗi", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    private static ReturnTicketItemDbModel NewReturnItem(Guid ticketId, Guid productId)
    {
        return new ReturnTicketItemDbModel
        {
            Id = Guid.NewGuid(), ReturnTicketId = ticketId, ProductId = productId, SerialNumber = "RETURN-SERIAL"
        };
    }

    private sealed class Database : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public AfterSaleDbContext Db { get; }

        private Database(SqliteConnection connection, AfterSaleDbContext db)
        {
            _connection = connection;
            Db = db;
        }

        public static async Task<Database> CreateAsync()
        {
            SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            AfterSaleDbContext db = new AfterSaleDbContext(new DbContextOptionsBuilder<AfterSaleDbContext>()
                .UseSqlite(connection)
                .ReplaceService<IModelCustomizer, ReportingSqliteModelCustomizer>()
                .Options);
            await db.Database.EnsureCreatedAsync();
            return new Database(connection, db);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }

    internal sealed class ReportingSqliteModelCustomizer : ModelCustomizer
    {
        public ReportingSqliteModelCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies)
        {
        }

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            modelBuilder.Entity<RepairTicketItemDbModel>()
                .Property(item => item.DeliveredToCustomerAt)
                .HasConversion(
                    value => value.HasValue ? value.Value.UtcTicks : (long?)null,
                    value => value.HasValue ? new DateTimeOffset(value.Value, TimeSpan.Zero) : (DateTimeOffset?)null)
                .HasColumnType("INTEGER");
        }
    }
}
