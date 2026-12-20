namespace AfterSaleModule.Domain.ValueObjects;

// Ownership and source order are resolved from the shared serial lookup, never supplied by the client.
internal sealed record RepairIntakeItemData(Guid OrderId, Guid CustomerId, Guid ProductId,
    string SerialNumber, string ProblemDescription, string ReceivedCondition);
