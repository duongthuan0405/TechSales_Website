using System.Security.Claims;
using CommonModule.Presentation.ApiResponseModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using ReportingModule.Contracts;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ActivityAuditFilterTests
{
    [Fact]
    public async Task LogsOnlySuccessfulChangedCommandsAndUsesActualActorAndEntity()
    {
        var writer = new CaptureWriter();
        var filter = new ActivityAuditFilter(writer, NullLogger<ActivityAuditFilter>.Instance);
        Guid actor = Guid.NewGuid();
        Guid order = Guid.NewGuid();

        await ExecuteAsync(filter, "OrderManagementCommand", "ApproveOrder", actor,
            new { OrderId = order, Status = "APPROVED" }, new Dictionary<string, object?> { ["orderId"] = order });
        Assert.Single(writer.Entries);
        Assert.Equal("ORDER_APPROVED", writer.Entries[0].Action);
        Assert.Equal(order, writer.Entries[0].EntityId);
        Assert.Equal(actor, writer.Entries[0].ActorUserId);

        await ExecuteAsync(filter, "AdminRefund", "CreateForReturn", actor,
            new { RefundId = Guid.NewGuid(), Created = true });
        await ExecuteAsync(filter, "OrderCheckout", "PreviewCheckout", actor,
            new { OrderId = Guid.NewGuid() });
        await ExecuteAsync(filter, "AdminPayment", "ConfirmCashPayment", actor,
            new { Id = Guid.NewGuid(), Status = "SUCCESS" },
            new Dictionary<string, object?> { ["id"] = Guid.NewGuid() }, 409);
        Assert.Single(writer.Entries);
    }

    [Fact]
    public async Task ReturnInventoryLogsOnlyUnitsThatWereActuallyReceived()
    {
        var writer = new CaptureWriter();
        var filter = new ActivityAuditFilter(writer, NullLogger<ActivityAuditFilter>.Instance);
        Guid ticketId = Guid.NewGuid();
        Guid received = Guid.NewGuid();
        await ExecuteAsync(filter, "ReturnTicketProgress", "ProcessInventory", Guid.NewGuid(),
            new
            {
                Changed = true,
                Items = new object[]
                {
                    new { ItemId = received, Changed = true, ErrorCode = (string?)null,
                        InventoryProcessedAt = (DateTimeOffset?)DateTimeOffset.UtcNow },
                    new { ItemId = Guid.NewGuid(), Changed = false, ErrorCode = "STOCK_ERROR",
                        InventoryProcessedAt = (DateTimeOffset?)null }
                }
            }, new Dictionary<string, object?> { ["ticketId"] = ticketId });

        ActivityLogEntry entry = Assert.Single(writer.Entries);
        Assert.Equal("RETURN_INVENTORY_RECEIVED", entry.Action);
        Assert.Equal("ReturnTicketItem", entry.EntityType);
        Assert.Equal(received, entry.EntityId);
        Assert.Contains(ticketId.ToString(), entry.ChangesJson);
    }

    [Fact]
    public async Task RecordsRoleChangesEvenWhenEndpointReturnsNoData()
    {
        var writer = new CaptureWriter();
        var filter = new ActivityAuditFilter(writer, NullLogger<ActivityAuditFilter>.Instance);
        Guid roleId = Guid.NewGuid();
        Guid permissionId = Guid.NewGuid();
        await ExecuteAsync(filter, "Rbac", "UpdateRolePermissions", Guid.NewGuid(), null,
            new Dictionary<string, object?> { ["id"] = roleId }, 200,
            new Dictionary<string, object?> { ["request"] = new { PermissionIds = new[] { permissionId } } });

        ActivityLogEntry entry = Assert.Single(writer.Entries);
        Assert.Equal(roleId, entry.EntityId);
        Assert.Contains(permissionId.ToString(), entry.ChangesJson);
    }

    private static Task ExecuteAsync(ActivityAuditFilter filter, string controller, string action, Guid actor,
        object? data, Dictionary<string, object?>? routeValues = null, int status = 200,
        Dictionary<string, object?>? actionArguments = null)
    {
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, actor.ToString()),
            new Claim(ClaimTypes.Role, "Staff"),
            new Claim(ClaimTypes.Name, "Staff A")
        }, "Test"));
        var route = new RouteData();
        foreach ((string key, object? value) in routeValues ?? []) route.Values[key] = value;
        var descriptor = new ControllerActionDescriptor { ControllerName = controller, ActionName = action };
        var actionContext = new ActionContext(http, route, descriptor);
        var executing = new ActionExecutingContext(actionContext, [], actionArguments ?? new Dictionary<string, object?>(), new object());
        var executed = new ActionExecutedContext(actionContext, [], new object())
        {
            Result = new ObjectResult(new ApiSuccessResponse<object>(data)) { StatusCode = status }
        };
        return filter.OnActionExecutionAsync(executing, () => Task.FromResult(executed));
    }

    private sealed class CaptureWriter : IActivityLogWriter
    {
        public List<ActivityLogEntry> Entries { get; } = [];

        public Task<Guid> WriteAsync(ActivityLogEntry entry, CancellationToken cancellationToken = default)
        {
            Entries.Add(entry);
            return Task.FromResult(Guid.NewGuid());
        }
    }
}
