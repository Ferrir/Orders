using System.Text.Json.Serialization;

namespace Orders.Application.Events;

public record OrderItem(
    [property: JsonPropertyName("produto")] string Produto,
    [property: JsonPropertyName("quantidade")] int Quantidade,
    [property: JsonPropertyName("preco")] decimal Preco);

public record OrderCreatedEvent(
    [property: JsonPropertyName("codigoPedido")] long CodigoPedido,
    [property: JsonPropertyName("codigoCliente")] long CodigoCliente,
    [property: JsonPropertyName("itens")] List<OrderItem> Itens,
    [property: JsonPropertyName("total")] decimal Total,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt);
