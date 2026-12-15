using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

// TODO: Dữ liệu adapter tạm cho tuần này. Thay từng adapter bằng contract provider khi ghép thật.
// Có thể thay collection/failure flag trong test để dựng các tình huống điều phối.
internal sealed class OrderingCheckoutMockData
{
    internal static readonly Guid CustomerId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    internal static readonly Guid OtherCustomerId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    internal static readonly Guid ProductId = Guid.Parse("21000000-0000-0000-0000-000000000001");
    internal static readonly Guid SecondProductId = Guid.Parse("21000000-0000-0000-0000-000000000002");
    internal static readonly Guid InactiveProductId = Guid.Parse("21000000-0000-0000-0000-000000000003");
    internal static readonly Guid UnpricedProductId = Guid.Parse("21000000-0000-0000-0000-000000000004");
    internal static readonly Guid AddressId = Guid.Parse("22000000-0000-0000-0000-000000000001");
    internal static readonly Guid ForeignAddressId = Guid.Parse("22000000-0000-0000-0000-000000000002");
    internal static readonly Guid FailingVoucherId = Guid.Parse("23000000-0000-0000-0000-000000000007");
    internal static readonly Guid CashMethodId = Guid.Parse("24000000-0000-0000-0000-000000000001");
    internal static readonly Guid OnlineMethodId = Guid.Parse("24000000-0000-0000-0000-000000000002");

