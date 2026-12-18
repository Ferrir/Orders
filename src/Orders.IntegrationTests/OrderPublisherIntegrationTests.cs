using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;
using Orders.Application.Events;
using Orders.Application.Options;
using Orders.Infrastructure.Messaging;
using Xunit;

namespace Orders.IntegrationTests;

public class OrderPublisherIntegrationTests : IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-management")
        .Build();

    private IConnection _connection = null!;

    public async ValueTask InitializeAsync()
    {
        await _rabbitContainer.StartAsync();
        var factory = new ConnectionFactory { Uri = new Uri(_rabbitContainer.GetConnectionString()) };
        _connection = await factory.CreateConnectionAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        await _rabbitContainer.DisposeAsync();
    }

    [Fact]
    public async Task PublishOrderAsync_DeveEnviarMensagemRealParaFilaConfiguradaNoRabbitMQ()
    {
        var ct = TestContext.Current.CancellationToken;
        const string queueName = "orders-created-test-queue";

        var options = Options.Create(new RabbitMqOptions
        {
            OrderCreatedQueue = queueName
        });

        var publisher = new OrderPublisher(_connection, options, NullLogger<OrderPublisher>.Instance);

        var orderEvent = new OrderCreatedEvent(
            CodigoPedido: 5001,
            CodigoCliente: 99,
            Itens: [new OrderItem("Teclado", 1, 250.00m)],
            Total: 250.00m,
            CreatedAt: DateTimeOffset.UtcNow);

        // Act: publica na fila configurada via IOptions
        await publisher.PublishOrderAsync(orderEvent, ct);

        // Assert: lê a mensagem exatamente da fila configurada
        await using var channel = await _connection.CreateChannelAsync(cancellationToken: ct);
        var result = await channel.BasicGetAsync(queueName, autoAck: true, cancellationToken: ct);

        Assert.NotNull(result);
        var json = Encoding.UTF8.GetString(result.Body.ToArray());
        var receivedEvent = JsonSerializer.Deserialize<OrderCreatedEvent>(json);

        Assert.NotNull(receivedEvent);
        Assert.Equal(5001, receivedEvent.CodigoPedido);
        Assert.Equal(99, receivedEvent.CodigoCliente);
        Assert.Equal(250.00m, receivedEvent.Total);
    }
}
