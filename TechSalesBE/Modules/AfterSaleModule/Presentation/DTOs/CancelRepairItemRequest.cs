using System.Text.Json.Serialization;

namespace AfterSaleModule.Presentation.DTOs;

public sealed record CancelRepairItemRequest(
    [property: JsonRequired] string? CancellationReason,
    [property: JsonRequired] bool ReturnedToCustomer);
