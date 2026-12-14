using AfterSaleModule.Domain.Exceptions;

namespace AfterSaleModule.Application.Exceptions;

internal static class BusinessExceptionMessage
{
    public static string InvalidSerial => DomainExceptionMessage.InvalidReturnSerial;
    public const string InvalidProductId = "Mã sản phẩm dùng để tra cứu không hợp lệ.";
    public const string InvalidActorId = "Danh tính người tra cứu không hợp lệ.";
}
