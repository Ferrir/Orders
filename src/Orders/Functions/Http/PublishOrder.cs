using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Orders.Application.Commands;
using Orders.Application.Events;
using Orders.Application.Interfaces;

namespace Orders.Functions.Http;

public class PublishOrder(
    IMediator mediator,
    IOrderPublisher publisherDecorator)
{
    public record OrderItemRequest(string Produto, int Quantidade, decimal Preco);
    public record CreateOrderRequest(long CodigoPedido, long CodigoCliente, List<OrderItemRequest> Itens);

    // Rota oficial do desafio: POST /api/orders (usa Mediator -> Pipeline -> Decorator -> RabbitMQ)
    [Function(nameof(PublishOrder))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "orders")] HttpRequest req,
        CancellationToken ct)
    {
        var orderEvent = await ParseAndMapAsync(req, ct);
        await mediator.SendAsync(new PublishOrderCommand(orderEvent), ct);

        return new OkObjectResult(new
        {
            orderEvent.CodigoPedido,
            orderEvent.CodigoCliente,
            orderEvent.Total,
            Status = "Publicado no RabbitMQ"
        });
    }

    // Rota alternativa direta via Decorator (caso queira demonstrar a comparação)
    [Function("PublishOrderDecorator")]
    public async Task<IActionResult> RunDecorator(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "orders/decorator")] HttpRequest req,
        CancellationToken ct)
    {
        var orderEvent = await ParseAndMapAsync(req, ct);
        await publisherDecorator.PublishOrderAsync(orderEvent, ct);

        return new OkObjectResult(new
        {
            Fluxo = "Decorator",
            orderEvent.CodigoPedido,
            orderEvent.CodigoCliente,
            orderEvent.Total,
            Status = "Publicado no RabbitMQ"
        });
    }

    private static async Task<OrderCreatedEvent> ParseAndMapAsync(HttpRequest req, CancellationToken ct)
    {
        if (req.ContentLength is null or 0)
            throw new ArgumentException("O corpo (body) da requisição é obrigatório.");

        var payload = await req.ReadFromJsonAsync<CreateOrderRequest>(ct)
            ?? throw new ArgumentException("Payload inválido.");

        if (payload.CodigoPedido <= 0 || payload.CodigoCliente <= 0)
            throw new ArgumentException("codigoPedido e codigoCliente devem ser maiores que zero.");

        if (payload.Itens is null || payload.Itens.Count == 0)
            throw new ArgumentException("O pedido deve conter pelo menos um item.");

        if (payload.Itens.Any(i => string.IsNullOrWhiteSpace(i.Produto) || i.Quantidade <= 0 || i.Preco <= 0))
            throw new ArgumentException("Todos os itens devem ter produto, quantidade > 0 e preco > 0.");

        var itens = payload.Itens.Select(i => new OrderItem(i.Produto, i.Quantidade, i.Preco)).ToList();
        return new OrderCreatedEvent(
            payload.CodigoPedido,
            payload.CodigoCliente,
            itens,
            itens.Sum(i => i.Quantidade * i.Preco),
            DateTimeOffset.UtcNow);
    }
}
