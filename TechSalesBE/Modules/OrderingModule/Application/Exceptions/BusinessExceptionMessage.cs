namespace OrderingModule.Application.Exceptions;

internal static partial class BusinessExceptionMessage
{
    public const string InvalidCustomerId = "Mã khách hàng không hợp lệ.";
    public const string InvalidProductId = "Mã sản phẩm không hợp lệ.";
    public const string InvalidSerialNumber = OrderingModule.Domain.Exceptions.DomainExceptionMessage.InvalidOrderItemUnit;
}
