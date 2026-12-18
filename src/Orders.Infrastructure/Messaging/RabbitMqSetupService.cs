using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orders.Application.Options;
using RabbitMQ.Client;

namespace Orders.Infrastructure.Messaging;

public class RabbitMqSetupService(
    IConnection connection,
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqSetupService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var queueName = options.Value.OrderCreatedQueue;
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        logger.LogInformation("Fila 'order-created' verificada/criada com sucesso no RabbitMQ.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
