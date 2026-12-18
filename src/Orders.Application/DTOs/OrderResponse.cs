namespace Orders.Application.DTOs;

public record OrderResponse(
    long OrderId,
    long CustomerId,
    decimal Total);

public record PaginationResponse(
    int Page,
    int PageSize,
    long TotalElements,
    int TotalPages);

public record ApiResponse<T>(
    Dictionary<string, object> Summary,
    List<T> Data,
    PaginationResponse Pagination);
