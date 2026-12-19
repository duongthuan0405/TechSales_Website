using System.Net;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class ReportAccessHttpTests
{
    [Theory]
    [InlineData("Staff", HttpStatusCode.Forbidden)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task All_report_endpoints_reject_non_administrators(string? role, HttpStatusCode expected)
    {
        await using WebApplication app = await StartAsync();
        using HttpClient client = app.GetTestClient();
        foreach (string endpoint in new[] { "overview", "revenue-trend", "orders", "top-products", "category-sales", "brand-sales", "refunds", "cash-flow" })
        {
            using HttpRequestMessage request = Request(endpoint, role);
            using HttpResponseMessage response = await client.SendAsync(request);
            Assert.Equal(expected, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Administrators_pass_authorization_and_reach_the_report_source(string role)
    {
        await using WebApplication app = await StartAsync();
        using HttpClient client = app.GetTestClient();
        foreach (string endpoint in new[] { "overview", "cash-flow" })
        {
            using HttpRequestMessage request = Request(endpoint, role);
            using HttpResponseMessage response = await client.SendAsync(request);
            // This fixture deliberately has no data adapter; reaching it produces 503, not 403.
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
    }

    private static HttpRequestMessage Request(string endpoint, string? role)
    {
        HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/admin/reports/{endpoint}?FromDate=2026-12-01&ToDate=2026-12-31");
        if (role != null)
        {
            request.Headers.Add("X-Test-Actor", Guid.NewGuid().ToString());
            request.Headers.Add("X-Test-Role", role);
        }
        return request;
    }

    private static async Task<WebApplication> StartAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReportingRegistration.RegisterModule(builder.Services, builder.Configuration);
        builder.Services.AddAuthentication("ReportAccessTest")
            .AddScheme<AuthenticationSchemeOptions, OrderingTestAuthenticationHandler>("ReportAccessTest", _ => { });
        builder.Services.AddAuthorization();
        WebApplication app = builder.Build();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }
}
