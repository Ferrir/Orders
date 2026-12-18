using Orders.Application.Events;

namespace Orders.Application.Interfaces;

public interface IOrderPublisher
{
    Task PublishOrderAsync(OrderCreatedEvent orderEvent, CancellationToken ct = default);
}
