using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Orders.Infrastructure.Entities;

public class OrderEntity
{
    [BsonId]
    public long OrderId { get; set; }

    [BsonElement("customerId")]
    public long CustomerId { get; set; }

    [BsonElement("total")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Total { get; set; }

    [BsonElement("items")]
    public List<OrderItem> Items { get; set; } = [];
}