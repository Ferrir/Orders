using Orders.Application.Events;
using Orders.Application.Interfaces;

namespace Orders.Application.Commands;

public record PublishOrderCommand(OrderCreatedEvent OrderEvent) : IRequest<bool>;

public class PublishOrderCommandHandler(IOrderPublisher publisher)
    : IRequestHandler<PublishOrderCommand, bool>
{
    public async Task<bool> HandleAsync(PublishOrderCommand request, CancellationToken ct = default)
    {
        await publisher.PublishOrderAsync(request.OrderEvent, ct);
        return true;
    }
}
