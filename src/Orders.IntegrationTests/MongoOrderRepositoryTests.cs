using MongoDB.Driver;
using Testcontainers.MongoDb;
using Orders.Application.Events;
using Orders.Infrastructure.Repositories;
using Xunit;

namespace Orders.IntegrationTests;

public class MongoOrderRepositoryTests : IAsyncLifetime
{
    private readonly MongoDbContainer _mongoContainer = new MongoDbBuilder()
    .WithImage("mongo:7.0")
    .Build();


    private IMongoDatabase _database = null!;
    private MongoOrderRepository _repository = null!;

    public async ValueTask InitializeAsync()
    {
        await _mongoContainer.StartAsync();
        var client = new MongoClient(_mongoContainer.GetConnectionString());
        _database = client.GetDatabase("orders_test");
        _repository = new MongoOrderRepository(_database);
    }

    public async ValueTask DisposeAsync()
    {
        await _mongoContainer.DisposeAsync();
    }

    [Fact]
    public async Task SaveAsync_E_GetPagedByCustomerAsync_DevePersistirEConsultarPedidosReaisNoMongoDB()
    {
        var ct = TestContext.Current.CancellationToken;

        // Arrange: cria 2 pedidos para o cliente 10 e 1 pedido para o cliente 20
        var pedido1 = new OrderCreatedEvent(1001, 10, [new OrderItem("Lápis", 10, 1.50m)], 15.00m, DateTimeOffset.UtcNow);
        var pedido2 = new OrderCreatedEvent(1002, 10, [new OrderItem("Caderno", 2, 25.00m)], 50.00m, DateTimeOffset.UtcNow);
        var pedidoOutroCliente = new OrderCreatedEvent(1003, 20, [new OrderItem("Mochila", 1, 120.00m)], 120.00m, DateTimeOffset.UtcNow);

        // Act: salva no contêiner real do MongoDB
        await _repository.SaveAsync(pedido1, ct);
        await _repository.SaveAsync(pedido2, ct);
        await _repository.SaveAsync(pedidoOutroCliente, ct);

        // Simula reentrega da mesma mensagem (testa idempotência do Upsert)
        await _repository.SaveAsync(pedido1, ct);

        // Assert: consulta paginada para o cliente 10
        var (items, totalElements, totalOnOrders) = await _repository.GetPagedByCustomerAsync(10, page: 0, pageSize: 10, ct);

        Assert.Equal(2, totalElements); // Não duplicou o pedido 1001!
        Assert.Equal(65.00m, totalOnOrders); // 15.00 + 50.00
        Assert.Equal(2, items.Count);
        Assert.Equal(1002, items[0].OrderId); // Ordenado decrescente pelo OrderId
        Assert.Equal(1001, items[1].OrderId);
    }
}
