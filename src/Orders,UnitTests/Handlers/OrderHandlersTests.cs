using NSubstitute;
using Orders.Application.Commands;
using Orders.Application.DTOs;
using Orders.Application.Events;
using Orders.Application.Interfaces;
using Orders.Application.Queries;
using Xunit;

namespace Orders.UnitTests.Handlers;

public class OrderHandlersTests
{
    [Fact]
    public async Task PublishOrderCommandHandler_DeveChamarPublisherERetornarTrue()
    {
        // Arrange
        var publisher = Substitute.For<IOrderPublisher>();
        var handler = new PublishOrderCommandHandler(publisher);
        var orderEvent = new OrderCreatedEvent(
            1001, 1, [new OrderItem("Caderno", 2, 15.00m)], 30.00m, DateTimeOffset.UtcNow);

        var command = new PublishOrderCommand(orderEvent);

        // Act
        var result = await handler.HandleAsync(command, CancellationToken.None);

        // Assert
        Assert.True(result);
        await publisher.Received(1).PublishOrderAsync(orderEvent, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOrdersByCustomerQueryHandler_QuandoParametrosValidos_DeveRetornarPaginacaoESummaryCorretos()
    {
        // Arrange
        var repository = Substitute.For<IOrderRepository>();
        var handler = new GetOrdersByCustomerQueryHandler(repository);

        var orders = new List<OrderResponse>
        {
            new(1002, 1, 200.00m),
            new(1001, 1, 120.00m)
        };

        repository.GetPagedByCustomerAsync(1, 0, 2, Arg.Any<CancellationToken>())
            .Returns((orders, 5L, 650.00m));

        var query = new GetOrdersByCustomerQuery(CustomerId: 1, Page: 0, PageSize: 2);

        // Act
        var response = await handler.HandleAsync(query, CancellationToken.None);

        // Assert
        Assert.Equal(650.00m, response.Summary["totalOnOrders"]);
        Assert.Equal(2, response.Data.Count);
        Assert.Equal(0, response.Pagination.Page);
        Assert.Equal(2, response.Pagination.PageSize);
        Assert.Equal(5, response.Pagination.TotalElements);
        Assert.Equal(3, response.Pagination.TotalPages); // Ceiling(5 / 2.0) = 3
    }

    [Theory]
    [InlineData(0, 0, 10)]    // customerId inválido
    [InlineData(-1, 0, 10)]   // customerId negativo
    [InlineData(1, -1, 10)]   // page negativo
    [InlineData(1, 0, 0)]     // pageSize zero
    [InlineData(1, 0, 101)]   // pageSize acima do limite
    public async Task GetOrdersByCustomerQueryHandler_QuandoParametrosInvalidos_DeveLancarArgumentException(
        long customerId, int page, int pageSize)
    {
        // Arrange
        var repository = Substitute.For<IOrderRepository>();
        var handler = new GetOrdersByCustomerQueryHandler(repository);
        var query = new GetOrdersByCustomerQuery(customerId, page, pageSize);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.HandleAsync(query, CancellationToken.None));

        await repository.DidNotReceiveWithAnyArgs().GetPagedByCustomerAsync(default, default, default);
    }
}