    internal object SyncRoot { get; } = new object();
    internal Dictionary<Guid, OrderingProduct> Products { get; } = new Dictionary<Guid, OrderingProduct>();
    internal Dictionary<Guid, OrderingShippingQuote> Addresses { get; } = new Dictionary<Guid, OrderingShippingQuote>();
    internal Dictionary<string, OrderingVoucher> Vouchers { get; } = new Dictionary<string, OrderingVoucher>(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<Guid, int> AvailableStock { get; } = new Dictionary<Guid, int>();
    internal Dictionary<Guid, List<OrderingInventoryItem>> Reservations { get; } = new Dictionary<Guid, List<OrderingInventoryItem>>();
    internal Dictionary<Guid, List<string>> AvailableSerialsByProduct { get; } = new Dictionary<Guid, List<string>>();
    internal Dictionary<Guid, Dictionary<Guid, List<string>>> ReservedSerialsByOrder { get; } =
        new Dictionary<Guid, Dictionary<Guid, List<string>>>();
    internal Dictionary<Guid, Guid> VoucherUses { get; } = new Dictionary<Guid, Guid>();
    internal Dictionary<(Guid CustomerId, Guid ProductId), int> CartQuantities { get; } = new Dictionary<(Guid, Guid), int>();
    internal bool FailInventoryReserve { get; set; }
    internal bool FailInventoryRelease { get; set; }
    internal bool FailVoucherUse { get; set; }
    internal bool FailVoucherRestore { get; set; }
    internal bool FailCartUpdate { get; set; }
    internal int ReserveCalls { get; set; }
    internal int ReleaseCalls { get; set; }
    internal int VoucherUseCalls { get; set; }
    internal int VoucherRestoreCalls { get; set; }
    internal int CartUpdateCalls { get; set; }
    internal int PaymentCreateCalls { get; set; }
    internal int PaymentMethodValidationCalls { get; set; }
    internal bool FailPaymentCreate { get; set; }
    internal Guid? CreatedPaymentId { get; set; }
    internal Guid? PaymentOrderId { get; set; }
    internal Guid? PaymentCustomerId { get; set; }
    internal Guid? PaymentMethodId { get; set; }
    internal Action<Guid>? BeforePaymentCreate { get; set; }

    public OrderingCheckoutMockData()
    {
        Products.Add(ProductId, new OrderingProduct(ProductId, 100_000, "ACTIVE"));
        Products.Add(SecondProductId, new OrderingProduct(SecondProductId, 250_000, "ACTIVE"));
        Products.Add(InactiveProductId, new OrderingProduct(InactiveProductId, 100_000, "INACTIVE"));
        Products.Add(UnpricedProductId, new OrderingProduct(UnpricedProductId, null, "ACTIVE"));
        Addresses.Add(AddressId, new OrderingShippingQuote(AddressId, CustomerId,
            "Nguyễn Văn A | 0900000001 | 123 Nguyễn Trãi, phường Bến Thành, TP. Hồ Chí Minh", 30_000));
        Addresses.Add(ForeignAddressId, new OrderingShippingQuote(ForeignAddressId, OtherCustomerId,
            "Khách khác | 0900000002 | 456 Lê Lợi, phường Bến Thành, TP. Hồ Chí Minh", 40_000));
        DateTimeOffset start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset end = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        OrderingVoucher normal = new OrderingVoucher(Guid.Parse("23000000-0000-0000-0000-000000000001"),
            "SAVE10", true, start, end, 20, 100_000, "PERCENTAGE", 10, 50_000, "PRODUCT");
        Vouchers.Add(normal.Code, normal);
        Vouchers.Add("INACTIVE", normal with { Id = Guid.Parse("23000000-0000-0000-0000-000000000002"), Code = "INACTIVE", IsActive = false });
        Vouchers.Add("EXPIRED", normal with { Id = Guid.Parse("23000000-0000-0000-0000-000000000003"), Code = "EXPIRED", EndsAt = start });
        Vouchers.Add("EXHAUSTED", normal with { Id = Guid.Parse("23000000-0000-0000-0000-000000000004"), Code = "EXHAUSTED", RemainingUses = 0 });
        Vouchers.Add("MINIMUM", normal with { Id = Guid.Parse("23000000-0000-0000-0000-000000000005"), Code = "MINIMUM", MinimumProductAmount = 10_000_000 });
        Vouchers.Add("SHIP50", normal with { Id = Guid.Parse("23000000-0000-0000-0000-000000000006"), Code = "SHIP50", Scope = "SHIPPING", DiscountKind = "FIXED", DiscountValue = 50_000, MaximumDiscountAmount = null });
        Vouchers.Add("FAIL_USE", normal with { Id = FailingVoucherId, Code = "FAIL_USE" });
        AvailableStock.Add(ProductId, 10);
        AvailableStock.Add(SecondProductId, 20);
        AvailableSerialsByProduct.Add(ProductId, CreateSerialFixtures(ProductId, 10));
        AvailableSerialsByProduct.Add(SecondProductId, CreateSerialFixtures(SecondProductId, 20));
        CartQuantities.Add((CustomerId, ProductId), 5);
        CartQuantities.Add((CustomerId, SecondProductId), 3);
        CartQuantities.Add((CustomerId, InactiveProductId), 1);
    }

    private static List<string> CreateSerialFixtures(Guid productId, int count)
    {
        List<string> serials = new List<string>();
        for (int index = 1; index <= count; index++)
        {
            serials.Add($"MOCK-{productId:N}-{index:D3}");
        }

        return serials;
    }
}

internal static class OrderingMockMessage
{
    internal const string InventoryFailed = "Kho mô phỏng không thể giữ hàng cho đơn này.";
    internal const string InventoryInsufficient = "Kho mô phỏng không đủ số lượng sản phẩm được chọn.";
    internal const string InventorySerialsInsufficient = "Kho mô phỏng không có đủ serial fixture cho sản phẩm được chọn.";
    internal const string InventoryReservationMismatch = "Thông tin reservation mô phỏng của đơn hàng không khớp.";
    internal const string InventoryDuplicateSerial = "Serial fixture mô phỏng đã được cấp cho reservation khác.";
    internal const string InventoryDuplicateSerialFixture = "Serial fixture mô phỏng bị trùng trong cùng sản phẩm.";
    internal const string InventoryInvalidSerialFixture = "Serial fixture mô phỏng không hợp lệ.";
    internal const string InventoryInvalidReservation = "Thông tin sản phẩm cần reserve không hợp lệ.";
    internal const string InventoryReleaseFailed = "Kho mô phỏng chưa thể giải phóng hàng đã giữ.";
    internal const string VoucherUseFailed = "Khuyến mãi mô phỏng không thể ghi nhận lượt sử dụng voucher.";
    internal const string VoucherRestoreFailed = "Khuyến mãi mô phỏng chưa thể hoàn lượt sử dụng voucher.";
    internal const string CartUpdateFailed = "Giỏ hàng mô phỏng chưa thể cập nhật các mặt hàng đã mua.";
}
