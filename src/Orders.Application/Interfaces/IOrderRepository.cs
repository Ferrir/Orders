using Orders.Application.DTOs;
using Orders.Application.Events;

namespace Orders.Application.Interfaces;

public interface IOrderRepository
{
    Task SaveAsync(OrderCreatedEvent orderEvent, CancellationToken ct = default);
    Task<(List<OrderResponse> Items, long TotalElements, decimal TotalOnOrders)> GetPagedByCustomerAsync(
        long customerId,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
