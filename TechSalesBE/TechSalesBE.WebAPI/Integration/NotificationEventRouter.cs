using AfterSaleModule.Contracts;
using AuthModule.Contracts;
using OrderingModule.Contracts;
using PaymentRefundModule.Contracts;
using ReviewNotificationModule.Contracts;

namespace TechSalesBE.WebAPI.Integration;

public sealed class NotificationEventRouter
{
    private readonly INotificationPublisher _publisher;
    private readonly INotificationAudience _audience;
    private readonly IOrderManagementPaymentQuery _orders;
    private readonly IReturnRefundSummary _returns;
    private readonly IRepairPaymentQuery _repairs;
    private readonly IReviewNotificationRecipient _reviews;
    private readonly IPaymentNotificationQuery _payments;
    private readonly ILogger<NotificationEventRouter> _logger;

    public NotificationEventRouter(INotificationPublisher publisher, INotificationAudience audience,
        IOrderManagementPaymentQuery orders, IReturnRefundSummary returns, IRepairPaymentQuery repairs,
        IReviewNotificationRecipient reviews, IPaymentNotificationQuery payments,
        ILogger<NotificationEventRouter> logger)
    {
        _publisher = publisher;
        _audience = audience;
        _orders = orders;
        _returns = returns;
        _repairs = repairs;
        _reviews = reviews;
        _payments = payments;
        _logger = logger;
    }

