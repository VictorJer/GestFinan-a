using Finora.Application.FinancialData;
using Finora.Domain.FinancialData;
using Microsoft.EntityFrameworkCore;

namespace Finora.Infrastructure.Persistence;

// Projeta somente cartões da conexão própria, incluindo limites e sua procedência interna para validação protegida.
public sealed class CurrentCardsReader(FinoraDbContext dbContext) : ICurrentCardsReader
{
    public async Task<CurrentCardsQueryResult> ReadAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        // Duas linhas do próprio titular distinguem ausência, conexão única e ambiguidade sem selecionar arbitrariamente.
        var connectionIds = await dbContext.Set<FinancialConnection>()
            .AsNoTracking()
            .Where(connection => connection.UserId == userId)
            .OrderBy(connection => connection.Id)
            .Select(connection => connection.Id)
            .Take(2)
            .ToArrayAsync(cancellationToken);

        if (connectionIds.Length == 0)
        {
            return new CurrentCardsQueryResult(CurrentCardsQueryStatus.ConnectionNotFound);
        }

        if (connectionIds.Length > 1)
        {
            return new CurrentCardsQueryResult(CurrentCardsQueryStatus.ConnectionAmbiguous);
        }

        // Titular e conexão são ambos predicados da consulta para manter isolamento em profundidade no banco.
        var cards = await dbContext.Set<CardAccount>()
            .AsNoTracking()
            .Where(card => card.UserId == userId && card.ConnectionId == connectionIds[0])
            .OrderBy(card => card.Id)
            .Select(card => new CurrentCardSummary(
                card.Id,
                card.Name,
                card.LastFour,
                card.CurrencyCode,
                card.TotalCreditLimit,
                card.TotalCreditLimitCurrencyCode,
                card.TotalCreditLimitConfirmedAtUtc,
                card.TotalCreditLimitObservationId,
                card.AvailableCreditLimit,
                card.AvailableCreditLimitCurrencyCode,
                card.AvailableCreditLimitConfirmedAtUtc,
                card.AvailableCreditLimitObservationId))
            .ToArrayAsync(cancellationToken);

        return new CurrentCardsQueryResult(CurrentCardsQueryStatus.Found, cards);
    }
}
