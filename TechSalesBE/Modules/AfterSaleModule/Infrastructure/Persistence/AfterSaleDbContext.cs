using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure.Persistence;

public sealed class AfterSaleDbContext : DbContext
{
    internal DbSet<ReturnTicketDbModel> ReturnTickets => Set<ReturnTicketDbModel>();
    internal DbSet<ReturnTicketItemDbModel> ReturnTicketItems => Set<ReturnTicketItemDbModel>();
    internal DbSet<RepairTicketDbModel> RepairTickets => Set<RepairTicketDbModel>();
    internal DbSet<RepairTicketItemDbModel> RepairTicketItems => Set<RepairTicketItemDbModel>();

    public const string Schema = "after_sale";

    public AfterSaleDbContext(DbContextOptions<AfterSaleDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(AfterSaleDbContext).Assembly,
            type => type.Namespace == "AfterSaleModule.Infrastructure.Persistence.Configurations"
                || (type.Namespace?.StartsWith("AfterSaleModule.Infrastructure.Persistence.Configurations.", StringComparison.Ordinal) ?? false));
    }
}
