namespace PaymentRefundModule.Presentation.DTOs;

public sealed record CheckoutPaymentByRefRequestDto(string? Type, Guid RefId);
