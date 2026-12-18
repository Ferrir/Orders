using Microsoft.Extensions.DependencyInjection;
using Orders.Application.Interfaces;

namespace Orders.Application.Services;

public class Mediator(IServiceProvider serviceProvider) : IMediator
{
    public async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        var requestType = request.GetType();
        var handlerType = typeof(IRequestHandler<,>).MakeGenericType(requestType, typeof(TResponse));
        dynamic handler = serviceProvider.GetRequiredService(handlerType);

        var behaviorType = typeof(IPipelineBehavior<,>).MakeGenericType(requestType, typeof(TResponse));
        var behaviors = serviceProvider.GetServices(behaviorType).Cast<dynamic>().Reverse().ToList();

        RequestHandlerDelegate<TResponse> pipeline = () => handler.HandleAsync((dynamic)request, ct);

        foreach (var behavior in behaviors)
        {
            var next = pipeline;
            pipeline = () => behavior.HandleAsync((dynamic)request, next, ct);
        }

        return await pipeline();
    }
}
