namespace ReportingModule.Application.Exceptions;

public sealed class ProductSalesSourceUnavailableException : Exception
{
    public const string Code = "REPORTING_PRODUCT_SALES_SOURCE_UNAVAILABLE";

    public ProductSalesSourceUnavailableException(Exception? innerException = null)
        : base(BusinessExceptionMessage.ProductSalesSourceUnavailable, innerException)
    {
    }
}
