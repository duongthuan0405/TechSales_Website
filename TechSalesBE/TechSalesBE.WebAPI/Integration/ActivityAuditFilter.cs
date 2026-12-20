using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using ReportingModule.Contracts;

namespace TechSalesBE.WebAPI.Integration;

// Audits successful command endpoints after their use case has returned. Read endpoints are deliberately absent.
public sealed class ActivityAuditFilter : IAsyncActionFilter
{
    private sealed record Event(string Module, string Action, string EntityType, string? RouteId = null);

    private static readonly Dictionary<string, Event> Events = new(StringComparer.Ordinal)
    {
        ["OrderCheckout.CreateOrder"] = new("ORDER", "ORDER_CREATED", "Order"),
        ["MyOrders.CancelMyOrder"] = new("ORDER", "ORDER_CANCELLED", "Order", "orderId"),
        ["OrderManagementCommand.ApproveOrder"] = new("ORDER", "ORDER_APPROVED", "Order", "orderId"),
        ["OrderManagementCommand.ShipOrder"] = new("ORDER", "ORDER_SHIPPED", "Order", "orderId"),
        ["OrderManagementCommand.DeliverOrder"] = new("ORDER", "ORDER_DELIVERED", "Order", "orderId"),
        ["OrderManagementCommand.CancelOrderForManagement"] = new("ORDER", "ORDER_CANCELLED", "Order", "orderId"),

        ["AdminPayment.ConfirmCashPayment"] = new("PAYMENT", "PAYMENT_CASH_CONFIRMED", "Payment", "id"),
        ["AdminRefund.ConfirmManual"] = new("REFUND", "REFUND_CONFIRMED", "Refund", "id"),

        ["ReturnTicketIntake.Create"] = new("RETURN", "RETURN_CREATED", "ReturnTicket"),
        ["ReturnTicketReview.Review"] = new("RETURN", "RETURN_REVIEWED", "ReturnTicket", "ticketId"),
        ["ReturnTicketProgress.ProcessInventory"] = new("RETURN", "RETURN_INVENTORY_RECEIVED", "ReturnTicket", "ticketId"),
        ["ReturnTicketProgress.DeliverRejected"] = new("RETURN", "RETURN_REJECTED_ITEMS_DELIVERED", "ReturnTicket", "ticketId"),
        ["ReturnTicketClosure.Complete"] = new("RETURN", "RETURN_COMPLETED", "ReturnTicket", "ticketId"),
        ["ReturnTicketClosure.Cancel"] = new("RETURN", "RETURN_CANCELLED", "ReturnTicket", "ticketId"),

        ["RepairTicketIntake.Create"] = new("REPAIR", "REPAIR_CREATED", "RepairTicket"),
        ["RepairTicketReview.Review"] = new("REPAIR", "REPAIR_ITEM_REVIEWED", "RepairTicketItem", "itemId"),
        ["RepairTicketApproval.Approve"] = new("REPAIR", "REPAIR_QUOTE_APPROVED", "RepairTicketItem", "itemId"),
        ["RepairItemProgress.Start"] = new("REPAIR", "REPAIR_ITEM_STARTED", "RepairTicketItem", "itemId"),
        ["RepairItemProgress.Finish"] = new("REPAIR", "REPAIR_ITEM_FINISHED", "RepairTicketItem", "itemId"),
        ["RepairItemProgress.Deliver"] = new("REPAIR", "REPAIR_ITEMS_DELIVERED", "RepairTicket", "ticketId"),
        ["RepairItemProgress.Cancel"] = new("REPAIR", "REPAIR_ITEM_CANCELLED", "RepairTicketItem", "itemId"),
        ["RepairItemProgress.DeliverCancelled"] = new("REPAIR", "REPAIR_CANCELLED_ITEMS_DELIVERED", "RepairTicket", "ticketId"),

        ["Inventory.ReceiveStock"] = new("INVENTORY", "STOCK_RECEIVED", "Product", "productId"),
        ["Inventory.ImportStock"] = new("INVENTORY", "STOCK_RECEIVED", "Product"),
        ["Inventory.UpdateProductUnitStatus"] = new("INVENTORY", "PRODUCT_UNIT_STATUS_CHANGED", "Product", "productId"),
        ["ProductManagement.CreateProduct"] = new("CATALOG", "PRODUCT_CREATED", "Product"),
        ["ProductManagement.CreateProductWithImages"] = new("CATALOG", "PRODUCT_CREATED", "Product"),
        ["ProductManagement.UpdateProduct"] = new("CATALOG", "PRODUCT_UPDATED", "Product", "id"),
        ["ProductManagement.UpdateProductImages"] = new("CATALOG", "PRODUCT_UPDATED", "Product", "id"),
        ["Category.CreateCategory"] = new("CATALOG", "CATEGORY_CREATED", "Category"),
        ["Category.UpdateCategory"] = new("CATALOG", "CATEGORY_UPDATED", "Category", "id"),
        ["Brand.CreateBrand"] = new("CATALOG", "BRAND_CREATED", "Brand"),
        ["Brand.UpdateBrand"] = new("CATALOG", "BRAND_UPDATED", "Brand", "id"),
        ["VoucherManagement.CreateVoucher"] = new("PROMOTION", "VOUCHER_CREATED", "Voucher"),
        ["VoucherManagement.UpdateVoucher"] = new("PROMOTION", "VOUCHER_UPDATED", "Voucher", "id"),
        ["VoucherManagement.DeactivateVoucher"] = new("PROMOTION", "VOUCHER_DELETED", "Voucher", "id"),

        ["AdminUser.Create"] = new("AUTH", "ACCOUNT_CREATED_BY_ADMIN", "User"),
        ["AdminUser.Update"] = new("AUTH", "ACCOUNT_UPDATED_BY_ADMIN", "User", "id"),
        ["AdminUser.Lock"] = new("AUTH", "ACCOUNT_LOCKED", "User", "id"),
        ["AdminUser.Unlock"] = new("AUTH", "ACCOUNT_UNLOCKED", "User", "id"),
        ["AdminUser.Deactivate"] = new("AUTH", "ACCOUNT_DEACTIVATED", "User", "id"),
        ["Rbac.AssignUserRoles"] = new("AUTH", "USER_ROLES_CHANGED", "User", "userId"),
        ["Rbac.UpdateRolePermissions"] = new("AUTH", "ROLE_PERMISSIONS_CHANGED", "Role", "id"),
        ["Review.HideReview"] = new("REVIEW", "REVIEW_HIDDEN", "Review", "reviewId"),
        ["Review.ShowReview"] = new("REVIEW", "REVIEW_SHOWN", "Review", "reviewId"),
        ["Review.DeleteReview"] = new("REVIEW", "REVIEW_DELETED", "Review", "reviewId"),
        ["Review.CreateReviewResponse"] = new("REVIEW", "REVIEW_RESPONSE_CREATED", "Review", "reviewId"),
    };

