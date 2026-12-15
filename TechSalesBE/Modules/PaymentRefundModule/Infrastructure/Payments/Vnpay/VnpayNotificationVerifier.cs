using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using PaymentRefundModule.Application.Services.Payments;

namespace PaymentRefundModule.Infrastructure.Payments.Vnpay;

internal sealed class VnpayNotificationVerifier : IVnpayNotificationVerifier
{
    private readonly VnpayOptions _options;

    public VnpayNotificationVerifier(IOptions<VnpayOptions> options)
    {
        _options = options.Value;
    }

    public bool IsValid(Dictionary<string, string> parameters)
    {
        if (string.IsNullOrWhiteSpace(_options.HashSecret)
            || string.IsNullOrWhiteSpace(_options.TmnCode)
            || !parameters.TryGetValue("vnp_TmnCode", out string? tmnCode)
            || !string.Equals(tmnCode, _options.TmnCode, StringComparison.Ordinal)
            || !parameters.TryGetValue("vnp_SecureHash", out string? signature)
            || signature.Length != 128)
        {
            return false;
        }

        string data = string.Join("&", parameters
            .Where(parameter => parameter.Key.StartsWith("vnp_", StringComparison.Ordinal)
                && parameter.Key != "vnp_SecureHash" && parameter.Key != "vnp_SecureHashType"
                && !string.IsNullOrEmpty(parameter.Value))
            .OrderBy(parameter => parameter.Key, StringComparer.Ordinal)
            .Select(parameter => WebUtility.UrlEncode(parameter.Key) + "=" + WebUtility.UrlEncode(parameter.Value)));
        byte[] expected = HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(_options.HashSecret), Encoding.UTF8.GetBytes(data));
        try
        {
            return CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(signature));
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
