using System.Globalization;
using System.Numerics;

namespace Finora.Application.FinancialData;

/// <summary>Contém o resultado textual e a faixa matemática do par de limites confirmado em conjunto.</summary>
public sealed record CommittedLimitPercentage(string Value, string Range, DateTimeOffset ConfirmedAtUtc);

/// <summary>Deriva o percentual usando apenas limites com procedência própria comprovadamente comum.</summary>
public static class CommittedLimitPercentageCalculator
{
    private const decimal Numeric19Scale4Maximum = 999_999_999_999_999.9999m;
    private const decimal Scale4Factor = 10_000m;

    /// <summary>Retorna null se moeda, confirmação UTC ou identidade de coleta não provarem um par comum.</summary>
    public static CommittedLimitPercentage? Calculate(
        decimal? totalCreditLimit,
        string? totalCurrencyCode,
        DateTimeOffset? totalConfirmedAtUtc,
        Guid? totalObservationId,
        decimal? availableCreditLimit,
        string? availableCurrencyCode,
        DateTimeOffset? availableConfirmedAtUtc,
        Guid? availableObservationId)
    {
        // Falta de qualquer prova, limite desconhecido ou total não positivo torna somente o indicador indisponível.
        if (!totalCreditLimit.HasValue
            || !availableCreditLimit.HasValue
            || string.IsNullOrWhiteSpace(totalCurrencyCode)
            || !string.Equals(totalCurrencyCode, availableCurrencyCode, StringComparison.Ordinal)
            || !totalObservationId.HasValue
            || totalObservationId.Value == Guid.Empty
            || !availableObservationId.HasValue
            || availableObservationId.Value == Guid.Empty
            || totalObservationId != availableObservationId
            || totalConfirmedAtUtc is null
            || availableConfirmedAtUtc is null
            || totalConfirmedAtUtc.Value.Offset != TimeSpan.Zero
            || availableConfirmedAtUtc.Value.Offset != TimeSpan.Zero
            || totalConfirmedAtUtc.Value != availableConfirmedAtUtc.Value
            || totalCreditLimit <= 0)
        {
            return null;
        }

        // Numeric(19,4) é convertido em inteiros exatos; nenhuma divisão decimal/binária intermediária é usada.
        if (!TryScale(totalCreditLimit.Value, out var totalUnits)
            || !TryScale(availableCreditLimit.Value, out var availableUnits))
        {
            return null;
        }

        // Como o total é positivo, disponibilidade acima dele significa percentual < 0; saldo negativo significa > 100.
        var exactDifference = totalUnits - availableUnits;
        var range = availableUnits > totalUnits
            ? "belowZero"
            : availableUnits < BigInteger.Zero
                ? "above100"
                : "withinRange";

        // O quociente é escalado em centésimos de ponto percentual e o resto define empate afastado de zero.
        var numerator = exactDifference * 10_000;
        var roundedHundredths = BigInteger.DivRem(numerator, totalUnits, out var remainder);
        if (BigInteger.Abs(remainder) * 2 >= totalUnits)
        {
            roundedHundredths += numerator.Sign < 0 ? -BigInteger.One : BigInteger.One;
        }

        return new CommittedLimitPercentage(
            FormatHundredths(roundedHundredths),
            range,
            totalConfirmedAtUtc.Value);
    }

    /// <summary>Acrescenta o resultado elegível ao resumo sem alterar os limites e suas procedências individuais.</summary>
    public static CurrentCardSummary Enrich(CurrentCardSummary card)
    {
        var percentage = Calculate(
            card.TotalCreditLimit,
            card.TotalCreditLimitCurrencyCode,
            card.TotalCreditLimitConfirmedAtUtc,
            card.TotalCreditLimitObservationId,
            card.AvailableCreditLimit,
            card.AvailableCreditLimitCurrencyCode,
            card.AvailableCreditLimitConfirmedAtUtc,
            card.AvailableCreditLimitObservationId);

        return card with
        {
            CommittedLimitPercent = percentage?.Value,
            CommittedLimitPercentRange = percentage?.Range,
            CommittedLimitConfirmedAtUtc = percentage?.ConfirmedAtUtc
        };
    }

    // Valores fora de numeric(19,4), com escala extra ou que excedem a faixa falham fechados sem arredondar.
    private static bool TryScale(decimal amount, out BigInteger scaled)
    {
        scaled = BigInteger.Zero;
        if (amount > Numeric19Scale4Maximum || amount < -Numeric19Scale4Maximum)
        {
            return false;
        }

        var exactScaledAmount = amount * Scale4Factor;
        if (exactScaledAmount != decimal.Truncate(exactScaledAmount))
        {
            return false;
        }

        scaled = new BigInteger(exactScaledAmount);
        return true;
    }

    // Converte centésimos inteiros em texto decimal invariantemente, preservando sinal e magnitude sem limite.
    private static string FormatHundredths(BigInteger value)
    {
        var magnitude = BigInteger.Abs(value);
        var whole = BigInteger.DivRem(magnitude, 100, out var fractional);
        var sign = value.Sign < 0 ? "-" : string.Empty;
        return string.Concat(
            sign,
            whole.ToString(CultureInfo.InvariantCulture),
            ".",
            fractional.ToString("D2", CultureInfo.InvariantCulture));
    }
}
