using Orders.Application.DTOs;
using Orders.Application.Interfaces;

namespace Orders.Application.Queries;

public record GetOrdersByCustomerQuery(
    long CustomerId,
    int Page = 0,
    int PageSize = 10) : IRequest<ApiResponse<OrderResponse>>;

public class GetOrdersByCustomerQueryHandler(IOrderRepository repository)
    : IRequestHandler<GetOrdersByCustomerQuery, ApiResponse<OrderResponse>>
{
    public async Task<ApiResponse<OrderResponse>> HandleAsync(
        GetOrdersByCustomerQuery request,
        CancellationToken ct = default)
    {
        if (request.CustomerId <= 0)
            throw new ArgumentException("O customerId deve ser maior que zero.");

        if (request.Page < 0)
            throw new ArgumentException("O parâmetro page deve ser maior ou igual a zero.");

        if (request.PageSize is <= 0 or > 100)
            throw new ArgumentException("O parâmetro pageSize deve estar entre 1 e 100.");

        var (items, totalElements, totalOnOrders) = await repository.GetPagedByCustomerAsync(
            request.CustomerId,
            request.Page,
            request.PageSize,
            ct);

        var totalPages = (int)Math.Ceiling(totalElements / (double)request.PageSize);

        return new ApiResponse<OrderResponse>(
            Summary: new Dictionary<string, object> { ["totalOnOrders"] = totalOnOrders },
            Data: items,
            Pagination: new PaginationResponse(request.Page, request.PageSize, totalElements, totalPages));
    }
}
