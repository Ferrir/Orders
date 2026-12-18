# Orders Microservice — Processamento de Pedidos (.NET 11, Azure Functions, RabbitMQ e MongoDB)

Microsserviço orientado a eventos desenvolvido em **.NET 11** utilizando **Azure Functions (Isolated Worker)**, **RabbitMQ** e **MongoDB** para ingestão assíncrona de pedidos, cálculo de totais e consulta paginada por cliente.

---

## Arquitetura e Decisões Técnicas

A solução foi estruturada aplicando **Clean Architecture**, **SOLID** e **CQRS**, garantindo total isolamento entre as regras de negócio, a camada de infraestrutura e o host da aplicação:

```text
Orders/
├── src/
│   ├── Orders.Application/          # Camada de Aplicação (100% pura, zero dependências externas)
│   │   ├── Behaviors/               # Pipeline Behaviors do Mediator (OpenTelemetry Tracing)
│   │   ├── Commands/                # Comandos de escrita (PublishOrderCommand)
│   │   ├── DTOs/                    # Contratos de resposta paginada (ApiResponse, OrderResponse)
│   │   ├── Events/                  # Contratos de eventos de domínio/mensageria
│   │   ├── Interfaces/              # Abstrações (IMediator, IOrderPublisher, IOrderRepository)
│   │   ├── Options/                 # Modelos fortemente tipados de configuração (RabbitMqOptions)
│   │   ├── Queries/                 # Consultas de leitura (GetOrdersByCustomerQuery)
│   │   └── Services/                # Implementação nativa do Mediator e Decorator de Telemetria/Retry
│   │
│   ├── Orders.Infrastructure/       # Camada de Infraestrutura (Persistência e Mensageria)
│   │   ├── Entities/                # Entidades BSON do MongoDB (OrderEntity, OrderItem)
│   │   ├── Messaging/               # Publicador RabbitMQ (OrderPublisher) e Setup de Filas
│   │   └── Repositories/            # Repositório MongoDB com Agregação Nativa e Upsert Idempotente
│   │
│   └── Orders/                      # Camada de Host e Apresentação (Azure Functions Isolated Worker)
│       ├── Functions/
│       │   ├── Http/                # Triggers HTTP protegidos (PublishOrder, ListOrdersByCustomer)
│       │   └── Listeners/           # Consumer RabbitMQ (OrderCreatedListener)
│       ├── Middlewares/             # Tratamento global de exceções (ProblemDetails RFC 7807)
│       └── Program.cs               # Composição de DI, Validação Fail-Fast e OpenTelemetry
│
├── tests/
│   ├── Orders.UnitTests/            # Testes unitários (xUnit v3 + NSubstitute)
│   └── Orders.IntegrationTests/     # Testes de integração reais (xUnit v3 + Testcontainers)
│
├── .github/workflows/ci.yml         # Pipeline CI/CD (Build + Testes Unitários e de Integração)
├── Dockerfile                       # Build multi-stage otimizado para .NET 11 Isolated
├── docker-compose.yml               # Orquestração completa (RabbitMQ, MongoDB e API com Healthchecks)
└── .env.example                     # Modelo de variáveis de ambiente
```

### Destaques da Implementação

* **Arquitetura Limpa Real:** A camada `Orders.Application` não possui nenhuma dependência de banco de dados, broker de mensageria ou SDK web. Toda a comunicação ocorre via interfaces e `IOptions<T>`.
* **CQRS + Mediator Nativo:** Implementação própria e leve do padrão *Mediator* (`IMediator`, `IRequestHandler`, `IPipelineBehavior`), desacoplando os endpoints HTTP dos casos de uso.
* **Decorator Pattern & Resiliência:** O `OrderPublisher` é envolvido pelo `OrderPublisherTelemetryDecorator`, que aplica validação de contrato, rastreamento distribuído (*OpenTelemetry `ActivitySource`*) e política de retentativas (*retry* com *backoff*) antes de atingir o broker.
* **Escalabilidade e Idempotência no MongoDB:**
  * O consumidor (`OrderCreatedListener`) realiza *Upsert* (`ReplaceOneAsync` com `IsUpsert = true`), garantindo idempotência em cenários de reentrega de mensagens.
  * O cálculo do valor total acumulado por cliente (`summary.totalOnOrders`) é executado diretamente no servidor do banco via **Pipeline de Agregação Nativa (`$match` + `$group`)**, evitando carregamento desnecessário de documentos em memória.
* **Configuração Segura e Fail-Fast:** Todas as conexões (`RabbitMQConnection`, `MongoDbConnection`, `MongoDbDatabaseName` e `OrderCreatedQueue`) são validadas imediatamente na inicialização (`Program.cs`), sem *fallbacks* silenciosos e sem credenciais expostas no código-fonte.
* **Segurança de Borda:** Os endpoints HTTP utilizam `AuthorizationLevel.Function`, exigindo autenticação via chave de API (`x-functions-key`).

