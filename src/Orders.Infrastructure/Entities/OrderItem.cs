using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Orders.Infrastructure.Entities;

public class OrderItem
{
    [BsonElement("product")]
    public string Product { get; set; } = string.Empty;

    [BsonElement("quantity")]
    public int Quantity { get; set; }

    [BsonElement("price")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Price { get; set; }
}