    private readonly IActivityLogWriter _writer;
    private readonly ILogger<ActivityAuditFilter> _logger;
    public ActivityAuditFilter(IActivityLogWriter writer, ILogger<ActivityAuditFilter> logger)
    {
        _writer = writer;
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ActionExecutedContext executed = await next();
        if (executed.Exception is not null || executed.Canceled ||
            context.ActionDescriptor is not ControllerActionDescriptor descriptor ||
            !Events.TryGetValue($"{descriptor.ControllerName}.{descriptor.ActionName}", out Event? audit))
            return;

        if (executed.Result is not ObjectResult result || result.StatusCode is < 200 or >= 300)
            return;

        object? output = result.Value?.GetType().GetProperty("Data")?.GetValue(result.Value);
        if (output is not null &&
            (GetProperty(output, "Created") is false || GetProperty(output, "Updated") is false ||
             GetProperty(output, "Changed") is false))
            return;

        // Get Actor
        Guid? actorId = ReadActorId(context.HttpContext.User);
        if (!actorId.HasValue) return;
        string? name = context.HttpContext.User.FindFirstValue("name")
            ?? context.HttpContext.User.FindFirstValue(ClaimTypes.Name);
        string? role = context.HttpContext.User.FindFirstValue("role")
            ?? context.HttpContext.User.FindFirstValue(ClaimTypes.Role);


        if (audit.Action == "RETURN_INVENTORY_RECEIVED" &&
            output is not null && GetProperty(output, "Items") is System.Collections.IEnumerable inventoryItems)
        {
            foreach (object item in inventoryItems.Cast<object>())
            {
                if (GetProperty(item, "Changed") is not true || GetProperty(item, "ErrorCode") is not null)
                    continue;
                Guid? itemId = FirstGuid(item, "ItemId");
                if (!itemId.HasValue) continue;
                try
                {
                    await _writer.WriteAsync(new ActivityLogEntry(actorId, name, role, "USER", "RETURN",
                        "RETURN_INVENTORY_RECEIVED", "ReturnTicketItem", itemId, "SUCCESS",
                        JsonSerializer.Serialize(new { ticketId = ReadGuid(context.RouteData.Values.GetValueOrDefault("ticketId")),
                            inventoryProcessedAt = GetProperty(item, "InventoryProcessedAt") }), null,
                        context.HttpContext.TraceIdentifier), context.HttpContext.RequestAborted);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    _logger.LogError(error, "Return inventory audit failed for {ItemId}", itemId);
                }
            }
            return;
        }
        if (descriptor.ControllerName == "Inventory" && descriptor.ActionName == "ImportStock" &&
            output is not null && GetProperty(output, "Products") is System.Collections.IEnumerable products)
        {
            foreach (object product in products.Cast<object>())
            {
                Guid? productId = FirstGuid(product, "ProductId");
                if (!productId.HasValue) continue;
                try
                {
                    await _writer.WriteAsync(new ActivityLogEntry(actorId, name, role, "USER", "INVENTORY",
                        "STOCK_RECEIVED", "Product", productId, "SUCCESS",
                        JsonSerializer.Serialize(new { receivedQuantity = GetProperty(product, "ReceivedQuantity"),
                            quantity = GetProperty(product, "Quantity") }), null,
                        context.HttpContext.TraceIdentifier), context.HttpContext.RequestAborted);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    _logger.LogError(error, "Stock import audit failed for {ProductId}", productId);
                }
            }
            return;
        }
        Guid? entityId = audit.RouteId is not null
            ? ReadGuid(context.RouteData.Values.GetValueOrDefault(audit.RouteId))
            : output is null ? null : FirstGuid(output, "OrderId", "PaymentId", "RefundId", "Id");
        string? changes = SafeChanges(audit, context.ActionArguments, output);
        try
        {
            await _writer.WriteAsync(new ActivityLogEntry(actorId, name, role, "USER", audit.Module,
                audit.Action, audit.EntityType, entityId, "SUCCESS", changes,
                null, context.HttpContext.TraceIdentifier), context.HttpContext.RequestAborted);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Business change was already committed. Keep its response truthful; surface audit failure to operators.
            _logger.LogError(error, "Activity audit failed after {Action} for {EntityId}", audit.Action, entityId);
        }
    }

