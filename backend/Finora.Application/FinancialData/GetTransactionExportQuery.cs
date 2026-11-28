using Finora.Domain.Transactions;
using MediatR;

namespace Finora.Application.FinancialData;

// A exportação compartilha os seis filtros, mas carrega paginação somente para recusá-la explicitamente.
public sealed record GetTransactionExportQuery(
    Guid UserId,
    string? CardId = null,
    string? CategoryId = null,
    string? Situation = null,
    string? From = null,
    string? ToExclusive = null,
    string? Search = null,
    bool HasPage = false,
    bool HasPageSize = false) : IRequest<GetTransactionExportQueryResult>
{
    // A paginação não faz parte da seleção exportável e nunca é incorporada aos filtros validados.
    public TransactionQueryFilterInput FilterInput => new(
        UserId, CardId, CategoryId, Situation, From, ToExclusive, Search);
}

// A consulta validada é sem paginação e somente recebe a conexão própria após resolver a sessão.
public sealed record ValidatedTransactionExportQuery(
    Guid UserId,
    Guid ConnectionId,
    Guid? CardId,
    Guid? CategoryId,
    TransactionSituation? Situation,
    DateOnly? From,
    DateOnly? ToExclusive,
    string? Search);

// O handler preserva a matriz HTTP existente: entrada inválida, ausência/inacessibilidade e ambiguidade são distintas.
public sealed record GetTransactionExportQueryResult(
    TransactionsQueryStatus Status,
    ValidatedTransactionExportQuery? Query = null,
    IAsyncEnumerable<TransactionExportMovement>? Movements = null);

// Valida filtros e autorização antes de liberar uma seleção sem página para o leitor de exportação.
public sealed class GetTransactionExportQueryHandler(
    ICurrentSyncConnectionReader connectionReader,
    ITransactionCardOwnershipReader cardOwnershipReader,
    ITransactionExportReader exportReader)
    : IRequestHandler<GetTransactionExportQuery, GetTransactionExportQueryResult>
{
    public async Task<GetTransactionExportQueryResult> Handle(
        GetTransactionExportQuery request,
        CancellationToken cancellationToken)
    {
        // Qualquer presença de page/pageSize é inválida; exportar não pode ignorar parâmetros que truncariam a seleção.
        if (request.HasPage
            || request.HasPageSize
            || !TransactionQueryFilterValidator.TryValidate(request.FilterInput, out var filters)
            || filters is null)
        {
            return new GetTransactionExportQueryResult(TransactionsQueryStatus.InvalidRequest);
        }

        // A conexão única e a posse do cartão são resolvidas antes que critérios cheguem à leitura persistida.
        var access = await TransactionQueryAccessResolver.ResolveAsync(
            filters,
            connectionReader,
            cardOwnershipReader,
            cancellationToken);
        if (access.Status != TransactionsQueryStatus.Ready || access.ConnectionId is not Guid connectionId)
        {
            return new GetTransactionExportQueryResult(access.Status);
        }

        // Categoria alheia permanece apenas um filtro opaco; o predicado de persistência fará a seleção vazia.
        var validatedQuery = new ValidatedTransactionExportQuery(
            filters.UserId,
            connectionId,
            filters.CardId,
            filters.CategoryId,
            filters.Situation,
            filters.From,
            filters.ToExclusive,
            filters.Search);
        // A enumeração é aberta pelo consumidor depois da validação e preserva o cancelamento da requisição original.
        var movements = exportReader.ReadAsync(validatedQuery, cancellationToken);
        return new GetTransactionExportQueryResult(TransactionsQueryStatus.Ready, validatedQuery, movements);
    }
}
