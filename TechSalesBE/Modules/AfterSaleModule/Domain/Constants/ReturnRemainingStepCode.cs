namespace AfterSaleModule.Domain.Constants;

internal static class ReturnRemainingStepCode
{
    public const string Cancelled = "CANCELLED";
    public const string ReviewRequired = "REVIEW_REQUIRED";
    public const string InventoryRequired = "INVENTORY_REQUIRED";
    public const string HandoverRequired = "HANDOVER_REQUIRED";
    public const string RefundIntegrationRequired = "REFUND_INTEGRATION_REQUIRED";
}