    private static object? GetProperty(object? source, string name) =>
        source?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase)
            ?.GetValue(source);

    private static Guid? FirstGuid(object source, params string[] names)
    {
        foreach (string name in names)
        {
            Guid? value = ReadGuid(GetProperty(source, name));
            if (value.HasValue) return value;
        }
        return null;
    }

    private static Guid? ReadGuid(object? value) => value switch
    {
        Guid id when id != Guid.Empty => id,
        string text when Guid.TryParse(text, out Guid id) && id != Guid.Empty => id,
        _ => null
    };

    private static Guid? ReadActorId(ClaimsPrincipal user) =>
        ReadGuid(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub"));

    private static string? SafeChanges(Event audit, IDictionary<string, object?> arguments, object? output)
    {
        var changes = new Dictionary<string, object?>();
        if (GetProperty(output, "Status") is string status) changes["status"] = status;
        if (audit.Action == "RETURN_REVIEWED")
        {
            changes["approvedRefundAmount"] = GetProperty(output, "ApprovedRefundAmount");
            changes["items"] = (GetProperty(output, "Items") as System.Collections.IEnumerable)?
                .Cast<object>().Select(item => new
                {
                    id = GetProperty(item, "Id"), decision = GetProperty(item, "Decision"),
                    stockDisposition = GetProperty(item, "StockDisposition"), refundAmount = GetProperty(item, "RefundAmount")
                }).ToArray();
        }
        if (audit.Action == "ORDER_APPROVED" && arguments.TryGetValue("request", out object? request))
        {
            changes["units"] = (GetProperty(request!, "Units") as System.Collections.IEnumerable)?
                .Cast<object>().Select(item => new
                {
                    productId = GetProperty(item, "ProductId"), serialNumber = GetProperty(item, "SerialNumber")
                }).ToArray();
        }
        if (audit.Action == "REFUND_CREATED")
        {
            changes["amount"] = GetProperty(output, "Amount");
            changes["returnTicketId"] = GetProperty(output, "ReturnTicketId");
        }
        if (audit.Action == "REPAIR_ITEM_REVIEWED" || audit.Action == "REPAIR_QUOTE_APPROVED")
        {
            changes["repairType"] = GetProperty(output, "RepairType");
            changes["totalAmount"] = GetProperty(output, "TotalAmount");
            changes["itemStatus"] = GetProperty(output, "ItemStatus");
        }
        if (audit.Action == "STOCK_RECEIVED")
        {
            changes["receivedQuantity"] = GetProperty(output, "ReceivedQuantity");
            changes["quantity"] = GetProperty(output, "Quantity");
        }
        if (audit.Action == "PRODUCT_UNIT_STATUS_CHANGED" &&
            arguments.TryGetValue("request", out object? unitRequest))
        {
            changes["serialNumber"] = GetProperty(unitRequest!, "SerialNumber");
            changes["status"] = GetProperty(unitRequest!, "Status");
        }
        if (audit.Action is "PRODUCT_CREATED" or "PRODUCT_UPDATED" or "VOUCHER_CREATED" or "VOUCHER_UPDATED")
        {
            changes["price"] = GetProperty(output, "Price");
            changes["value"] = GetProperty(output, "Value");
            changes["isActive"] = GetProperty(output, "IsActive");
        }
        if (arguments.TryGetValue("request", out object? detailRequest) && detailRequest is not null)
        {
            if (audit.Action == "ACCOUNT_LOCKED")
                changes["lockedUntil"] = GetProperty(detailRequest, "Until");
            if (audit.Action == "USER_ROLES_CHANGED")
                changes["roleIds"] = GetProperty(detailRequest, "RoleIds");
            if (audit.Action == "ROLE_PERMISSIONS_CHANGED")
                changes["permissionIds"] = GetProperty(detailRequest, "PermissionIds");
            if (audit.Action == "RETURN_CANCELLED")
            {
                changes["reason"] = GetProperty(detailRequest, "CancellationReason");
                changes["allItemsReturned"] = GetProperty(detailRequest, "AllItemsReturned");
            }
            if (audit.Action == "REPAIR_ITEM_CANCELLED")
                changes["reason"] = GetProperty(detailRequest, "CancellationReason");
        }
        return changes.Count == 0 ? null : JsonSerializer.Serialize(changes);
    }
}
