using Microsoft.EntityFrameworkCore;
using ReportingModule.Infrastructure.Persistence.Models;

namespace ReportingModule.Infrastructure.Persistence;

public sealed class ReportingDbContext : DbContext
{
    public const string Schema = "reporting";

    internal DbSet<ActivityLogDbModel> ActivityLogs => Set<ActivityLogDbModel>();

    public ReportingDbContext(DbContextOptions<ReportingDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReportingDbContext).Assembly,
            type => type.Namespace == "ReportingModule.Infrastructure.Persistence.Configurations");
    }
}
