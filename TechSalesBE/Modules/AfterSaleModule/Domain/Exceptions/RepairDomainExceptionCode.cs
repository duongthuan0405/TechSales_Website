namespace AfterSaleModule.Domain.Exceptions;

internal static partial class DomainExceptionCode
{
    public const string InvalidRepairIdentity = "AFTERSALE.INVALID_REPAIR_IDENTITY";
    public const string InvalidRepairContact = "AFTERSALE.INVALID_REPAIR_CONTACT";
    public const string InvalidRepairOptionalText = "AFTERSALE.INVALID_REPAIR_OPTIONAL_TEXT";
    public const string InvalidRepairItems = "AFTERSALE.INVALID_REPAIR_ITEMS";
    public const string RepairCustomerMismatch = "AFTERSALE.REPAIR_CUSTOMER_MISMATCH";
    public const string RepairUnitUnavailable = "AFTERSALE.REPAIR_UNIT_UNAVAILABLE";
    public const string InvalidRepairReview = "AFTERSALE.INVALID_REPAIR_REVIEW";
    public const string RepairReviewConflict = "AFTERSALE.REPAIR_REVIEW_CONFLICT";
    public const string RepairQuoteNotReady = "AFTERSALE.REPAIR_QUOTE_NOT_READY";
    public const string RepairApprovalConflict = "AFTERSALE.REPAIR_APPROVAL_CONFLICT";
    public const string RepairStartConflict = "AFTERSALE.REPAIR_START_CONFLICT";
    public const string InvalidRepairFinish = "AFTERSALE.INVALID_REPAIR_FINISH";
    public const string RepairFinishConflict = "AFTERSALE.REPAIR_FINISH_CONFLICT";
    public const string InvalidRepairDelivery = "AFTERSALE.INVALID_REPAIR_DELIVERY";
    public const string RepairDeliveryConflict = "AFTERSALE.REPAIR_DELIVERY_CONFLICT";
    public const string RepairDeliveryBillingConflict = "AFTERSALE.REPAIR_DELIVERY_BILLING_CONFLICT";
    public const string InvalidRepairCancellation = "AFTERSALE.INVALID_REPAIR_CANCELLATION";
    public const string RepairCancellationConflict = "AFTERSALE.REPAIR_CANCELLATION_CONFLICT";
    public const string InvalidCancelledRepairHandover = "AFTERSALE.INVALID_CANCELLED_REPAIR_HANDOVER";
    public const string CancelledRepairHandoverConflict = "AFTERSALE.CANCELLED_REPAIR_HANDOVER_CONFLICT";
}
