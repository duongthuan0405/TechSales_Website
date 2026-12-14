using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ReturnCancellationMigrationTests
{
    [Fact]
    public void Cancellation_migration_only_adds_three_nullable_columns_and_model_matches_snapshot()
    {
        using AfterSaleDbContext db = new AfterSaleDbContext(new DbContextOptionsBuilder<AfterSaleDbContext>()
            .UseNpgsql("Host=unused;Database=unused").Options);
        Assert.False(db.Database.HasPendingModelChanges());
        IMigrationsAssembly assembly = db.GetService<IMigrationsAssembly>();
        var type = assembly.Migrations.Single(migration => migration.Key.EndsWith("_AddReturnCancellationAudit", StringComparison.Ordinal));
        Migration migration = assembly.CreateMigration(type.Value, db.Database.ProviderName!);
        Assert.Equal(3, migration.UpOperations.Count);
        Assert.Equal(new[] { "CancellationReason", "CancelledAt", "CancelledBy" }, migration.UpOperations.Cast<AddColumnOperation>().Select(operation => operation.Name).OrderBy(name => name));
        Assert.All(migration.UpOperations, operation =>
        {
            AddColumnOperation column = Assert.IsType<AddColumnOperation>(operation);
            Assert.True(column.IsNullable);
            Assert.Equal("ReturnTicket", column.Table);
            Assert.Null(column.DefaultValue);
            Assert.Null(column.DefaultValueSql);
        });
    }
}
