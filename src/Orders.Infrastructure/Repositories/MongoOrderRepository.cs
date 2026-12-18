// No MongoOrderRepository.cs (Orders.Infrastructure/Repositories/MongoOrderRepository.cs)
using MongoDB.Bson;
using MongoDB.Driver;
using Orders.Application.DTOs;
using Orders.Application.Events;
using Orders.Application.Interfaces;
using Orders.Infrastructure.Entities;

namespace Orders.Infrastructure.Repositories;

public class MongoOrderRepository(IMongoDatabase database) : IOrderRepository
{
    private readonly IMongoCollection<OrderEntity> _collection =
        database.GetCollection<OrderEntity>("tb_orders");

    public async Task SaveAsync(OrderCreatedEvent orderEvent, CancellationToken ct = default)
    {
        var items = orderEvent.Itens
            .Select(i => new Entities.OrderItem
            {
                Product = i.Produto,
                Quantity = i.Quantidade,
                Price = i.Preco
            })
            .ToList();

        var total = orderEvent.Total > 0
            ? orderEvent.Total
            : items.Sum(i => i.Quantity * i.Price);

        var entity = new OrderEntity
        {
            OrderId = orderEvent.CodigoPedido,
            CustomerId = orderEvent.CodigoCliente,
            Total = total,
            Items = items
        };

        var filter = Builders<OrderEntity>.Filter.Eq(x => x.OrderId, entity.OrderId);
        await _collection.ReplaceOneAsync(filter, entity, new ReplaceOptions { IsUpsert = true }, ct);
    }

    public async Task<(List<OrderResponse> Items, long TotalElements, decimal TotalOnOrders)> GetPagedByCustomerAsync(
        long customerId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var filter = Builders<OrderEntity>.Filter.Eq(x => x.CustomerId, customerId);

        var totalElements = await _collection.CountDocumentsAsync(filter, cancellationToken: ct);

        // Agregação nativa no MongoDB (evita trazer todos os documentos para a memória)
        var aggregationResult = await _collection.Aggregate()
            .Match(filter)
            .Group(new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "totalSum", new BsonDocument("$sum", "$total") }
            })
            .FirstOrDefaultAsync(ct);

        var totalOnOrders = aggregationResult != null && aggregationResult.Contains("totalSum")
            ? aggregationResult["totalSum"].ToDecimal()
            : 0m;

        var entities = await _collection.Find(filter)
            .SortByDescending(x => x.OrderId)
            .Skip(page * pageSize)
            .Limit(pageSize)
            .ToListAsync(ct);

        var responses = entities
            .Select(e => new OrderResponse(e.OrderId, e.CustomerId, e.Total))
            .ToList();

        return (responses, totalElements, totalOnOrders);
    }
}
