using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Orders.Application.Events;
using Orders.Application.Interfaces;

namespace Orders.Functions.Listeners;

public class OrderCreatedListener(
    ILogger<OrderCreatedListener> logger,
    IOrderRepository orderRepository)
{
    [Function(nameof(OrderCreatedListener))]
    public async Task Listen(
        [RabbitMQTrigger("%OrderCreatedQueue%", ConnectionStringSetting = "RabbitMQConnection")]
        OrderCreatedEvent payload,
        CancellationToken ct)
    {
        logger.LogInformation("Processando pedido {CodigoPedido} do cliente {CodigoCliente} via RabbitMQ.",
            payload.CodigoPedido, payload.CodigoCliente);

        await orderRepository.SaveAsync(payload, ct);

        logger.LogInformation("Pedido {CodigoPedido} salvo com sucesso no MongoDB!", payload.CodigoPedido);
    }
}
