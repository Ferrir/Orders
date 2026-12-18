using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Orders.Application.Events;
using Orders.Application.Interfaces;

namespace Orders.Application.Services;

public class OrderPublisherTelemetryDecorator(
    IOrderPublisher inner,
    ILogger<OrderPublisherTelemetryDecorator> logger) : IOrderPublisher
{
    private static readonly ActivitySource Telemetry = new("Orders.Publisher.V2");

    public async Task PublishOrderAsync(OrderCreatedEvent orderEvent, CancellationToken ct = default)
    {
        using var activity = Telemetry.StartActivity("PublishOrderV2", ActivityKind.Producer);
        activity?.SetTag("order.codigo_pedido", orderEvent.CodigoPedido);
        activity?.SetTag("order.codigo_cliente", orderEvent.CodigoCliente);

        if (orderEvent.Itens is null || orderEvent.Itens.Count == 0 || orderEvent.Total <= 0)
        {
            logger.LogWarning("[Decorator V2] Pedido {CodigoPedido} bloqueado: itens vazios ou valor inválido ({Total}).",
                orderEvent.CodigoPedido, orderEvent.Total);
            throw new ArgumentException("O pedido deve conter itens e valor total maior que zero.");
        }

        const int maxRetries = 3;
        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                await inner.PublishOrderAsync(orderEvent, ct);
                activity?.SetStatus(ActivityStatusCode.Ok);
                return;
            }
            catch (Exception ex) when (attempt < maxRetries && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "[Decorator V2] Falha na tentativa {Attempt}/{Max} para o pedido {CodigoPedido}.",
                    attempt, maxRetries, orderEvent.CodigoPedido);
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), ct);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                logger.LogError(ex, "[Decorator V2] Falha definitiva ao publicar pedido {CodigoPedido}.", orderEvent.CodigoPedido);
                throw;
            }
        }
    }
}
