using CommonModule.BusinessExceptions;
using Microsoft.Extensions.Logging;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockOrderingInventoryAdapter : IOrderingInventory
{
    private readonly OrderingCheckoutMockData _data;
    private readonly ILogger<MockOrderingInventoryAdapter>? _logger;

    public MockOrderingInventoryAdapter(
        OrderingCheckoutMockData data,
        ILogger<MockOrderingInventoryAdapter>? logger = null)
    {
        _data = data;
        _logger = logger;
    }

    public MockOrderingInventoryAdapter(ILogger<MockOrderingInventoryAdapter> logger)
        : this(new OrderingCheckoutMockData(), logger)
    {
    }

    public Task ReserveAsync(
        Guid orderId,
        List<OrderingInventoryItem> items,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Gọi contract Inventory thật; lúc tạo đơn chỉ giữ số lượng, không gán serial.
        lock (_data.SyncRoot)
        {
            _data.ReserveCalls++;
            if (_data.FailInventoryReserve)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.InventoryFailed);
            }

            Dictionary<Guid, int> requestedQuantities = NormalizeItems(items);
            if (_data.Reservations.TryGetValue(orderId, out List<OrderingInventoryItem>? existingReservation))
            {
                Dictionary<Guid, int> existingQuantities = NormalizeItems(existingReservation);
                if (!HaveSameQuantities(requestedQuantities, existingQuantities))
                {
                    throw new BusinessException(
                        BusinessExceptionCode.CONFLICT,
                        OrderingMockMessage.InventoryReservationMismatch);
                }

                if (!_data.ReservedSerialsByOrder.TryGetValue(orderId, out Dictionary<Guid, List<string>>? existingSerials)
                    || !HasExpectedSerialCounts(existingQuantities, existingSerials))
                {
                    throw new BusinessException(
                        BusinessExceptionCode.CONFLICT,
                        OrderingMockMessage.InventoryReservationMismatch);
                }

                foreach (KeyValuePair<Guid, List<string>> serialsByProduct in existingSerials)
                {
                    EnsureValidSerialFixture(serialsByProduct.Value);
                }

                return Task.CompletedTask;
            }

            if (_data.ReservedSerialsByOrder.ContainsKey(orderId))
            {
                throw new BusinessException(
                    BusinessExceptionCode.CONFLICT,
                    OrderingMockMessage.InventoryReservationMismatch);
            }

            Dictionary<Guid, List<string>> serialsToReserve = new Dictionary<Guid, List<string>>();
            HashSet<(Guid ProductId, string SerialNumber)> reservedSerials = GetReservedSerialSet();
            HashSet<(Guid ProductId, string SerialNumber)> selectedSerials =
                new HashSet<(Guid ProductId, string SerialNumber)>();

            foreach (KeyValuePair<Guid, int> requested in requestedQuantities)
            {
                _data.AvailableStock.TryGetValue(requested.Key, out int available);
                if (requested.Value > available)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.InventoryInsufficient);
                }

                if (!_data.AvailableSerialsByProduct.TryGetValue(requested.Key, out List<string>? availableSerials))
                {
                    throw new BusinessException(
                        BusinessExceptionCode.CONFLICT,
                        OrderingMockMessage.InventorySerialsInsufficient);
                }

                EnsureValidSerialFixture(availableSerials);
                if (availableSerials.Count < requested.Value)
                {
                    throw new BusinessException(
                        BusinessExceptionCode.CONFLICT,
                        OrderingMockMessage.InventorySerialsInsufficient);
                }

                List<string> selected = availableSerials.Take(requested.Value).ToList();
                foreach (string serialNumber in selected)
                {
                    (Guid ProductId, string SerialNumber) serialKey = (requested.Key, serialNumber);
                    if (reservedSerials.Contains(serialKey) || !selectedSerials.Add(serialKey))
                    {
                        throw new BusinessException(
                            BusinessExceptionCode.CONFLICT,
                            OrderingMockMessage.InventoryDuplicateSerial);
                    }
                }

                serialsToReserve.Add(requested.Key, selected);
            }

            List<OrderingInventoryItem> normalizedItems = requestedQuantities
                .Select(item => new OrderingInventoryItem(item.Key, item.Value))
                .ToList();

            foreach (OrderingInventoryItem item in normalizedItems)
            {
                _data.AvailableStock[item.ProductId] -= item.Quantity;
                _data.AvailableSerialsByProduct[item.ProductId].RemoveRange(0, item.Quantity);
            }

            _data.Reservations.Add(orderId, normalizedItems);
            _data.ReservedSerialsByOrder.Add(orderId, serialsToReserve);
            return Task.CompletedTask;
        }
    }

    public Task AssignUnitsAsync(Guid orderId, List<OrderingProductSerial> units, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task<List<OrderingProductSerial>> GetReservedUnitsAsync(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_data.SyncRoot)
        {
            if (!_data.Reservations.TryGetValue(orderId, out List<OrderingInventoryItem>? reservation))
            {
                return Task.FromResult(new List<OrderingProductSerial>());
            }

            if (!_data.ReservedSerialsByOrder.TryGetValue(orderId, out Dictionary<Guid, List<string>>? serialsByProduct))
            {
                throw new BusinessException(
                    BusinessExceptionCode.CONFLICT,
                    OrderingMockMessage.InventoryReservationMismatch);
            }

            List<OrderingProductSerial> result = new List<OrderingProductSerial>();
            HashSet<(Guid ProductId, string SerialNumber)> seenSerials =
                new HashSet<(Guid ProductId, string SerialNumber)>();

            foreach (OrderingInventoryItem item in reservation)
            {
                if (!serialsByProduct.TryGetValue(item.ProductId, out List<string>? serialNumbers)
                    || serialNumbers.Count != item.Quantity)
                {
                    throw new BusinessException(
                        BusinessExceptionCode.CONFLICT,
                        OrderingMockMessage.InventoryReservationMismatch);
                }

                foreach (string serialNumber in serialNumbers)
                {
                    EnsureValidSerialFixture(serialNumber);
                    if (!seenSerials.Add((item.ProductId, serialNumber)))
                    {
                        throw new BusinessException(
                            BusinessExceptionCode.CONFLICT,
                            OrderingMockMessage.InventoryDuplicateSerialFixture);
                    }

                    result.Add(new OrderingProductSerial(item.ProductId, serialNumber));
                }
            }

            Dictionary<Guid, int> expectedQuantities = NormalizeItems(reservation);
            if (!HasExpectedSerialCounts(expectedQuantities, serialsByProduct))
            {
                throw new BusinessException(
                    BusinessExceptionCode.CONFLICT,
                    OrderingMockMessage.InventoryReservationMismatch);
            }

            return Task.FromResult(result);
        }
    }

    public Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_data.SyncRoot)
        {
            _data.ReleaseCalls++;
            if (_data.FailInventoryRelease)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.InventoryReleaseFailed);
            }

            if (_data.Reservations.TryGetValue(orderId, out List<OrderingInventoryItem>? items))
            {
                foreach (OrderingInventoryItem item in items)
                {
                    _data.AvailableStock[item.ProductId] += item.Quantity;
                }

                if (_data.ReservedSerialsByOrder.TryGetValue(orderId, out Dictionary<Guid, List<string>>? serialsByProduct))
                {
                    foreach (KeyValuePair<Guid, List<string>> serials in serialsByProduct)
                    {
                        if (!_data.AvailableSerialsByProduct.TryGetValue(serials.Key, out List<string>? availableSerials))
                        {
                            availableSerials = new List<string>();
                            _data.AvailableSerialsByProduct.Add(serials.Key, availableSerials);
                        }

                        HashSet<string> availableSet = new HashSet<string>(availableSerials, StringComparer.Ordinal);
                        for (int index = serials.Value.Count - 1; index >= 0; index--)
                        {
                            string serialNumber = serials.Value[index];
                            if (!availableSet.Contains(serialNumber))
                            {
                                availableSerials.Insert(0, serialNumber);
                                availableSet.Add(serialNumber);
                            }
                        }
                    }

                    _data.ReservedSerialsByOrder.Remove(orderId);
                }

                _data.Reservations.Remove(orderId);
            }

            return Task.CompletedTask;
        }
    }

    public Task MarkUnitsSoldAsync(
        Guid orderId,
        List<OrderingProductSerial> units,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (units.Count == 0)
        {
            return Task.CompletedTask;
        }

        _logger?.LogWarning(
            "Mock Ordering Inventory adapter received {UnitCount} units. No Inventory data was updated.",
            units.Count);

        return Task.CompletedTask;
    }

    private static Dictionary<Guid, int> NormalizeItems(List<OrderingInventoryItem> items)
    {
        if (items == null || items.Count == 0)
        {
            throw new BusinessException(
                BusinessExceptionCode.BAD_REQUEST,
                OrderingMockMessage.InventoryInvalidReservation);
        }

        Dictionary<Guid, int> quantities = new Dictionary<Guid, int>();
        foreach (OrderingInventoryItem item in items)
        {
            if (item == null || item.ProductId == Guid.Empty || item.Quantity <= 0)
            {
                throw new BusinessException(
                    BusinessExceptionCode.BAD_REQUEST,
                    OrderingMockMessage.InventoryInvalidReservation);
            }

            if (quantities.TryGetValue(item.ProductId, out int currentQuantity))
            {
                quantities[item.ProductId] = checked(currentQuantity + item.Quantity);
            }
            else
            {
                quantities.Add(item.ProductId, item.Quantity);
            }
        }

        return quantities;
    }

    private static bool HaveSameQuantities(
        Dictionary<Guid, int> first,
        Dictionary<Guid, int> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        foreach (KeyValuePair<Guid, int> item in first)
        {
            if (!second.TryGetValue(item.Key, out int quantity) || quantity != item.Value)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasExpectedSerialCounts(
        Dictionary<Guid, int> expectedQuantities,
        Dictionary<Guid, List<string>> serialsByProduct)
    {
        if (expectedQuantities.Count != serialsByProduct.Count)
        {
            return false;
        }

        foreach (KeyValuePair<Guid, int> expected in expectedQuantities)
        {
            if (!serialsByProduct.TryGetValue(expected.Key, out List<string>? serials)
                || serials.Count != expected.Value)
            {
                return false;
            }
        }

        return true;
    }

    private static void EnsureValidSerialFixture(List<string> serialNumbers)
    {
        HashSet<string> seenSerials = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? serialNumber in serialNumbers)
        {
            EnsureValidSerialFixture(serialNumber);
            if (!seenSerials.Add(serialNumber!))
            {
                throw new BusinessException(
                    BusinessExceptionCode.CONFLICT,
                    OrderingMockMessage.InventoryDuplicateSerialFixture);
            }
        }
    }

    private static void EnsureValidSerialFixture(string? serialNumber)
    {
        if (string.IsNullOrWhiteSpace(serialNumber))
        {
            throw new BusinessException(
                BusinessExceptionCode.CONFLICT,
                OrderingMockMessage.InventoryInvalidSerialFixture);
        }
    }

    private HashSet<(Guid ProductId, string SerialNumber)> GetReservedSerialSet()
    {
        HashSet<(Guid ProductId, string SerialNumber)> serials =
            new HashSet<(Guid ProductId, string SerialNumber)>();
        foreach (KeyValuePair<Guid, Dictionary<Guid, List<string>>> orderReservation in _data.ReservedSerialsByOrder)
        {
            foreach (KeyValuePair<Guid, List<string>> productReservation in orderReservation.Value)
            {
                foreach (string serialNumber in productReservation.Value)
                {
                    serials.Add((productReservation.Key, serialNumber));
                }
            }
        }

        return serials;
    }
}
