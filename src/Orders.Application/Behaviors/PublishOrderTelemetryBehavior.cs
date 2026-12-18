using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Orders.Application.Commands;
using Orders.Application.Interfaces;

namespace Orders.Application.Behaviors;

public class PublishOrderTelemetryBehavior(
    ILogger<PublishOrderTelemetryBehavior> logger) : IPipelineBehavior<PublishOrderCommand, bool>
{
    private static readonly ActivitySource Telemetry = new("Orders.Mediator.V2");

    public async Task<bool> HandleAsync(
        PublishOrderCommand request,
        RequestHandlerDelegate<bool> next,
        CancellationToken ct = default)
    {
        using var activity = Telemetry.StartActivity("Mediator.PublishOrderV2");
        activity?.SetTag("order.codigo_pedido", request.OrderEvent.CodigoPedido);

        logger.LogInformation("[Mediator Pipeline] Interceptando comando do pedido {CodigoPedido}.", request.OrderEvent.CodigoPedido);
        var result = await next();
        logger.LogInformation("[Mediator Pipeline] Pedido {CodigoPedido} finalizado com sucesso.", request.OrderEvent.CodigoPedido);

        return result;
    }
}
