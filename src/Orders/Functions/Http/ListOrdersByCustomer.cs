using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Orders.Application.Interfaces;
using Orders.Application.Queries;

namespace Orders.Functions.Http;

public class ListOrdersByCustomer(IMediator mediator)
{
    [Function(nameof(ListOrdersByCustomer))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "customers/{customerId}/orders")] HttpRequest req,
        long customerId,
        CancellationToken ct)
    {
        int page = 0;
        int pageSize = 10;

        if (req.Query.TryGetValue("page", out var pageStr) && !int.TryParse(pageStr, out page))
            throw new ArgumentException("O parâmetro 'page' deve ser um número inteiro.");

        if (req.Query.TryGetValue("pageSize", out var sizeStr) && !int.TryParse(sizeStr, out pageSize))
            throw new ArgumentException("O parâmetro 'pageSize' deve estar entre 1 e 100.");

        var query = new GetOrdersByCustomerQuery(customerId, page, pageSize);
        var result = await mediator.SendAsync(query, ct);

        return new OkObjectResult(result);
    }
}
