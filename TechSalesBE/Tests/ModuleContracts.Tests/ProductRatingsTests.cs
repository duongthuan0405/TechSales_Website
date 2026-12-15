using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReviewNotificationModule.Contracts;
using ReviewNotificationModule.Infrastructure.Persistence;
using TechSalesBE.WebAPI.Integration;
using Xunit;
using CatalogRatings = CatalogModule.Application.Ports.IProductRatings;

namespace ModuleContracts.Tests;

public sealed class ProductRatingsTests
{
    [Fact]
    public async Task CatalogPortForwardsUnroundedRatingsGroupedByProduct()
    {
        await using SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        ServiceCollection services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["REVIEWNOTIFICATION:DbConnectionString"] = "Host=unused;Database=unused"
        }).Build();
        ReviewNotificationModule.Presentation.ModuleRegistration.ModuleRegistration.RegisterModule(services, configuration);
        IntegrationRegistration.RegisterModule(services);
        services.RemoveAll<DbContextOptions<ReviewNotificationDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<ReviewNotificationDbContext>>();
        services.AddDbContext<ReviewNotificationDbContext>(options => options.UseSqlite(connection));
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReviewNotificationDbContext>();
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE Review (ProductId TEXT, Rating INTEGER, Status TEXT)");
        Guid firstProduct = Guid.NewGuid();
        Guid secondProduct = Guid.NewGuid();
        Guid hiddenOnly = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Review VALUES
                ({firstProduct}, 1, 'VISIBLE'), ({firstProduct}, 2, 'VISIBLE'), ({firstProduct}, 4, 'VISIBLE'),
                ({firstProduct}, 5, 'HIDDEN'), ({firstProduct}, 5, 'DELETED'), ({firstProduct}, 5, NULL),
                ({secondProduct}, 5, 'VISIBLE'), ({hiddenOnly}, 5, 'HIDDEN')
            """);

        IProductRatings reviewRatings = scope.ServiceProvider.GetRequiredService<IProductRatings>();
        CatalogRatings catalogRatings = scope.ServiceProvider.GetRequiredService<CatalogRatings>();
        List<ProductRatingSnapshot> snapshots = await reviewRatings.GetRatingsAsync(CancellationToken.None);
        ProductRatingSnapshot first = Assert.Single(snapshots, rating => rating.ProductId == firstProduct);
        Assert.Equal(7d / 3, first.AverageRating);
        Assert.Equal(3, first.ReviewCount);
        ProductRatingSnapshot second = Assert.Single(snapshots, rating => rating.ProductId == secondProduct);
        Assert.Equal(5d, second.AverageRating);
        Assert.Equal(1, second.ReviewCount);
        Assert.Equal(2, snapshots.Count);

        var catalogSnapshots = await catalogRatings.GetRatingsAsync(CancellationToken.None);
        Assert.Equal(snapshots.OrderBy(rating => rating.ProductId), catalogSnapshots.OrderBy(rating => rating.ProductId)
            .Select(rating => new ProductRatingSnapshot(rating.ProductId, rating.AverageRating, rating.ReviewCount)));

        await db.Database.ExecuteSqlRawAsync("UPDATE Review SET Status = 'HIDDEN' WHERE Status = 'VISIBLE'");
        Assert.Empty(await reviewRatings.GetRatingsAsync(CancellationToken.None));
        Assert.Empty(await catalogRatings.GetRatingsAsync(CancellationToken.None));
    }
}
