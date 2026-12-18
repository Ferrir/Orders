using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orders.Application.Events;
using Orders.Application.Interfaces;
using Orders.Application.Options;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

namespace Orders.Infrastructure.Messaging;

public class OrderPublisher(
    IConnection connection,
    IOptions<RabbitMqOptions> options,
    ILogger<OrderPublisher> logger) : IOrderPublisher
{
    // Aponta direto para a fila já configurada e escutada pelo OrderCreatedListener
    private readonly string _queueName = options.Value.OrderCreatedQueue;

    public async Task PublishOrderAsync(OrderCreatedEvent orderEvent, CancellationToken ct = default)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await channel.QueueDeclareAsync(
            queue: _queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: ct);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(orderEvent));
        var props = new BasicProperties { Persistent = true };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: _queueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: ct);

        logger.LogInformation("[Core V2] Pedido {CodigoPedido} enviado para a fila {Queue}.",
            orderEvent.CodigoPedido, _queueName);
    }
}
