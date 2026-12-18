using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;

namespace Orders.Middlewares;

public class GlobalExceptionMiddleware(ILogger<GlobalExceptionMiddleware> logger) : IFunctionsWorkerMiddleware
{
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            // Desembrulha exceções internas (comuns quando usamos dynamic no Mediator)
            var rootException = ex is AggregateException agg ? agg.InnerException ?? ex : ex;

            logger.LogError(rootException, "Erro capturado pelo Middleware Global na Function {FunctionName}.",
                context.FunctionDefinition.Name);

            var httpContext = context.GetHttpContext();
            if (httpContext is null)
                throw; // Se for RabbitMQTrigger (sem HTTP), repassa o erro para o broker gerenciar retry/DLQ

            await HandleHttpExceptionAsync(httpContext, rootException);
        }
    }

    private static async Task HandleHttpExceptionAsync(HttpContext httpContext, Exception exception)
    {
        var (statusCode, title, detail) = exception switch
        {
            JsonException => (
                StatusCodes.Status400BadRequest,
                "JSON inválido",
                "O corpo da requisição está vazio ou contém sintaxe JSON inválida."),

            ArgumentException or InvalidOperationException => (
                StatusCodes.Status400BadRequest,
                "Requisição inválida",
                exception.Message),

            KeyNotFoundException => (
                StatusCodes.Status404NotFound,
                "Recurso não encontrado",
                exception.Message),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Erro interno no servidor",
                "Ocorreu uma falha inesperada ao processar sua solicitação.")
        };

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        await httpContext.Response.WriteAsync(JsonSerializer.Serialize(problemDetails));
    }
}
