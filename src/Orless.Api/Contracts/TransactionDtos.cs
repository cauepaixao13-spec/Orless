using Orless.Api.Importing;

namespace Orless.Api.Contracts;

public record TransactionResponse(Guid Id, DateTime OccurredAt, string Description, decimal Amount);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public record ImportResult(int Imported, int Duplicates, int Rejected, IReadOnlyList<ParseError> Errors);
