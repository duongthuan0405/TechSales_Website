using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CommonModule.BusinessExceptions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Infrastructure.Payments.Vnpay;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class VnpayPaymentStrategyTests
{
    [Theory]
    [InlineData("valid", true)]
    [InlineData("expired", false)]
    [InlineData("amount", false)]
    [InlineData("host", false)]
    [InlineData("signature", false)]
    [InlineData("reference", false)]
    [InlineData("paid", false)]
    public async Task Reuses_only_the_same_signed_unexpired_checkout(string scenario, bool expected)
    {
        VnpayPaymentStrategy strategy = CreateStrategy();
        Guid method = Guid.NewGuid();
        Payment payment = new Payment(PaymentType.ORDER, Guid.NewGuid(), method, 10000,
            new TransactionMethod(method, "VNPay", TransactionMethodType.ONLINE, "VNPAY"));
        var result = await strategy.CheckoutAsync(new PaymentCheckoutRequest(payment.Id, payment.Amount, "127.0.0.1"));
        string url = result.PaymentUrl;
        if (scenario == "amount") url = url.Replace("vnp_Amount=1000000", "vnp_Amount=2000000");
        if (scenario == "host") url = url.Replace("sandbox.vnpayment.vn", "example.com");
        if (scenario == "signature") url = url.Replace("vnp_SecureHash=", "vnp_SecureHash=0");
        if (scenario == "reference") url = url.Replace(payment.Id.ToString("N"), Guid.NewGuid().ToString("N"));
        payment.SetPaymentUrl(url);
        if (scenario == "paid") payment.ConfirmOnline("12345");
        Assert.Equal(expected, strategy.CanReuseCheckoutUrl(payment, scenario == "expired" ? result.ExpiresAt!.Value : DateTimeOffset.UtcNow));
    }
    [Theory]
    [InlineData(5)]
    [InlineData(30)]
    public async Task UsesConfiguredExpiration(int minutes)
    {
        PaymentCheckoutResult result = await CreateStrategy(minutes).CheckoutAsync(
            new PaymentCheckoutRequest(Guid.NewGuid(), 10000, "127.0.0.1"));
        var query = QueryHelpers.ParseQuery(new Uri(result.PaymentUrl).Query);
        DateTime created = DateTime.ParseExact(query["vnp_CreateDate"].ToString(), "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        DateTime expires = DateTime.ParseExact(query["vnp_ExpireDate"].ToString(), "yyyyMMddHHmmss", CultureInfo.InvariantCulture);

        Assert.Equal(TimeSpan.FromMinutes(minutes), expires - created);
        Assert.Equal(new DateTimeOffset(expires, TimeSpan.FromHours(7)).ToUniversalTime(), result.ExpiresAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task RejectsInvalidExpiration(int minutes)
    {
        await Assert.ThrowsAsync<BusinessException>(() => CreateStrategy(minutes).CheckoutAsync(
            new PaymentCheckoutRequest(Guid.NewGuid(), 10000, "127.0.0.1")));
    }

    [Fact]
    public async Task CreatesSignedUrlWithVndAmountPaymentReferenceAndVietnamTime()
    {
        Guid paymentId = Guid.NewGuid();
        DateTime before = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
        PaymentCheckoutResult result = await CreateStrategy().CheckoutAsync(
            new PaymentCheckoutRequest(paymentId, 100000, "::ffff:192.0.2.10"));
        DateTime after = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
        Uri url = new Uri(result.PaymentUrl);
        var parameters = QueryHelpers.ParseQuery(url.Query);

        Assert.Equal("sandbox.vnpayment.vn", url.Host);
        Assert.Equal("/paymentv2/vpcpay.html", url.AbsolutePath);
        Assert.Equal("10000000", parameters["vnp_Amount"].ToString());
        Assert.Equal(paymentId.ToString("N"), parameters["vnp_TxnRef"].ToString());
        Assert.Equal("192.0.2.10", parameters["vnp_IpAddr"].ToString());
        Assert.Equal("https://example.com/return?source=test&text=a b+c", parameters["vnp_ReturnUrl"].ToString());
        Assert.Equal("VND", parameters["vnp_CurrCode"].ToString());
        Assert.Equal("2.1.0", parameters["vnp_Version"].ToString());
        DateTime created = DateTime.ParseExact(parameters["vnp_CreateDate"].ToString(), "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        DateTime expires = DateTime.ParseExact(parameters["vnp_ExpireDate"].ToString(), "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        Assert.InRange(created, before.AddSeconds(-1), after);
        Assert.Equal(TimeSpan.FromMinutes(15), expires - created);

        string rawQuery = url.Query.TrimStart('?');
        int signatureStart = rawQuery.LastIndexOf("&vnp_SecureHash=", StringComparison.Ordinal);
        string signedQuery = rawQuery.Substring(0, signatureStart);
        string[] keys = signedQuery.Split('&').Select(pair => pair.Split('=')[0]).ToArray();
        Assert.Equal(keys.OrderBy(key => key, StringComparer.Ordinal), keys);
        Assert.Contains("Thanh+toan+giao+dich+", signedQuery);
        Assert.Contains("%26text%3Da+b%2Bc", signedQuery);
        string expectedSignature = Convert.ToHexStringLower(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes("test-secret"), Encoding.UTF8.GetBytes(signedQuery)));
        Assert.Equal(expectedSignature, parameters["vnp_SecureHash"].ToString());
        Assert.DoesNotContain("test-secret", result.PaymentUrl);
        Assert.False(parameters.ContainsKey("vnp_IpnUrl"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10000000000)]
    [InlineData(long.MaxValue)]
    public async Task RejectsInvalidOrOverflowingAmount(long amount)
    {
        await Assert.ThrowsAsync<BusinessException>(() => CreateStrategy().CheckoutAsync(
            new PaymentCheckoutRequest(Guid.NewGuid(), amount, "127.0.0.1")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-an-ip")]
    public async Task RejectsMissingOrInvalidClientIp(string? ip)
    {
        await Assert.ThrowsAsync<BusinessException>(() => CreateStrategy().CheckoutAsync(
            new PaymentCheckoutRequest(Guid.NewGuid(), 10000, ip)));
    }

    [Fact]
    public async Task RejectsMissingCredentials()
    {
        VnpayPaymentStrategy strategy = new VnpayPaymentStrategy(new HttpClient(), Options.Create(new VnpayOptions()));
        await Assert.ThrowsAsync<BusinessException>(() => strategy.CheckoutAsync(
            new PaymentCheckoutRequest(Guid.NewGuid(), 10000, "127.0.0.1")));
    }

    private static VnpayPaymentStrategy CreateStrategy(int expirationMinutes = 15)
    {
        return new VnpayPaymentStrategy(new HttpClient(), Options.Create(new VnpayOptions
        {
            ExpirationMinutes = expirationMinutes,
            TmnCode = "TESTCODE",
            HashSecret = "test-secret",
            PaymentUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
            ReturnUrl = "https://example.com/return?source=test&text=a b+c"
        }));
    }
}
