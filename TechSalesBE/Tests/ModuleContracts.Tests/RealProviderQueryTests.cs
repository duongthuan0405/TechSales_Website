using AuthModule.Infrastructure.Persistence;
using AuthModule.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Application.Services;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Services;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class RealProviderQueryTests
{
    [Fact]
    public async Task Repair_ownership_and_amount_use_actual_repair_rows_and_missing_result_has_no_amount()
    {
        await using SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AfterSaleModule.Infrastructure.Persistence.AfterSaleDbContext(
            new DbContextOptionsBuilder<AfterSaleModule.Infrastructure.Persistence.AfterSaleDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        Guid repair = Guid.NewGuid();
        Guid customer = Guid.NewGuid();
        var ticket = AfterSaleDbModelTests.NewRepairTicket(customer);
        ticket.Id = repair;
        db.RepairTickets.Add(ticket);
        await db.SaveChangesAsync();
        var query = new AfterSaleModule.Infrastructure.RepairPaymentQuery(db);
        var ownership = new RepairOwnershipAdapter(query);
        Assert.True(await ownership.IsOwnedByCustomerAsync(repair, customer));
        Assert.False(await ownership.IsOwnedByCustomerAsync(repair, Guid.NewGuid()));
        Assert.False(await ownership.IsOwnedByCustomerAsync(Guid.NewGuid(), customer));
        Assert.Null((await query.GetAsync(repair))!.Amount);
        var repairItem = AfterSaleDbModelTests.NewRepairItem(repair, "REPAIR-PAYMENT", 375000);
        repairItem.Status = AfterSaleModule.Domain.Enums.RepairTicketItemStatus.READY_FOR_PICKUP;
        repairItem.RepairFinishedAt = DateTimeOffset.UtcNow;
        db.RepairTicketItems.Add(repairItem);
        await db.SaveChangesAsync();
        Assert.Equal(375000, (await query.GetAsync(repair))!.Amount);
    }

    [Fact]
    public async Task Shipping_uses_owned_active_address_and_real_fee_and_rejects_missing_fee()
    {
        await using SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ShippingModule.Infrastructure.Persistence.ShippingDbContext(
            new DbContextOptionsBuilder<ShippingModule.Infrastructure.Persistence.ShippingDbContext>().UseSqlite(connection).Options);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE Province (Code TEXT, Name TEXT);
            CREATE TABLE Ward (Code TEXT, Name TEXT, ProvinceCode TEXT);
            CREATE TABLE ShippingAddress (Id TEXT, UserId TEXT, WardCode TEXT, Detail TEXT,
                IsDefault INTEGER, CreatedAt TEXT, UpdateAt TEXT, DeletedAt TEXT);
            CREATE TABLE ShippingFee (ProviceCode TEXT, Fee INTEGER);
            INSERT INTO Province VALUES ('79', 'TP. Hồ Chí Minh');
            INSERT INTO Ward VALUES ('001', 'Phường A', '79');
            INSERT INTO ShippingFee VALUES ('79', 35000);
            """);
        Guid address = Guid.NewGuid();
        Guid customer = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ShippingAddress (Id, UserId, WardCode, Detail, IsDefault, CreatedAt)
            VALUES ({address}, {customer}, '001', '12 Nguyễn Trãi', 1, '2026-12-01')
            """);
        var query = new ShippingModule.Infrastructure.Services.ShippingCheckout(
            new ShippingModule.Infrastructure.Repositories.ShippingAddressRepository(db),
            new ShippingModule.Infrastructure.Repositories.ShippingFeeRepository(db));
        var adapter = new OrderingShippingAdapter(query);
        Assert.Null(await adapter.GetQuoteAsync(Guid.NewGuid(), address, default));
        var quote = await adapter.GetQuoteAsync(customer, address, default);
        Assert.NotNull(quote);
        Assert.Equal(35000, quote.Fee);
        Assert.Contains("12 Nguyễn Trãi", quote.AddressSnapshot);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM ShippingFee");
        await Assert.ThrowsAsync<CommonModule.BusinessExceptions.BusinessException>(() => adapter.GetQuoteAsync(customer, address, default));
    }

    [Fact]
    public async Task Review_reads_only_requested_public_profiles_from_Auth_database()
    {
        await using SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using AuthDbContext db = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseSqlite(connection).Options);
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE UserProfile (UserId TEXT, FullName TEXT, AvatarUrl TEXT)");
        Guid wanted = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO UserProfile VALUES ({wanted}, {"Khách thật"}, {"/avatars/real.png"}), ({other}, {"Khách khác"}, NULL)");

        ReviewUsersAdapter adapter = new ReviewUsersAdapter(new UserProfiles(db));
        var result = await adapter.GetProfilesAsync(new List<Guid> { wanted, wanted, Guid.NewGuid() }, default);

        var profile = Assert.Single(result);
        Assert.Equal(wanted, profile.UserId);
        Assert.Equal("Khách thật", profile.FullName);
        Assert.Equal("/avatars/real.png", profile.AvatarUrl);
        Assert.Empty(await adapter.GetProfilesAsync(new List<Guid>(), default));
    }

    [Fact]
    public async Task Payment_status_reads_settled_payment_instead_of_newer_failed_attempt()
    {
        await using SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using PaymentRefundDbContext db = new PaymentRefundDbContext(new DbContextOptionsBuilder<PaymentRefundDbContext>().UseSqlite(connection).Options);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE TransactionMethod (Id TEXT PRIMARY KEY, Name TEXT, Code TEXT, Type TEXT);
            CREATE TABLE Payment (Id TEXT PRIMARY KEY, Type TEXT, OrderId TEXT, RepairRequestId TEXT,
                TransactionMethodId TEXT, Status TEXT, Amount INTEGER, PaymentUrl TEXT, TransactionRef TEXT,
                FailureReason TEXT, CompletedAt TEXT, CreatedAt TEXT, UpdatedAt TEXT);
            """);
        Guid order = Guid.NewGuid();
        Guid method = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO TransactionMethod VALUES ({method}, {"MoMo"}, {"MOMO"}, {"ONLINE"})");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Payment (Id, Type, OrderId, TransactionMethodId, Status, Amount, CreatedAt, UpdatedAt)
            VALUES ({Guid.NewGuid()}, 'ORDER', {order}, {method}, 'SUCCESS', 420000, '2026-12-01', '2026-12-01'),
                   ({Guid.NewGuid()}, 'ORDER', {order}, {method}, 'FAILED', 420000, '2026-12-02', '2026-12-02')
            """);
        // SQLite cannot order DateTimeOffset. This query test uses a timestamp converter for ordering below.
        await using PaymentRefundDbContext converted = new PaymentRefundDbContext(new DbContextOptionsBuilder<PaymentRefundDbContext>()
            .UseSqlite(connection).ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCustomizer, PaymentTimeCustomizer>().Options);
        OrderingPaymentsAdapter adapter = new OrderingPaymentsAdapter(new OrderPaymentStatus(converted));
        var result = await adapter.GetLatestOrderPaymentAsync(order, default);
        Assert.NotNull(result);
        Assert.Equal("SUCCESS", result.PaymentStatus);
        Assert.Equal("ONLINE", result.TransactionMethodType);
        Assert.Equal("MOMO", result.TransactionMethodCode);
        Assert.Null(await adapter.GetLatestOrderPaymentAsync(Guid.NewGuid(), default));
    }

    private sealed class PaymentTimeCustomizer : Microsoft.EntityFrameworkCore.Infrastructure.ModelCustomizer
    {
        public PaymentTimeCustomizer(Microsoft.EntityFrameworkCore.Infrastructure.ModelCustomizerDependencies dependencies) : base(dependencies)
        {
        }

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entity.GetProperties())
                {
                    if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                    {
                        property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, string>(
                            value => value.ToString("O"), value => DateTimeOffset.Parse(value)));
                    }
                }
            }
        }
    }
}
