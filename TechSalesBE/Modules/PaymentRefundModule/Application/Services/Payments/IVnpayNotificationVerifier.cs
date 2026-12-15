namespace PaymentRefundModule.Application.Services.Payments;

internal interface IVnpayNotificationVerifier
{
    bool IsValid(Dictionary<string, string> parameters);
}
