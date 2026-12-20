using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.ValueObjects;

internal sealed record RepairBillingAssessment(
    long? AmountPayable,
    bool ReadyToPay,
    List<RepairBillingItemAssessment> Items,
    List<RepairBillingReasonCode> Reasons);

internal sealed record RepairBillingItemAssessment(
    Guid ItemId,
    RepairTicketItemStatus Status,
    long? Amount,
    bool IsValid,
    List<RepairBillingReasonCode> Reasons);

internal enum RepairBillingReasonCode
{
    NoItems,
    AmountNotFinalized,
    NegativeAmount,
    InvalidItemStatus,
    InvalidRepairType,
    CheckingResultMissing,
    SolutionDescriptionMissing,
    CustomerApprovalMissing,
    CustomerApprovalActorMissing,
    InvalidCancelledItem,
    TotalOverflow,
    FeeTypeMismatch,
    RepairNotFinished
}
