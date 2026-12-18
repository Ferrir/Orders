using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using OpenTelemetry;
using Orders.Application.Behaviors;
using Orders.Application.Commands;
using Orders.Application.DTOs;
using Orders.Application.Interfaces;
using Orders.Application.Options;
using Orders.Application.Queries;
using Orders.Application.Services;
using Orders.Infrastructure.Messaging;
using Orders.Infrastructure.Repositories;
using Orders.Middlewares;
using RabbitMQ.Client;
using System.Text.Json;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

// Registra o tratamento global de exceções para todos os endpoints HTTP
builder.UseMiddleware<GlobalExceptionMiddleware>();

// --- Validação Fail-Fast das configurações obrigatórias ---
var rabbitConnection = Environment.GetEnvironmentVariable("RabbitMQConnection");
if (string.IsNullOrWhiteSpace(rabbitConnection))
    throw new InvalidOperationException("A variável de ambiente 'RabbitMQConnection' é obrigatória e não foi configurada.");

var mongoConnection = Environment.GetEnvironmentVariable("MongoDbConnection");
if (string.IsNullOrWhiteSpace(mongoConnection))
    throw new InvalidOperationException("A variável de ambiente 'MongoDbConnection' é obrigatória e não foi configurada.");

var mongoDatabaseName = Environment.GetEnvironmentVariable("MongoDbDatabaseName");
if (string.IsNullOrWhiteSpace(mongoDatabaseName))
    throw new InvalidOperationException("A variável de ambiente 'MongoDbDatabaseName' é obrigatória e não foi configurada.");

builder.Services.AddOptions<RabbitMqOptions>()
    .Configure<IConfiguration>((options, config) =>
    {
        options.OrderCreatedQueue = config["OrderCreatedQueue"] ?? string.Empty;
    })
    .Validate(o => !string.IsNullOrWhiteSpace(o.OrderCreatedQueue),
        "A variável de ambiente 'OrderCreatedQueue' é obrigatória e não foi configurada.")
    .ValidateOnStart();


// --- 0. Conexão Singleton com o RabbitMQ ---
builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory { Uri = new Uri(rabbitConnection) };
    return factory.CreateConnectionAsync().GetAwaiter().GetResult();
});

// --- 1. Registro Sem Mediator (Decorator) ---
builder.Services.AddScoped<OrderPublisher>();
builder.Services.AddScoped<IOrderPublisher>(sp =>
    new OrderPublisherTelemetryDecorator(
        sp.GetRequiredService<OrderPublisher>(),
        sp.GetRequiredService<ILogger<OrderPublisherTelemetryDecorator>>()));

// --- 2. Registro Com Mediator (Commands, Queries e Pipeline Behaviors) ---
builder.Services.AddScoped<IMediator, Mediator>();
builder.Services.AddScoped<IRequestHandler<PublishOrderCommand, bool>, PublishOrderCommandHandler>();
builder.Services.AddScoped<IPipelineBehavior<PublishOrderCommand, bool>, PublishOrderTelemetryBehavior>();
builder.Services.AddScoped<IRequestHandler<GetOrdersByCustomerQuery, ApiResponse<OrderResponse>>, GetOrdersByCustomerQueryHandler>();

// --- 3. Configuração do MongoDB e Repositório Único ---
builder.Services.AddSingleton<IMongoClient>(new MongoClient(mongoConnection));
builder.Services.AddScoped<IMongoDatabase>(sp =>
    sp.GetRequiredService<IMongoClient>().GetDatabase(mongoDatabaseName));
builder.Services.AddScoped<IOrderRepository, MongoOrderRepository>();

// --- 4. Setup automático da fila no RabbitMQ ---
builder.Services.AddHostedService<RabbitMqSetupService>();

if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING")))
{
    builder.Services.AddOpenTelemetry()
        .WithTracing(t => t.AddSource("Orders.Publisher", "Orders.Mediator"))
        .UseFunctionsWorkerDefaults()
        .UseAzureMonitorExporter();
}

builder.Services.Configure<JsonSerializerOptions>(options =>
{
    options.PropertyNameCaseInsensitive = true;
});

builder.Build().Run();
