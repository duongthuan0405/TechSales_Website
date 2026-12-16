using CommonModule.Domain.Exceptions;
using ReportingModule.Domain.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class CashFlowRules
{
    internal static CashFlowTotals Calculate(CashFlowTransactions transactions, ReportPeriod period)
    {
        Dictionary<Guid, CashFlowPayment> payments = new Dictionary<Guid, CashFlowPayment>();
        Dictionary<Guid, CashFlowRefund> refunds = new Dictionary<Guid, CashFlowRefund>();
        long orderCollected = 0;
        long repairCollected = 0;
        long returnRefunded = 0;
        long cancellationRefunded = 0;

        foreach (CashFlowPayment payment in transactions.Payments)
        {
            if (!IsInPeriod(payment.CompletedAt, period))
            {
                continue;
            }

            if (payment.Id == Guid.Empty || !HasSource(payment.SourceId) || payment.Amount < 0)
            {
                throw InvalidSourceData();
            }

            if (!AddTransaction(payments, payment.Id, payment))
            {
                continue;
            }

            switch (payment.Type)
            {
                case "ORDER":
                    orderCollected = checked(orderCollected + payment.Amount);
                    break;
                case "REPAIR":
                    repairCollected = checked(repairCollected + payment.Amount);
                    break;
                default:
                    throw InvalidSourceData();
            }
        }

        foreach (CashFlowRefund refund in transactions.Refunds)
        {
            if (!IsInPeriod(refund.CompletedAt, period))
            {
                continue;
            }

            if (refund.Id == Guid.Empty || !HasSource(refund.OrderId) || refund.Amount < 0)
            {
                throw InvalidSourceData();
            }

            if (!AddTransaction(refunds, refund.Id, refund))
            {
                continue;
            }

            switch (refund.Type)
            {
                case "ORDER_RETURN" when HasSource(refund.ReturnTicketId):
                    returnRefunded = checked(returnRefunded + refund.Amount);
                    break;
                case "ORDER_CANCELATION" when !refund.ReturnTicketId.HasValue:
                    cancellationRefunded = checked(cancellationRefunded + refund.Amount);
                    break;
                default:
                    throw InvalidSourceData();
            }
        }

        List<CashFlowPayment> repeatedCollections = payments.Values
            .GroupBy(payment => (payment.Type, payment.SourceId))
            .Where(group => group.Count() > 1)
            .SelectMany(group => group)
            .ToList();

        return new CashFlowTotals(orderCollected, repairCollected, returnRefunded, cancellationRefunded,
            payments.Count, refunds.Count, repeatedCollections);
    }

    private static bool IsInPeriod(DateTimeOffset? completedAt, ReportPeriod period)
    {
        if (!completedAt.HasValue)
        {
            throw InvalidSourceData();
        }

        return period.Contains(completedAt.Value);
    }

    private static bool HasSource(Guid? sourceId)
    {
        return sourceId.HasValue && sourceId.Value != Guid.Empty;
    }

    private static bool AddTransaction<T>(Dictionary<Guid, T> transactions, Guid id, T transaction)
        where T : class
    {
        if (transactions.TryAdd(id, transaction))
        {
            return true;
        }

        if (!EqualityComparer<T>.Default.Equals(transactions[id], transaction))
        {
            throw InvalidSourceData();
        }

        return false;
    }

    private static DomainException InvalidSourceData()
    {
        return new DomainException(DomainExceptionCode.InvalidCashFlowSourceData,
            DomainExceptionMessage.InvalidCashFlowSourceData);
    }
}

internal sealed record CashFlowTotals(long OrderCollectedAmount, long RepairCollectedAmount,
    long ReturnRefundAmount, long CancellationRefundAmount, int SuccessfulPaymentCount, int SuccessfulRefundCount,
    List<CashFlowPayment> RepeatedCollections)
{
    internal long TotalCollectedAmount => checked(OrderCollectedAmount + RepairCollectedAmount);
    internal long TotalRefundedAmount => checked(ReturnRefundAmount + CancellationRefundAmount);
    internal long NetCollectedAmount => TotalCollectedAmount - TotalRefundedAmount;
}
