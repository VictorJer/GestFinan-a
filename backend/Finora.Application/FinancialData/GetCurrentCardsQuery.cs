using MediatR;

namespace Finora.Application.FinancialData;

// O resumo interno preserva a procedência por limite para projetar valores seguros e calcular o indicador no backend.
public sealed record CurrentCardSummary(
    Guid Id,
    string? Name,
    string? LastFour,
    string CurrencyCode,
    decimal? TotalCreditLimit,
    string? TotalCreditLimitCurrencyCode,
    DateTimeOffset? TotalCreditLimitConfirmedAtUtc,
    Guid? TotalCreditLimitObservationId,
    decimal? AvailableCreditLimit,
    string? AvailableCreditLimitCurrencyCode,
    DateTimeOffset? AvailableCreditLimitConfirmedAtUtc,
    Guid? AvailableCreditLimitObservationId,
    string? CommittedLimitPercent = null,
    string? CommittedLimitPercentRange = null,
    DateTimeOffset? CommittedLimitConfirmedAtUtc = null);

// A cardinalidade da conexão própria é explícita para impedir escolha arbitrária quando há ambiguidade.
public enum CurrentCardsQueryStatus
{
    Found,
    ConnectionNotFound,
    ConnectionAmbiguous,
    InvalidRequest
}

// A lista é preenchida somente quando a conexão própria foi resolvida; ausência de cartões é lista vazia.
public sealed record CurrentCardsQueryResult(
    CurrentCardsQueryStatus Status,
    IReadOnlyList<CurrentCardSummary>? Cards = null);

// A identidade confiável vem da sessão; a consulta não aceita um UserId selecionável pelo cliente.
public sealed record GetCurrentCardsQuery(Guid UserId) : IRequest<CurrentCardsQueryResult>;

// O reader mantém EF Core e os predicados relacionais fora da camada de casos de uso.
public interface ICurrentCardsReader
{
    Task<CurrentCardsQueryResult> ReadAsync(Guid userId, CancellationToken cancellationToken);
}

// A Application rejeita identidade vazia antes de delegar a leitura à persistência.
public sealed class GetCurrentCardsHandler(ICurrentCardsReader reader)
    : IRequestHandler<GetCurrentCardsQuery, CurrentCardsQueryResult>
{
    public async Task<CurrentCardsQueryResult> Handle(
        GetCurrentCardsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            return new CurrentCardsQueryResult(CurrentCardsQueryStatus.InvalidRequest);
        }

        // O caso de uso calcula por cartão após a leitura própria, sem agregar dados ou levar regras ao navegador.
        var result = await reader.ReadAsync(request.UserId, cancellationToken);
        if (result.Status != CurrentCardsQueryStatus.Found || result.Cards is null)
        {
            return result;
        }

        return result with
        {
            Cards = result.Cards.Select(CommittedLimitPercentageCalculator.Enrich).ToArray()
        };
    }
}
