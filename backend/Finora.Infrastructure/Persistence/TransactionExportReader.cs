using System.Data;
using System.Runtime.CompilerServices;
using Finora.Application.FinancialData;
using Finora.Domain.FinancialData;
using Microsoft.EntityFrameworkCore;

namespace Finora.Infrastructure.Persistence;

// Lê o conjunto exportável inteiro em um snapshot PostgreSQL, sem materializar páginas ou carregar IDs na projeção.
public sealed class TransactionExportReader(FinoraDbContext dbContext) : ITransactionExportReader
{
    public async IAsyncEnumerable<TransactionExportMovement> ReadAsync(
        ValidatedTransactionExportQuery criteria,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Critérios sem identidade autorizável falham fechados sem abrir transação ou consultar movimentos.
        if (criteria.UserId == Guid.Empty || criteria.ConnectionId == Guid.Empty)
        {
            yield break;
        }

        // O predicado comum mantém filtros literais e os limites de titular, conexão, cartão e categoria.
        var matchingTransactions = TransactionMovementFilter.Build(
            dbContext,
            criteria.UserId,
            criteria.ConnectionId,
            criteria.CardId,
            criteria.CategoryId,
            criteria.Situation,
            criteria.From,
            criteria.ToExclusive,
            criteria.Search);
        var rows =
            from transaction in matchingTransactions
            join annotation in dbContext.Set<TransactionAnnotation>()
                    .AsNoTracking()
                    .Where(value => value.UserId == criteria.UserId)
                on new { TransactionId = transaction.Id, transaction.UserId }
                equals new { annotation.TransactionId, annotation.UserId }
                into annotations
            from annotation in annotations.DefaultIfEmpty()
            join category in dbContext.Set<Category>()
                    .AsNoTracking()
                    .Where(value => (value.IsSystem
                            && value.UserId == null
                            && value.ScopeId == Guid.Empty)
                        || (!value.IsSystem
                            && value.UserId == criteria.UserId
                            && value.ScopeId == criteria.UserId))
                on new
                {
                    CategoryId = annotation == null ? (Guid?)null : annotation.CategoryId,
                    CategoryScopeId = annotation == null ? (Guid?)null : annotation.CategoryScopeId
                }
                equals new
                {
                    CategoryId = (Guid?)category.Id,
                    CategoryScopeId = (Guid?)category.ScopeId
                }
                into categories
            from category in categories.DefaultIfEmpty()
            orderby transaction.TransactionDate.HasValue descending,
                transaction.TransactionDate descending,
                transaction.Id descending
            select new TransactionExportMovement(
                transaction.Description,
                transaction.OriginalDate,
                transaction.TransactionDate,
                transaction.Amount,
                transaction.CurrencyCode,
                transaction.Nature,
                transaction.Situation,
                category == null ? null : category.Name,
                annotation == null ? null : annotation.Note);

        // Toda a enumeração usa um único snapshot; falha/cancelamento encerra a transação ao descartar o iterator.
        await using var snapshot = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead,
            cancellationToken);
        await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            // O provider pode já ter linhas em buffer; conferir o token entre yields impede avanço após cancelamento.
            cancellationToken.ThrowIfCancellationRequested();
            yield return row;
        }

        // Commit só ocorre após EOF, evitando considerar uma enumeração interrompida como exportação concluída.
        await snapshot.CommitAsync(cancellationToken);
    }
}
