using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CommonModule.BusinessExceptions;
using Microsoft.Extensions.Options;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Payments.Vnpay;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class VnpayStatusQueryTests
{
    [Fact]
    public async Task ForbiddenQueryReportsGatewayAccessFailureInsteadOfAnUnknownTransaction()
    {
        using Handler http = new Handler("forbidden");
        using HttpClient client = new HttpClient(http);
        BusinessException error = await Assert.ThrowsAsync<BusinessException>(
            () => NewQuery(client).QueryAsync(NewPayment(), default));
        Assert.Equal(BusinessExceptionCode.CONFLICT, error.Code);
        Assert.Equal(BusinessExceptionMessage.PaymentGatewayQueryForbidden, error.Message);
    }

    [Theory]
    [InlineData("00", (int)GatewayPaymentStatus.Success)]
    [InlineData("01", (int)GatewayPaymentStatus.Pending)]
    [InlineData("02", (int)GatewayPaymentStatus.Failed)]
    [InlineData("04", (int)GatewayPaymentStatus.Unknown)]
    [InlineData("07", (int)GatewayPaymentStatus.Unknown)]
    [InlineData("not-found", (int)GatewayPaymentStatus.Unknown)]
    public async Task SignsQueryUsingOriginalCheckoutDateAndVerifiesSignedResponse(string scenario, int expected)
    {
        using Handler http = new Handler(scenario);
        using HttpClient client = new HttpClient(http);
        VnpayPaymentStrategy query = NewQuery(client);
        GatewayPaymentResult result = await query.QueryAsync(NewPayment(), default);
        Assert.Equal((GatewayPaymentStatus)expected, result.Status);
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("amount")]
    [InlineData("merchant")]
    [InlineData("reference")]
    [InlineData("type")]
    [InlineData("transaction")]
    public async Task CannotFinalizeFromTamperedOrUnmatchedResponse(string scenario)
    {
        using Handler http = new Handler(scenario);
        using HttpClient client = new HttpClient(http);
        await Assert.ThrowsAsync<BusinessException>(() => NewQuery(client).QueryAsync(NewPayment(), default));
    }

    private static VnpayPaymentStrategy NewQuery(HttpClient client)
    {
        return new VnpayPaymentStrategy(client, Options.Create(new VnpayOptions
        {
            TmnCode = "TEST", HashSecret = "secret", QueryUrl = "https://gateway.example/query",
            QueryIpAddress = "127.0.0.1"
        }));
    }

    private static Payment NewPayment()
    {
        Guid methodId = Guid.NewGuid();
        Payment payment = new Payment(PaymentType.ORDER, Guid.NewGuid(), methodId, 10000,
            new TransactionMethod(methodId, "VNPAY", TransactionMethodType.ONLINE, "VNPAY"));
        payment.SetPaymentUrl("https://gateway.example/pay?vnp_CreateDate=20261210120000");
        return payment;
    }

    private sealed class Handler : HttpMessageHandler
    {
        private readonly string _scenario;

        public Handler(string scenario)
        {
            _scenario = scenario;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_scenario == "forbidden")
            {
                return new HttpResponseMessage(HttpStatusCode.Forbidden)
                {
                    Content = new StringContent("<html>403 Forbidden</html>", Encoding.UTF8, "text/html")
                };
            }
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://gateway.example/query", request.RequestUri!.ToString());
            Dictionary<string, string> body = JsonSerializer.Deserialize<Dictionary<string, string>>(
                await request.Content!.ReadAsStringAsync(cancellationToken))!;
            Assert.Equal("querydr", body["vnp_Command"]);
            Assert.Equal("20261210120000", body["vnp_TransactionDate"]);
            Assert.Equal("127.0.0.1", body["vnp_IpAddr"]);
            string requestData = $"{body["vnp_RequestId"]}|2.1.0|querydr|TEST|{body["vnp_TxnRef"]}|20261210120000|{body["vnp_CreateDate"]}|127.0.0.1|{body["vnp_OrderInfo"]}";
            Assert.Equal(Sign(requestData), body["vnp_SecureHash"]);

            Dictionary<string, string> response = new Dictionary<string, string>
            {
                ["vnp_ResponseId"] = Guid.NewGuid().ToString("N"), ["vnp_Command"] = "querydr",
                ["vnp_ResponseCode"] = _scenario == "not-found" ? "91" : "00", ["vnp_Message"] = "Ket qua",
                ["vnp_TmnCode"] = _scenario == "merchant" ? "OTHER" : "TEST",
                ["vnp_TxnRef"] = _scenario == "reference" ? Guid.NewGuid().ToString("N") : body["vnp_TxnRef"],
                ["vnp_Amount"] = _scenario == "amount" ? "999999" : "1000000",
                ["vnp_BankCode"] = "NCB", ["vnp_PayDate"] = "20261210120100",
                ["vnp_TransactionNo"] = _scenario == "transaction" ? "0" : "123456",
                ["vnp_TransactionType"] = _scenario == "type" ? "02" : "01",
                ["vnp_TransactionStatus"] = _scenario.Length == 2 ? _scenario : "00",
                ["vnp_OrderInfo"] = "Thong tin don hang", ["vnp_PromotionCode"] = "", ["vnp_PromotionAmount"] = ""
            };
            string responseData = $"{response["vnp_ResponseId"]}|querydr|{response["vnp_ResponseCode"]}|Ket qua|{response["vnp_TmnCode"]}|{response["vnp_TxnRef"]}|{response["vnp_Amount"]}|NCB|20261210120100|{response["vnp_TransactionNo"]}|{response["vnp_TransactionType"]}|{response["vnp_TransactionStatus"]}|Thong tin don hang||";
            response["vnp_SecureHash"] = _scenario == "signature" ? new string('0', 128) : Sign(responseData);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(response), Encoding.UTF8, "application/json")
            };
        }

        private static string Sign(string data)
        {
            return Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes("secret"), Encoding.UTF8.GetBytes(data)));
        }
    }
}
