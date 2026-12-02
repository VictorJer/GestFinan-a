using Finora.Application.FinancialData;

namespace Finora.Api.Tests;

// Valida a fórmula e as provas de elegibilidade sem banco, rede ou valores reais de cartões.
[TestClass]
public sealed class CommittedLimitPercentageCalculatorTests
{
    private static readonly Guid ObservationId = Guid.Parse("c2ca4ad7-b94f-4c3b-829a-a3d1975651bd");
    private static readonly DateTimeOffset ConfirmedAtUtc = new(2026, 12, 2, 11, 30, 0, TimeSpan.Zero);

    // Os valores de referência são funções dos dois limites da mesma coleta, sem qualquer movimento financeiro.
    [TestMethod]
    public void CalculatesReferencePercentagesAndRetainsTheJointConfirmation()
    {
        AssertResult(100m, 100m, "0.00", "withinRange");
        AssertResult(100m, 50m, "50.00", "withinRange");
        AssertResult(100m, 0m, "100.00", "withinRange");

        var result = Calculate(100m, 50m);
        Assert.AreEqual(ConfirmedAtUtc, result!.ConfirmedAtUtc);
    }

    // Moeda, timestamp UTC e UUID comum são provas simultâneas; coincidência de horário isolada não basta.
    [TestMethod]
    public void RequiresBothLimitsSameCurrencyUtcConfirmationAndObservation()
    {
        Assert.IsNull(Calculate(null, 50m));
        Assert.IsNull(Calculate(100m, null));
        Assert.IsNull(Calculate(0m, 0m));
        Assert.IsNull(Calculate(-1m, 0m));
        Assert.IsNull(Calculate(100m, 50m, availableCurrency: "USD"));
        Assert.IsNull(Calculate(100m, 50m, availableObservationId: Guid.NewGuid()));
        Assert.IsNull(Calculate(100m, 50m, totalObservationId: Guid.Empty));
        Assert.IsNull(Calculate(100m, decimal.MinValue));
        Assert.IsNull(Calculate(100m, 1_000_000_000_000_000m));
        Assert.IsNull(CommittedLimitPercentageCalculator.Calculate(
            100m, "BRL", null, ObservationId, 50m, "BRL", ConfirmedAtUtc, ObservationId));
        Assert.IsNull(CommittedLimitPercentageCalculator.Calculate(
            100m, "BRL", ConfirmedAtUtc, ObservationId, 50m, "BRL", null, ObservationId));
        Assert.IsNull(Calculate(100m, 50m,
            availableConfirmedAtUtc: ConfirmedAtUtc.ToOffset(TimeSpan.FromHours(-3))));
        Assert.IsNull(Calculate(100m, 50m, availableConfirmedAtUtc: ConfirmedAtUtc.AddTicks(1)));
    }

    // Uma nova coleta de só um campo invalida o percentual mesmo se o horário, a moeda ou o valor coincidirem.
    [TestMethod]
    public void DifferentObservationsAtTheSameTimestampCannotBeCombined()
    {
        var result = Calculate(100m, 50m, availableObservationId: Guid.NewGuid());

        Assert.IsNull(result);
    }

    // A faixa é decidida antes do arredondamento e o texto nunca limita resultados negativos ou acima de cem.
    [TestMethod]
    public void ClassifiesOutOfRangeValuesBeforeRoundingAndPreservesTheTextualResult()
    {
        AssertResult(100m, 150m, "-50.00", "belowZero");
        AssertResult(100m, -25m, "125.00", "above100");
        AssertResult(100m, 100.0001m, "0.00", "belowZero");
        AssertResult(100m, -0.0001m, "100.00", "above100");
    }

    // Arredondamento de empate afasta do zero em ambas as direções, inclusive fora da faixa normal.
    [TestMethod]
    public void RoundsMidpointsAwayFromZero()
    {
        AssertResult(200m, 199.99m, "0.01", "withinRange");
        AssertResult(200m, 200.01m, "-0.01", "belowZero");
        AssertResult(200m, -0.01m, "100.01", "above100");
    }

    // BigInteger permite extremos Numeric(19,4) sem overflow nem precisão binária intermediária.
    [TestMethod]
    public void HandlesNumeric19Scale4ExtremesExactly()
    {
        const decimal maximum = 999_999_999_999_999.9999m;
        var result = Calculate(0.0001m, maximum);

        Assert.IsNotNull(result);
        Assert.AreEqual("-999999999999999999800.00", result.Value);
        Assert.AreEqual("belowZero", result.Range);
    }

    // Uma coleta sem novos limites conserva o par antigo; a projeção mantém sua data e seus fatos individuais.
    [TestMethod]
    public void EnrichesOnlyAnEligiblePairAndRetainsKnownLimitsWhenUnavailable()
    {
        var eligible = new CurrentCardSummary(
            Guid.NewGuid(), "Cartão sintético", "1234", "BRL",
            100m, "BRL", ConfirmedAtUtc, ObservationId,
            50m, "BRL", ConfirmedAtUtc, ObservationId);
        var ineligible = eligible with { AvailableCreditLimitObservationId = Guid.NewGuid() };

        var calculated = CommittedLimitPercentageCalculator.Enrich(eligible);
        var unavailable = CommittedLimitPercentageCalculator.Enrich(ineligible);

        Assert.AreEqual("50.00", calculated.CommittedLimitPercent);
        Assert.AreEqual("withinRange", calculated.CommittedLimitPercentRange);
        Assert.AreEqual(ConfirmedAtUtc, calculated.CommittedLimitConfirmedAtUtc);
        Assert.IsNull(unavailable.CommittedLimitPercent);
        Assert.IsNull(unavailable.CommittedLimitPercentRange);
        Assert.IsNull(unavailable.CommittedLimitConfirmedAtUtc);
        Assert.AreEqual(100m, unavailable.TotalCreditLimit);
        Assert.AreEqual(50m, unavailable.AvailableCreditLimit);
    }

    // Permite variar uma única prova por teste e reaproveita datas/IDs artificiais determinísticos.
    private static CommittedLimitPercentage? Calculate(
        decimal? total,
        decimal? available,
        string totalCurrency = "BRL",
        string availableCurrency = "BRL",
        DateTimeOffset? totalConfirmedAtUtc = null,
        DateTimeOffset? availableConfirmedAtUtc = null,
        Guid? totalObservationId = null,
        Guid? availableObservationId = null) =>
        CommittedLimitPercentageCalculator.Calculate(
            total,
            totalCurrency,
            totalConfirmedAtUtc ?? ConfirmedAtUtc,
            totalObservationId ?? ObservationId,
            available,
            availableCurrency,
            availableConfirmedAtUtc ?? ConfirmedAtUtc,
            availableObservationId ?? ObservationId);

    // Verifica simultaneamente texto decimal exato e classificação matemática independente do arredondamento.
    private static void AssertResult(decimal total, decimal available, string value, string range)
    {
        var result = Calculate(total, available);

        Assert.IsNotNull(result);
        Assert.AreEqual(value, result.Value);
        Assert.AreEqual(range, result.Range);
    }
}
