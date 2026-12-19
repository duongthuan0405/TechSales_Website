using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using CommonModule.BusinessExceptions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Infrastructure.Payments.Vnpay;

internal sealed class VnpayPaymentStrategy : IPaymentGatewayStrategy
{
    private readonly VnpayOptions _options;
    private readonly HttpClient _client;
    private readonly ILogger<VnpayPaymentStrategy> _logger;

    public VnpayPaymentStrategy(HttpClient client, IOptions<VnpayOptions> options,
        ILogger<VnpayPaymentStrategy>? logger = null)
    {
        _options = options.Value;
        _client = client;
        _logger = logger ?? NullLogger<VnpayPaymentStrategy>.Instance;
    }

    public string GatewayCode => "VNPAY";

    public bool CanReuseCheckoutUrl(Payment payment, DateTimeOffset now)
    {
        if (!PaymentRules.IsPending(payment.Status) || string.IsNullOrWhiteSpace(_options.HashSecret)
            || !Uri.TryCreate(payment.PaymentUrl, UriKind.Absolute, out Uri? url)
            || !Uri.TryCreate(_options.PaymentUrl, UriKind.Absolute, out Uri? configured)
            || url.Scheme != Uri.UriSchemeHttps || url.GetLeftPart(UriPartial.Path) != configured.GetLeftPart(UriPartial.Path)
            || !string.IsNullOrEmpty(url.Fragment))
        {
            return false;
        }
        SortedDictionary<string, string> fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string part in url.Query.TrimStart('?').Split('&'))
        {
            string[] pair = part.Split('=', 2);
            if (pair.Length != 2 || !fields.TryAdd(WebUtility.UrlDecode(pair[0]), WebUtility.UrlDecode(pair[1])))
            {
                return false;
            }
        }
        if (!fields.Remove("vnp_SecureHash", out string? signature)
            || fields.GetValueOrDefault("vnp_TmnCode") != _options.TmnCode
            || fields.GetValueOrDefault("vnp_TxnRef") != payment.Id.ToString("N")
            || !long.TryParse(fields.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out long amount)
            || amount % 100 != 0 || amount / 100 != payment.Amount
            || !DateTime.TryParseExact(fields.GetValueOrDefault("vnp_ExpireDate"), "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime expires)
            || now >= new DateTimeOffset(expires, TimeSpan.FromHours(7)))
        {
            return false;
        }
        string signedQuery = string.Join("&", fields.Select(field => WebUtility.UrlEncode(field.Key) + "=" + WebUtility.UrlEncode(field.Value)));
        string expected = Sign(signedQuery);
        return signature.Length == expected.Length && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(signature.ToLowerInvariant()), Encoding.ASCII.GetBytes(expected));
    }


    public Task<PaymentCheckoutResult> CheckoutAsync(
        PaymentCheckoutRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(_options.TmnCode)
            || _options.ExpirationMinutes <= 0
            || string.IsNullOrWhiteSpace(_options.HashSecret)
            || !Uri.TryCreate(_options.PaymentUrl, UriKind.Absolute, out Uri? paymentUrl)
            || paymentUrl.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(paymentUrl.Query) || !string.IsNullOrEmpty(paymentUrl.Fragment)
            || !Uri.TryCreate(_options.ReturnUrl, UriKind.Absolute, out Uri? returnUrl)
            || (returnUrl.Scheme != Uri.UriSchemeHttps && returnUrl.Scheme != Uri.UriSchemeHttp))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentGatewayNotConfigured);
        }
        if (request.PaymentId == Guid.Empty)
        {
            throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, BusinessExceptionMessage.PaymentIdInvalid);
        }
        if (!VnpayPaymentRules.HasValidAmount(request.Amount))
        {
            throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, BusinessExceptionMessage.VnpayAmountInvalid);
        }
        if (!IPAddress.TryParse(request.ClientIpAddress, out IPAddress? clientIp))
        {
            throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, BusinessExceptionMessage.PaymentClientIpInvalid);
        }
        if (clientIp.IsIPv4MappedToIPv6)
        {
            clientIp = clientIp.MapToIPv4();
        }

        DateTimeOffset createdAt = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            .ToOffset(TimeSpan.FromHours(7));
        DateTimeOffset expiresAt = createdAt.AddMinutes(_options.ExpirationMinutes);
        SortedDictionary<string, string> parameters = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = "2.1.0",
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = _options.TmnCode,
            ["vnp_Amount"] = checked(request.Amount * 100).ToString(CultureInfo.InvariantCulture),
            ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = request.PaymentId.ToString("N"),
            ["vnp_OrderInfo"] = $"Thanh toan giao dich {request.PaymentId:N}",
            ["vnp_OrderType"] = "other",
            ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = _options.ReturnUrl,
            ["vnp_IpAddr"] = clientIp.ToString(),
            ["vnp_CreateDate"] = createdAt.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"] = expiresAt.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)
        };

        // Sign exactly the sorted, form-encoded query sent to VNPAY (spaces are '+').
        string query = string.Join("&", parameters.Select(parameter =>
            WebUtility.UrlEncode(parameter.Key) + "=" + WebUtility.UrlEncode(parameter.Value)));
        string signature = Convert.ToHexStringLower(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(_options.HashSecret), Encoding.UTF8.GetBytes(query)));
        string url = _options.PaymentUrl + "?" + query + "&vnp_SecureHash=" + signature;
        return Task.FromResult(new PaymentCheckoutResult(url, expiresAt.ToUniversalTime()));
    }

    public async Task<GatewayPaymentResult> QueryAsync(Payment payment, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(_options.QueryUrl, UriKind.Absolute, out Uri? queryUrl)
            || queryUrl.Scheme != Uri.UriSchemeHttps
            || !IPAddress.TryParse(_options.QueryIpAddress, out _)
            || string.IsNullOrWhiteSpace(_options.TmnCode) || string.IsNullOrWhiteSpace(_options.HashSecret)
            || !Uri.TryCreate(payment.PaymentUrl, UriKind.Absolute, out Uri? checkoutUrl))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentGatewayNotConfigured);
        }

        Dictionary<string, string> checkoutFields = checkoutUrl.Query.TrimStart('?').Split('&')
            .Select(part => part.Split('=', 2))
            .ToDictionary(parts => WebUtility.UrlDecode(parts[0]),
                parts => parts.Length == 2 ? WebUtility.UrlDecode(parts[1]) : string.Empty, StringComparer.Ordinal);
        if (!checkoutFields.TryGetValue("vnp_CreateDate", out string? transactionDate)
            || !DateTime.TryParseExact(transactionDate, "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentStatusUnconfirmed);
        }

        Dictionary<string, string> fields = new Dictionary<string, string>
        {
            ["vnp_RequestId"] = Guid.NewGuid().ToString("N"),
            ["vnp_Version"] = "2.1.0",
            ["vnp_Command"] = "querydr",
            ["vnp_TmnCode"] = _options.TmnCode,
            ["vnp_TxnRef"] = payment.Id.ToString("N"),
            ["vnp_TransactionDate"] = transactionDate,
            ["vnp_CreateDate"] = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7))
                .ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_IpAddr"] = _options.QueryIpAddress,
            ["vnp_OrderInfo"] = $"Truy van giao dich {payment.Id:N}"
        };
        fields["vnp_SecureHash"] = Sign(string.Join("|", new[]
        {
            fields["vnp_RequestId"], fields["vnp_Version"], fields["vnp_Command"], fields["vnp_TmnCode"],
            fields["vnp_TxnRef"], fields["vnp_TransactionDate"], fields["vnp_CreateDate"],
            fields["vnp_IpAddr"], fields["vnp_OrderInfo"]
        }));

        using HttpResponseMessage response = await _client.PostAsJsonAsync(queryUrl, fields, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("VNPAY status query rejected for Payment {PaymentId}: HTTP {StatusCode}",
                payment.Id, (int)response.StatusCode);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT,
                    BusinessExceptionMessage.PaymentGatewayQueryForbidden);
            }
        }
        response.EnsureSuccessStatusCode();
        using JsonDocument document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        JsonElement body = document.RootElement;
        string[] signedFields =
        {
            "vnp_ResponseId", "vnp_Command", "vnp_ResponseCode", "vnp_Message", "vnp_TmnCode", "vnp_TxnRef",
            "vnp_Amount", "vnp_BankCode", "vnp_PayDate", "vnp_TransactionNo", "vnp_TransactionType",
            "vnp_TransactionStatus", "vnp_OrderInfo", "vnp_PromotionCode", "vnp_PromotionAmount"
        };
        string raw = string.Join("|", signedFields.Select(field => Read(body, field)));
        string receivedHash = Read(body, "vnp_SecureHash");
        string expectedHash = Sign(raw);
        if (receivedHash.Length != expectedHash.Length
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expectedHash),
                Encoding.ASCII.GetBytes(receivedHash.ToLowerInvariant())))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentNotificationInvalid);
        }
        if (Read(body, "vnp_ResponseCode") != "00")
        {
            // Not found, throttled or query errors do not prove that an old link cannot collect money.
            return new GatewayPaymentResult(GatewayPaymentStatus.Unknown);
        }
        if (Read(body, "vnp_Command") != "querydr" || Read(body, "vnp_TmnCode") != _options.TmnCode
            || Read(body, "vnp_TxnRef") != payment.Id.ToString("N")
            || Read(body, "vnp_TransactionType") != "01"
            || !long.TryParse(Read(body, "vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out long amount)
            || amount % 100 != 0 || amount / 100 != payment.Amount)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentNotificationInvalid);
        }

        GatewayPaymentStatus status = PaymentRules.VnpayQueryStatus(Read(body, "vnp_TransactionStatus"));
        string transactionRef = Read(body, "vnp_TransactionNo");
        if (status == GatewayPaymentStatus.Success
            && (!long.TryParse(transactionRef, NumberStyles.None, CultureInfo.InvariantCulture, out long transactionNo)
                || transactionNo <= 0))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentNotificationInvalid);
        }
        return new GatewayPaymentResult(status, transactionRef);
    }

    private string Sign(string data)
    {
        return Convert.ToHexStringLower(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(_options.HashSecret), Encoding.UTF8.GetBytes(data)));
    }

    private static string Read(JsonElement body, string name)
    {
        if (!body.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return string.Empty;
        }
        return value.ToString();
    }
}
