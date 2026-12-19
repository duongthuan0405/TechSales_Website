namespace ReportingModule.Application.Exceptions;

internal static class BusinessExceptionMessage
{
    internal const string StaffWorkSourceUnavailable = "Nguồn dữ liệu công việc hiện chưa sẵn sàng.";
    internal const string InvalidReportDate = "Ngày báo cáo là bắt buộc và phải có định dạng yyyy-MM-dd.";
    internal const string InvalidDateRange = "ToDate phải lớn hơn hoặc bằng FromDate.";
    internal const string CashFlowSourceUnavailable = "Nguồn dữ liệu thu và hoàn tiền hiện chưa sẵn sàng.";
    internal const string OrderStatisticsSourceUnavailable = "Nguồn dữ liệu thống kê đơn hàng hiện chưa sẵn sàng.";
    internal const string RevenueSourceUnavailable = "Nguồn dữ liệu doanh thu hiện chưa sẵn sàng.";
    internal const string InvalidRevenueGrouping = "GroupBy phải là DAY, MONTH hoặc YEAR.";
    internal const string RefundStatisticsSourceUnavailable = "Nguồn dữ liệu thống kê hoàn tiền hiện chưa sẵn sàng.";
    internal const string ProductSalesSourceUnavailable = "Nguồn dữ liệu bán hàng hoặc danh mục sản phẩm hiện chưa sẵn sàng.";
    internal const string InvalidTopProductsLimit = "Top phải từ {From} đến {To}.";
}
