namespace WarehouseNav.Application.Common.Exceptions;

public sealed class RouteNotFoundException(string message) : Exception(message);

public sealed class ConcurrencyConflictException(string message) : Exception(message);

public sealed class GraphValidationException(IReadOnlyList<string> errors)
    : Exception("Validasi konektivitas graph gagal.")
{
    public IReadOnlyList<string> Errors { get; } = errors;
}