    public async Task DispatchAsync(string action, Guid? referenceId, Guid? actorId,
        CancellationToken cancellationToken)
    {
        if (!referenceId.HasValue || referenceId.Value == Guid.Empty)
        {
            return;
        }

        try
        {
            Guid id = referenceId.Value;
            if (action == "ORDER_CREATED")
            {
                await NotifyStaffAsync("STAFF_ORDER", id, "Đơn hàng mới chờ duyệt",
                    "Có đơn hàng mới cần kiểm tra và duyệt.", actorId, cancellationToken);
                return;
            }

            if (action is "ORDER_APPROVED" or "ORDER_SHIPPED" or "ORDER_DELIVERED" or "ORDER_CANCELLED")
            {
                ManagedOrderPaymentSnapshot? order = await _orders.GetAsync(id, cancellationToken);
                if (order == null)
                {
                    return;
                }

                if (action == "ORDER_CANCELLED" && actorId == order.CustomerId)
                {
                    await NotifyStaffAsync("STAFF_ORDER", id, "Khách đã hủy đơn hàng",
                        "Đơn hàng đã được khách hủy. Kiểm tra các công việc còn lại của đơn.", actorId,
                        cancellationToken);
                    return;
                }

                (string title, string content) = action switch
                {
                    "ORDER_APPROVED" => ("Đơn hàng đã được duyệt", "Cửa hàng đã duyệt đơn hàng của bạn."),
                    "ORDER_SHIPPED" => ("Đơn hàng đang giao", "Đơn hàng của bạn đã được chuyển sang giao hàng."),
                    "ORDER_DELIVERED" => ("Đơn hàng đã giao", "Đơn hàng của bạn đã được xác nhận giao thành công."),
                    _ => ("Đơn hàng đã hủy", "Đơn hàng của bạn đã bị hủy.")
                };
                await NotifyAsync(order.CustomerId, "ORDER", id, title, content, actorId, cancellationToken);
                return;
            }

            if (action is "RETURN_CREATED" or "RETURN_REVIEWED" or "RETURN_COMPLETED" or "RETURN_CANCELLED")
            {
                ReturnRefundSummary? ticket = await _returns.GetAsync(id, cancellationToken);
                if (ticket == null)
                {
                    return;
                }

                (string title, string content) = action switch
                {
                    "RETURN_CREATED" => ("Đã lập phiếu trả hàng", "Cửa hàng đã tiếp nhận hàng trả của bạn."),
                    "RETURN_REVIEWED" => ("Đã có kết quả kiểm tra hàng trả", "Xem quyết định xử lý cho từng máy trong phiếu trả hàng."),
                    "RETURN_COMPLETED" => ("Phiếu trả hàng đã hoàn tất", "Quá trình trả hàng đã hoàn tất."),
                    _ => ("Phiếu trả hàng đã hủy", "Phiếu trả hàng của bạn đã bị hủy.")
                };
                await NotifyAsync(ticket.CustomerId, "RETURN", id, title, content, actorId, cancellationToken);
                return;
            }

            if (action is "REPAIR_CREATED" or "REPAIR_ITEM_REVIEWED" or "REPAIR_QUOTE_APPROVED" or
                "REPAIR_ITEM_FINISHED" or "REPAIR_ITEMS_DELIVERED" or "REPAIR_ITEM_CANCELLED")
            {
                RepairPaymentSnapshot? ticket = await _repairs.GetAsync(id, cancellationToken);
                if (ticket == null)
                {
                    return;
                }

                (string title, string content) = action switch
                {
                    "REPAIR_CREATED" => ("Đã lập phiếu sửa chữa", "Cửa hàng đã tiếp nhận máy sửa chữa của bạn."),
                    "REPAIR_ITEM_REVIEWED" => ("Đã có kết quả kiểm tra máy", "Xem kết luận và báo giá sửa chữa của cửa hàng."),
                    "REPAIR_QUOTE_APPROVED" => ("Báo giá sửa chữa đã được chấp thuận", "Cửa hàng đã ghi nhận việc chấp thuận báo giá."),
                    "REPAIR_ITEM_FINISHED" => ("Máy đã sửa xong", "Máy của bạn đã hoàn tất sửa chữa. Xem phiếu để biết bước tiếp theo."),
                    "REPAIR_ITEMS_DELIVERED" => ("Đã bàn giao máy sửa", "Cửa hàng đã xác nhận bàn giao máy."),
                    _ => ("Đã hủy sửa một máy", "Một máy trong phiếu sửa chữa đã được hủy xử lý.")
                };
                await NotifyAsync(ticket.CustomerId, "REPAIR", id, title, content, actorId, cancellationToken);
                return;
            }

            if (action == "REVIEW_RESPONSE_CREATED")
            {
                ReviewNotificationRecipient? recipient = await _reviews.GetAsync(id, cancellationToken);
                if (recipient != null)
                {
                    await NotifyAsync(recipient.UserId, "REVIEW", recipient.ProductId,
                        "Cửa hàng đã phản hồi đánh giá", "Xem phản hồi mới cho đánh giá sản phẩm của bạn.",
                        actorId, cancellationToken);
                }
                return;
            }

            if (action is "PAYMENT_GATEWAY_SUCCEEDED" or "PAYMENT_GATEWAY_FAILED" or "PAYMENT_CASH_CONFIRMED")
            {
                PaymentNotificationReference? payment = await _payments.GetPaymentAsync(id, cancellationToken);
                if (payment == null || payment.ReferenceId == Guid.Empty)
                {
                    return;
                }

                Guid? customerId;
                if (payment.Type == "ORDER")
                {
                    ManagedOrderPaymentSnapshot? order = await _orders.GetAsync(payment.ReferenceId, cancellationToken);
                    if (order?.IsCancelled == true && action == "PAYMENT_GATEWAY_FAILED")
                    {
                        return;
                    }
                    customerId = order?.CustomerId;
                }
                else if (payment.Type == "REPAIR")
                {
                    customerId = (await _repairs.GetAsync(payment.ReferenceId, cancellationToken))?.CustomerId;
                }
                else
                {
                    return;
                }
                if (customerId.HasValue)
                {
                    string kind = payment.Type == "ORDER" ? "ORDER" : "REPAIR";
                    string title = action == "PAYMENT_GATEWAY_FAILED" ? "Thanh toán chưa thành công" : "Đã nhận thanh toán";
                    string content = action == "PAYMENT_GATEWAY_FAILED"
                        ? "Giao dịch thanh toán thất bại. Vui lòng kiểm tra và thử lại."
                        : "Cửa hàng đã ghi nhận khoản thanh toán của bạn.";
                    await NotifyAsync(customerId.Value, kind, payment.ReferenceId, title, content, actorId,
                        cancellationToken);
                }
                return;
            }

            if (action is "REFUND_CREATED" or "REFUND_CONFIRMED")
            {
                RefundNotificationReference? refund = await _payments.GetRefundAsync(id, cancellationToken);
                if (refund == null)
                {
                    return;
                }

                ManagedOrderPaymentSnapshot? order = await _orders.GetAsync(refund.OrderId, cancellationToken);
                if (order != null)
                {
                    string kind = refund.ReturnTicketId.HasValue ? "RETURN" : "ORDER";
                    Guid targetId = refund.ReturnTicketId ?? refund.OrderId;
                    string title = action == "REFUND_CREATED" ? "Đã lập phiếu hoàn tiền" : "Đã hoàn tiền";
                    string content = action == "REFUND_CREATED"
                        ? "Khoản hoàn đang chờ nhân viên thực chi."
                        : "Cửa hàng đã xác nhận hoàn tiền cho bạn.";
                    await NotifyAsync(order.CustomerId, kind, targetId, title, content, actorId, cancellationToken);
                }

                if (action == "REFUND_CREATED")
                {
                    await NotifyStaffAsync("STAFF_REFUND", refund.OrderId, "Có khoản hoàn tiền cần xử lý",
                        "Kiểm tra phiếu hoàn tiền và xác nhận sau khi thực chi.", actorId, cancellationToken);
                }
            }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(error, "Notification dispatch failed for {Action} {ReferenceId}", action, referenceId);
        }
    }

    private async Task NotifyStaffAsync(string kind, Guid referenceId, string title, string content,
        Guid? actorId, CancellationToken cancellationToken)
    {
        List<Guid> staffIds = await _audience.GetStaffIdsAsync(cancellationToken);
        foreach (Guid staffId in staffIds)
        {
            await NotifyAsync(staffId, kind, referenceId, title, content, actorId, cancellationToken);
        }
    }

    private Task NotifyAsync(Guid userId, string kind, Guid referenceId, string title, string content,
        Guid? actorId, CancellationToken cancellationToken)
    {
        if (userId == actorId)
        {
            return Task.CompletedTask;
        }

        return _publisher.PublishAsync(userId, kind, referenceId, title, content, cancellationToken);
    }
}
