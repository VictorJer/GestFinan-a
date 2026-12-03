using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Finora.Api.Authentication;
using Finora.Api.Errors;
using Finora.Application.FinancialData;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finora.Api.Controllers;

// Lista cartões persistidos somente depois de validar a sessão e derivar dela o titular confiável.
[ApiController]
[Authorize]
[Route("api/cards")]
public sealed class CardsController(ISender sender, TimeProvider clock) : ControllerBase
{
    // A resposta é uma allowlist de apresentação e mantém sucesso vazio distinto de conexão não resolvida.
    [HttpGet]
    [EndpointSummary("Lista cartões persistidos do titular autenticado")]
    [EndpointDescription("Retorna cartões da conexão própria única. Cada limite é string decimal com sinal e exatamente quatro casas ou null, com moeda e confirmação UTC próprias; o percentual é string com duas casas ou null, faixa belowZero/withinRange/above100 e confirmação conjunta. O percentual só existe quando a API comprova mesma coleta/moeda/instante e total positivo. Limites legados sem moeda confiável ficam nulos. Não expõe IDs externos, UUIDs de coleta, credenciais, números completos, gastos ou faturas. Lista vazia não afirma ausência na origem e GET não inicia sincronização.")]
    [ProducesResponseType<CardResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        // A camada HTTP não confia em identidade fornecida pelo cliente nem em claims ausentes ou duplicadas.
        var session = JwtTokenValidation.ReadSessionClaims(User, clock);
        if (session is null)
        {
            Response.Headers.WWWAuthenticate = "Bearer";
            return ProblemResponse(StatusCodes.Status401Unauthorized);
        }

        var result = await sender.Send(new GetCurrentCardsQuery(session.UserId), cancellationToken);
        if (result.Status != CurrentCardsQueryStatus.Found || result.Cards is null)
        {
            return result.Status switch
            {
                CurrentCardsQueryStatus.ConnectionNotFound => ProblemResponse(StatusCodes.Status404NotFound),
                CurrentCardsQueryStatus.ConnectionAmbiguous => ProblemResponse(StatusCodes.Status409Conflict),
                CurrentCardsQueryStatus.InvalidRequest => ProblemResponse(StatusCodes.Status400BadRequest),
                _ => ProblemResponse(StatusCodes.Status500InternalServerError)
            };
        }

        // O mapeamento explícito impede que alterações futuras no contrato Application exponham campos de origem.
        return Ok(result.Cards.Select(card => new CardResponse(
            card.Id,
            card.Name,
            card.LastFour,
            card.CurrencyCode,
            FormatPublicLimit(card.TotalCreditLimit, card.TotalCreditLimitCurrencyCode),
            PublicLimitCurrency(card.TotalCreditLimit, card.TotalCreditLimitCurrencyCode),
            PublicLimitConfirmation(card.TotalCreditLimit, card.TotalCreditLimitCurrencyCode, card.TotalCreditLimitConfirmedAtUtc),
            FormatPublicLimit(card.AvailableCreditLimit, card.AvailableCreditLimitCurrencyCode),
            PublicLimitCurrency(card.AvailableCreditLimit, card.AvailableCreditLimitCurrencyCode),
            PublicLimitConfirmation(card.AvailableCreditLimit, card.AvailableCreditLimitCurrencyCode, card.AvailableCreditLimitConfirmedAtUtc),
            card.CommittedLimitPercent,
            card.CommittedLimitPercentRange,
            card.CommittedLimitConfirmedAtUtc)).ToArray());
    }

    // Um valor só atravessa a fronteira pública quando sua moeda própria foi confirmada; quatro casas são invariáveis.
    private static string? FormatPublicLimit(decimal? amount, string? currencyCode) =>
        amount.HasValue && !string.IsNullOrWhiteSpace(currencyCode)
            ? amount.Value.ToString("0.0000", CultureInfo.InvariantCulture)
            : null;

    // Moeda e confirmação acompanham somente um montante publicável; a data pode continuar desconhecida.
    private static string? PublicLimitCurrency(decimal? amount, string? currencyCode) =>
        amount.HasValue && !string.IsNullOrWhiteSpace(currencyCode) ? currencyCode : null;

    private static DateTimeOffset? PublicLimitConfirmation(
        decimal? amount,
        string? currencyCode,
        DateTimeOffset? confirmedAtUtc) =>
        amount.HasValue && !string.IsNullOrWhiteSpace(currencyCode) ? confirmedAtUtc : null;

    // Erros seguem o envelope sanitizado comum e não revelam identidade nem cardinalidade de dados alheios.
    private ObjectResult ProblemResponse(int status) => new(ApiProblemDetails.Create(HttpContext, status))
    {
        StatusCode = status,
        ContentTypes = { "application/problem+json" }
    };
}

// O DTO mantém valores monetários como texto exato e nunca inclui a identidade interna da coleta.
public sealed record CardResponse(
    Guid Id,
    string? Name,
    string? LastFour,
    string CurrencyCode,
    [property: Description("Limite total confirmado, string decimal canônica com sinal e exatamente quatro casas; null quando não há moeda própria confiável.")]
    [property: RegularExpression(@"^-?(?:0|[1-9]\d{0,14})\.\d{4}$")]
    string? TotalCreditLimit,
    [property: Description("Moeda em que o limite total foi confirmado; nunca é inferida da moeda atual da conta.")]
    string? TotalCreditLimitCurrencyCode,
    [property: Description("Última confirmação UTC do limite total, em ISO 8601, ou null quando desconhecida.")]
    DateTimeOffset? TotalCreditLimitConfirmedAtUtc,
    [property: Description("Limite disponível confirmado, string decimal canônica com sinal e exatamente quatro casas; null quando não há moeda própria confiável.")]
    [property: RegularExpression(@"^-?(?:0|[1-9]\d{0,14})\.\d{4}$")]
    string? AvailableCreditLimit,
    [property: Description("Moeda em que o limite disponível foi confirmado; nunca é inferida da moeda atual da conta.")]
    string? AvailableCreditLimitCurrencyCode,
    [property: Description("Última confirmação UTC do limite disponível, em ISO 8601, ou null quando desconhecida.")]
    DateTimeOffset? AvailableCreditLimitConfirmedAtUtc,
    [property: Description("Percentual matemático textual arredondado a duas casas, sem limitar resultados fora de 0–100; null quando os limites não formam par comprovado.")]
    [property: RegularExpression(@"^-?(?:0|[1-9]\d{0,21})\.\d{2}$")]
    string? CommittedLimitPercent,
    [property: Description("Faixa matemática calculada antes do arredondamento: belowZero, withinRange ou above100; null junto com os campos do percentual.")]
    [property: RegularExpression("^(belowZero|withinRange|above100)$")]
    string? CommittedLimitPercentRange,
    [property: Description("Confirmação UTC comum aos dois limites usados no cálculo, em ISO 8601; null junto com os campos do percentual.")]
    DateTimeOffset? CommittedLimitConfirmedAtUtc);
