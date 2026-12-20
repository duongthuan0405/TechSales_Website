using System.Net;
using System.Text.Json;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ReportingModule.Contracts;
using ReportingModule.Infrastructure.Persistence;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class ActivityLogsHttpTests
{
    [Fact]
    public async Task WriterPersistsActivityAndOnlyTechnicalAdminCanFilterNewestFirst()
    {
        await using var database = new SqliteConnection("Data Source=:memory:");
        await database.OpenAsync();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["REPORTING:DbConnectionString"] = "Host=unused;Database=unused"
        });
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReportingRegistration.RegisterModule(builder.Services, builder.Configuration);
        builder.Services.RemoveAll<IDbContextOptionsConfiguration<ReportingDbContext>>();
        builder.Services.AddDbContext<ReportingDbContext>(options => options.UseSqlite(database)
            .ReplaceService<IModelCustomizer, ActivityLogSqliteModelCustomizer>());
        builder.Services.AddAuthentication("ReportingTest")
            .AddScheme<AuthenticationSchemeOptions, OrderingTestAuthenticationHandler>("ReportingTest", _ => { });
        builder.Services.AddAuthorization();

        await using WebApplication app = builder.Build();
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReportingDbContext>().Database.EnsureCreatedAsync();
            IActivityLogWriter writer = scope.ServiceProvider.GetRequiredService<IActivityLogWriter>();
            Guid actor = Guid.NewGuid();
            Guid order = Guid.NewGuid();
            await writer.WriteAsync(new ActivityLogEntry(actor, "Staff A", "Staff", "USER", "ORDER",
                "ORDER_APPROVED", "Order", order, "SUCCESS", "{\"status\":{\"before\":\"PENDING\",\"after\":\"APPROVED\"}}"));
            await writer.WriteAsync(new ActivityLogEntry(null, null, null, "SYSTEM", "REFUND",
                "REFUND_CREATED", "Refund", Guid.NewGuid(), "SUCCESS"));
        }

        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        using HttpClient client = app.GetTestClient();

        async Task<HttpResponseMessage> GetAsync(string? role, string query = "")
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/activity-logs" + query);
            if (role is not null)
            {
                request.Headers.Add("X-Test-Actor", Guid.NewGuid().ToString());
                request.Headers.Add("X-Test-Role", role);
            }
            return await client.SendAsync(request);
        }

        using HttpResponseMessage anonymous = await GetAsync(null);
        using HttpResponseMessage business = await GetAsync("Business Admin");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, business.StatusCode);

        using HttpResponseMessage all = await GetAsync("Technical Admin", "?pageSize=1");
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        using JsonDocument allBody = JsonDocument.Parse(await all.Content.ReadAsStringAsync());
        JsonElement page = allBody.RootElement.GetProperty("data");
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
        Assert.Equal("REFUND_CREATED", page.GetProperty("items")[0].GetProperty("action").GetString());

        using HttpResponseMessage filtered = await GetAsync("Technical Admin", "?module=order&result=success");
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        using JsonDocument filteredBody = JsonDocument.Parse(await filtered.Content.ReadAsStringAsync());
        JsonElement filteredPage = filteredBody.RootElement.GetProperty("data");
        Assert.Equal(1, filteredPage.GetProperty("totalCount").GetInt32());
        Assert.Equal("Staff A", filteredPage.GetProperty("items")[0].GetProperty("actorName").GetString());
        Assert.Equal("APPROVED", filteredPage.GetProperty("items")[0].GetProperty("changes")
            .GetProperty("status").GetProperty("after").GetString());

        using HttpResponseMessage invalid = await GetAsync("Technical Admin", "?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    private sealed class ActivityLogSqliteModelCustomizer : ModelCustomizer
    {
        public ActivityLogSqliteModelCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies) { }

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            foreach (var property in modelBuilder.Model.GetEntityTypes()
                .SelectMany(entity => entity.GetProperties())
                .Where(property => property.ClrType == typeof(DateTimeOffset)))
            {
                property.SetValueConverter(new DateTimeOffsetToBinaryConverter());
            }
        }
    }
}
