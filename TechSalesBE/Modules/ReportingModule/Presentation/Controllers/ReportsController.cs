using CommonModule.Domain.Exceptions;
using CommonModule.Presentation.ApiResponseModels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Messages;
using ReportingModule.Application.UseCases.Reports.GetBrandSales;
using ReportingModule.Application.UseCases.Reports.GetCategorySales;
using ReportingModule.Application.UseCases.Reports.GetCashFlowStatistics;
using ReportingModule.Application.UseCases.Reports.GetOrderStatistics;
using ReportingModule.Application.UseCases.Reports.GetReportOverview;
using ReportingModule.Application.UseCases.Reports.GetRefundStatistics;
using ReportingModule.Application.UseCases.Reports.GetRevenueTrend;
using ReportingModule.Application.UseCases.Reports.GetTopSellingProducts;
using ReportingModule.Domain.Exceptions;
using ReportingModule.Domain.Rules;
using ReportingModule.Presentation.Authorization;
using ReportingModule.Presentation.DTOs;

namespace ReportingModule.Presentation.Controllers;

[ApiController]
[Authorize(Roles = RoleAccess.ReportReaders)]
[Route("api/admin/reports")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController : ControllerBase
{
    private readonly ISender _sender;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(ISender sender, ILogger<ReportsController> logger)
    {
        _sender = sender;
        _logger = logger;
    }

    [HttpGet("cash-flow")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetCashFlowStatistics_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetCashFlowStatistics([FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        GetCashFlowStatistics_UCInput input = new GetCashFlowStatistics_UCInput(query.FromDate, query.ToDate);

        try
        {
            GetCashFlowStatistics_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<GetCashFlowStatistics_UCOutput>(output,
                ResponseMessage.CashFlowStatisticsRetrieved));
        }
        catch (CashFlowSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = CashFlowSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidCashFlowSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }

    [HttpGet("orders")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetOrderStatistics_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetOrderStatistics([FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        GetOrderStatistics_UCInput input = new GetOrderStatistics_UCInput(query.FromDate, query.ToDate);
        try
        {
            GetOrderStatistics_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<GetOrderStatistics_UCOutput>(output,
                ResponseMessage.OrderStatisticsRetrieved));
        }
        catch (OrderStatisticsSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = OrderStatisticsSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidOrderStatisticsSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }

    [HttpGet("overview")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetReportOverview_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetReportOverview([FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        GetReportOverview_UCInput input = new GetReportOverview_UCInput(query.FromDate, query.ToDate);
        try
        {
            GetReportOverview_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<GetReportOverview_UCOutput>(output,
                ResponseMessage.ReportOverviewRetrieved));
        }
        catch (RevenueSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = RevenueSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidRevenueSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }

    [HttpGet("revenue-trend")]
    [ProducesResponseType(typeof(ApiSuccessResponse<List<RevenueTrendPeriod>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetRevenueTrend([FromQuery] RevenueTrendQuery query,
        CancellationToken cancellationToken)
    {
        GetRevenueTrend_UCInput input = new GetRevenueTrend_UCInput(query.FromDate, query.ToDate, query.GroupBy);
        try
        {
            GetRevenueTrend_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<List<RevenueTrendPeriod>>(output.Periods,
                ResponseMessage.RevenueTrendRetrieved));
        }
        catch (RevenueSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = RevenueSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidRevenueSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }

    [HttpGet("refunds")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetRefundStatistics_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetRefundStatistics([FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        GetRefundStatistics_UCInput input = new GetRefundStatistics_UCInput(query.FromDate, query.ToDate);
        try
        {
            GetRefundStatistics_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<GetRefundStatistics_UCOutput>(output,
                ResponseMessage.RefundStatisticsRetrieved));
        }
        catch (RefundStatisticsSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = RefundStatisticsSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidRevenueSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }

    [HttpGet("top-products")]
    [ProducesResponseType(typeof(ApiSuccessResponse<List<TopSellingProduct>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetTopSellingProducts([FromQuery] TopSellingProductsQuery query,
        CancellationToken cancellationToken)
    {
        GetTopSellingProducts_UCInput input = new GetTopSellingProducts_UCInput(query.FromDate, query.ToDate, query.Top);
        try
        {
            GetTopSellingProducts_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<List<TopSellingProduct>>(output.Products,
                ResponseMessage.TopSellingProductsRetrieved));
        }
        catch (ProductSalesSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = ProductSalesSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidRevenueSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }

    [HttpGet("category-sales")]
    [ProducesResponseType(typeof(ApiSuccessResponse<List<CategorySalesItem>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetCategorySales([FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        GetCategorySales_UCInput input = new GetCategorySales_UCInput(query.FromDate, query.ToDate);
        try
        {
            GetCategorySales_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<List<CategorySalesItem>>(output.Categories,
                ResponseMessage.CategorySalesRetrieved));
        }
        catch (ProductSalesSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = ProductSalesSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidRevenueSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }

    [HttpGet("brand-sales")]
    [ProducesResponseType(typeof(ApiSuccessResponse<List<BrandSalesItem>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetBrandSales([FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        GetBrandSales_UCInput input = new GetBrandSales_UCInput(query.FromDate, query.ToDate);
        try
        {
            GetBrandSales_UCOutput output = await _sender.Send(input, cancellationToken);
            return Ok(new ApiSuccessResponse<List<BrandSalesItem>>(output.Brands,
                ResponseMessage.BrandSalesRetrieved));
        }
        catch (ProductSalesSourceUnavailableException exception)
        {
            _logger.LogWarning(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = ProductSalesSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidRevenueSourceData)
        {
            _logger.LogError(exception, "{Message}", exception.Message);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }
}
