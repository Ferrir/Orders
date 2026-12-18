using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Orders.Application.Events;
using Orders.Application.Interfaces;
using Orders.Application.Services;
using Xunit;

namespace Orders.UnitTests.Services;

public class OrderPublisherTelemetryDecoratorTests
{
    private readonly IOrderPublisher _innerPublisher = Substitute.For<IOrderPublisher>();

    private OrderPublisherTelemetryDecorator CreateSut() =>
        new(_innerPublisher, NullLogger<OrderPublisherTelemetryDecorator>.Instance);

    private static OrderCreatedEvent CreateValidEvent(decimal total = 120.00m) =>
        new(
            CodigoPedido: 1001,
            CodigoCliente: 1,
            Itens: [new OrderItem("Lápis", 100, 1.10m), new OrderItem("Caderno", 10, 1.00m)],
            Total: total,
            CreatedAt: DateTimeOffset.UtcNow);

    [Fact]
    public async Task PublishOrderAsync_QuandoPedidoValido_DevePublicarUmaVez()
    {
        var sut = CreateSut();
        var orderEvent = CreateValidEvent();

        await sut.PublishOrderAsync(orderEvent, TestContext.Current.CancellationToken);

        await _innerPublisher.Received(1).PublishOrderAsync(orderEvent, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public async Task PublishOrderAsync_QuandoTotalInvalido_DeveLancarArgumentExceptionENaoChamarBroker(decimal totalInvalido)
    {
        var sut = CreateSut();
        var orderEvent = CreateValidEvent(totalInvalido);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            sut.PublishOrderAsync(orderEvent, TestContext.Current.CancellationToken));

        await _innerPublisher.DidNotReceive().PublishOrderAsync(Arg.Any<OrderCreatedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublishOrderAsync_QuandoItensVazios_DeveLancarArgumentException()
    {
        var sut = CreateSut();
        var orderEvent = new OrderCreatedEvent(1001, 1, [], 100m, DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            sut.PublishOrderAsync(orderEvent, TestContext.Current.CancellationToken));

        await _innerPublisher.DidNotReceive().PublishOrderAsync(Arg.Any<OrderCreatedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublishOrderAsync_QuandoFalhaTransitoriaNasDuasPrimeirasTentativas_DeveRetentarEConcluirNaTerceira()
    {
        var sut = CreateSut();
        var orderEvent = CreateValidEvent();
        var callCount = 0;

        _innerPublisher
            .PublishOrderAsync(orderEvent, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount < 3)
                    throw new InvalidOperationException("Falha momentânea no RabbitMQ");
                return Task.CompletedTask;
            });

        await sut.PublishOrderAsync(orderEvent, TestContext.Current.CancellationToken);

        await _innerPublisher.Received(3).PublishOrderAsync(orderEvent, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublishOrderAsync_QuandoFalhaEmTodasAsTentativas_DeveRepassarExcecaoAposTresTentativas()
    {
        var sut = CreateSut();
        var orderEvent = CreateValidEvent();

        _innerPublisher
            .PublishOrderAsync(orderEvent, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new InvalidOperationException("Broker indisponível")));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.PublishOrderAsync(orderEvent, TestContext.Current.CancellationToken));

        await _innerPublisher.Received(3).PublishOrderAsync(orderEvent, Arg.Any<CancellationToken>());
    }
}
