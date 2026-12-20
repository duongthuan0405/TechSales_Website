using System.Text.Json.Serialization;
namespace PaymentRefundModule.Application.Services;

internal interface IRefundManagementService
{
    Task<RefundPage> GetPageAsync(int page, int size, Guid? orderId, string? status, CancellationToken cancellationToken);
    Task<List<RefundDetails>> GetForOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<RefundDetails> ConfirmAsync(Guid id, Guid actorId, string reference, CancellationToken cancellationToken);
}

public sealed record RefundDetails(Guid Id, Guid? OrderId, Guid? ReturnTicketId, string? Type,
    string Status, long Amount, string? RefundTransactionRef, Guid? ConfirmedBy, DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt)
{
    [JsonIgnore]
    public bool ConfirmedNow { get; init; }
}
public sealed record RefundPage(List<RefundDetails> Items, int TotalCount, int PageNumber, int PageSize);
