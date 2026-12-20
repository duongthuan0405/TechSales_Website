namespace AfterSaleModule.Domain.ValueObjects;

// Trusted facts resolved by the backend for the current sale, never supplied as ownership claims by FE.
internal sealed record ReturnIntakeUnit(Guid OrderId, Guid CustomerId, Guid ProductId,
    string SerialNumber, bool IsDelivered, bool IsHeld, bool IsAlreadyReturned);