---

## Tecnologias Utilizadas

* **.NET 11 / C#** (Azure Functions Isolated Worker)
* **RabbitMQ** (`RabbitMQ.Client` & `Microsoft.Azure.Functions.Worker.Extensions.RabbitMQ`)
* **MongoDB** (`MongoDB.Driver` com Aggregation Framework)
* **OpenTelemetry** (Tracing distribuído e exportação Azure Monitor)
* **xUnit v3, NSubstitute & Testcontainers** (Testes unitários e de integração com contêineres reais)
* **Docker, Docker Compose & GitHub Actions**

---

## Como Executar o Projeto

### Pré-requisitos
* [Docker](https://www.docker.com/) e Docker Compose instalados.

### 1. Configurar Variáveis de Ambiente
Crie um arquivo `.env` na raiz do repositório a partir do modelo `.env.example`:

```bash
cp .env.example .env
```

Preencha as variáveis no `.env`:

```env
RABBITMQ_USER=guest
RABBITMQ_PASS=guest
RABBITMQ_ORDER_CREATED_QUEUE=order-created
MONGO_USER=admin
MONGO_PASS=SuaSenhaForte
MONGO_PASS_ENCODED=SuaSenhaForte
MONGO_DB_NAME=orders
FUNCTIONS_API_KEY=sua-chave-de-api-local
```
*(Nota: Caso `MONGO_PASS` contenha caracteres especiais como `@`, informe a versão URL-encoded em `MONGO_PASS_ENCODED`, por exemplo `%40`).*

### 2. Subir Toda a Solução com um Único Comando
Na raiz do repositório, execute:

```bash
docker-compose up --build -d
```

O Compose aguardará os *healthchecks* do **RabbitMQ** e do **MongoDB** ficarem saudáveis antes de iniciar a **Orders API**:
* **Orders API:** `http://localhost:7071`
* **RabbitMQ Management:** `http://localhost:15672`
* **MongoDB:** `localhost:27017`

---

## Endpoints da API

Todos os endpoints HTTP exigem o cabeçalho de autenticação **`x-functions-key`** configurado em `FUNCTIONS_API_KEY`.

### 1. Publicar Pedido (Assíncrono via RabbitMQ)
Valida o payload, calcula o valor total do pedido e publica o evento na fila configurada em `OrderCreatedQueue`.

* **Rota:** `POST /api/orders`
* **Exemplo de requisição (`curl`):**

```bash
curl -X POST "http://localhost:7071/api/orders"   -H "Content-Type: application/json"   -H "x-functions-key: sua-chave-de-api-local"   -d '{
    "codigoPedido": 1001,
    "codigoCliente": 1,
    "itens": [
      {
        "produto": "lápis",
        "quantidade": 100,
        "preco": 1.10
      },
      {
        "produto": "caderno",
        "quantidade": 10,
        "preco": 1.00
      }
    ]
  }'
```

* **Resposta (`200 OK`):**
```json
{
  "codigoPedido": 1001,
  "codigoCliente": 1,
  "total": 120.00,
  "status": "Publicado no RabbitMQ"
}
```

*(Nota: Também está disponível a rota `POST /api/orders/decorator` para demonstrar o fluxo direto via Decorator Pattern).*

---

### 2. Consultar Pedidos Paginados por Cliente
Retorna o somatório total de todos os pedidos do cliente (`summary.totalOnOrders`) calculado via agregação no MongoDB e a lista paginada de pedidos.

* **Rota:** `GET /api/customers/{customerId}/orders?page=0&pageSize=10`
* **Exemplo de requisição (`curl`):**

```bash
curl -X GET "http://localhost:7071/api/customers/1/orders?page=0&pageSize=10"   -H "Accept: application/json"   -H "x-functions-key: sua-chave-de-api-local"
```

* **Resposta (`200 OK`):**
```json
{
  "summary": {
    "totalOnOrders": 120.00
  },
  "data": [
    {
      "orderId": 1001,
      "customerId": 1,
      "total": 120.00
    }
  ],
  "pagination": {
    "page": 0,
    "pageSize": 10,
    "totalElements": 1,
    "totalPages": 1
  }
}
```

---

## Executando os Testes

A solução conta com testes unitários (`Orders.UnitTests`) e testes de integração reais com contêineres descartáveis do MongoDB e RabbitMQ (`Orders.IntegrationTests` via **Testcontainers**):

```bash
dotnet test --configuration Release
```
*(Nota para Windows + .NET 11: Caso utilize Docker Desktop no Windows para os testes de integração, ative a opção "Expose daemon on tcp://localhost:2375 without TLS" nas configurações do Docker Desktop e defina a variável de ambiente `DOCKER_HOST=tcp://localhost:2375` na sua máquina).*
