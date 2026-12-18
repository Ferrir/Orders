namespace Orders.Application.Events;

public record OrderItemEvent(
    string Produto,
    int Quantidade,
    decimal Preco
);
