using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Finora.Domain.FinancialData;
using Finora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

// Exercita a rota real com sessão e persistência PostgreSQL descartável, sem chamar provedor financeiro.
[DoNotParallelize]
[TestClass]
public sealed class PostgreSqlCardsApiTests
{
    private const string CardLimitMigrationId = "20261202045901_AddCardLimitObservationProvenance";
    private static readonly Guid ConnectionId = Guid.Parse("f70c5b3a-038a-4786-ad56-483840d80680");
    private static readonly Guid SecondConnectionId = Guid.Parse("b285cbcf-2177-48fc-83cb-55e6cd902954");
    private static readonly Guid FirstCardId = Guid.Parse("a5a35003-cd81-4f07-9563-5710a034b78a");
    private static readonly Guid SecondCardId = Guid.Parse("e3f88d8b-1714-4fe6-b36e-d8d0cc37783f");
    private static readonly Guid ThirdCardId = Guid.Parse("ab6e278d-0b56-4732-b749-feb63da4aa23");
    private static readonly Guid FourthCardId = Guid.Parse("9dc90604-145e-48e8-b69a-a62bc2f6a5eb");
    private static readonly Guid FifthCardId = Guid.Parse("3f319dda-144b-40c1-a3f2-b99a7f5fc364");
    private static readonly Guid SixthCardId = Guid.Parse("6403fa2c-3305-46eb-adf8-a9b72171c8b5");
    private static readonly Guid SeventhCardId = Guid.Parse("c3f87d74-2028-4ba9-a53e-63302711c78d");
    private static readonly Guid TotalObservationId = Guid.Parse("19d883f8-c30a-4ac6-8a4c-9cf593a6b462");
    private static readonly Guid MixedTotalObservationId = Guid.Parse("2361da6a-2045-4ba8-9c84-ec4392c7717c");
    private static readonly Guid MixedAvailableObservationId = Guid.Parse("4fd4b2d9-cad0-45da-ab87-7bcb7d94e6aa");
    private static readonly Guid SameTimeTotalObservationId = Guid.Parse("d7bb15cb-c0ae-4812-b31b-3cf99bb142f0");
    private static readonly Guid SameTimeAvailableObservationId = Guid.Parse("41f00876-0028-4d4e-b0de-23d2c44d16a2");
    private static readonly DateTimeOffset LimitConfirmedAtUtc = new(2026, 12, 2, 11, 30, 0, TimeSpan.Zero);

    // Challenge anônimo preserva Bearer/Problem Details; sessão válida lê lista vazia e aplica o limite protegido.
    [TestMethod]
    public async Task CardsRouteRequiresBearerReturnsEmptyListAndUsesProtectedRateLimit()
    {
        await using var fixture = await PostgreSqlAuthenticationFixture.CreateAsync(
            apiConfiguration: RateLimitConfiguration());
        await fixture.Context.Database.MigrateAsync(CardLimitMigrationId);
        var userId = await fixture.SeedUserAsync();
        await AddConnectionAsync(fixture.Context, userId, ConnectionId, "cards-item");

        using var anonymous = await GetCardsAsync(fixture.Client);
        await PostgreSqlBearerTests.AssertChallengeAsync(anonymous);

        var token = await fixture.TokenAsync();
        using var empty = await GetCardsAsync(fixture.Client, token);
        Assert.AreEqual(HttpStatusCode.OK, empty.StatusCode);
        using (var body = JsonDocument.Parse(await empty.Content.ReadAsStringAsync()))
        {
            Assert.AreEqual(JsonValueKind.Array, body.RootElement.ValueKind);
            Assert.AreEqual(0, body.RootElement.GetArrayLength());
        }

        using var limited = await GetCardsAsync(fixture.Client, token);
        await AssertProblemAsync(limited, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
    }

    // Conexão ausente é um erro de recurso próprio com o envelope fixo, não uma lista de cartões vazia.
    [TestMethod]
    public async Task MissingOwnedConnectionReturnsSanitizedNotFound()
    {
        await using var fixture = await PostgreSqlAuthenticationFixture.CreateAsync();
        await fixture.SeedUserAsync();
        var token = await fixture.TokenAsync();

        using var response = await GetCardsAsync(fixture.Client, token);

        await AuthenticationAvailabilityTests.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    // Duas conexões próprias produzem conflito tipado em vez de escolher uma delas silenciosamente.
    [TestMethod]
    public async Task AmbiguousOwnedConnectionsReturnSanitizedConflict()
    {
        await using var fixture = await PostgreSqlAuthenticationFixture.CreateAsync();
        await fixture.Context.Database.MigrateAsync(CardLimitMigrationId);
        var userId = await fixture.SeedUserAsync();
        await AddConnectionAsync(fixture.Context, userId, ConnectionId, "cards-item-one");
        await AddConnectionAsync(fixture.Context, userId, SecondConnectionId, "cards-item-two");
        var token = await fixture.TokenAsync();

        using var response = await GetCardsAsync(fixture.Client, token);

        await AuthenticationAvailabilityTests.AssertProblemAsync(response, HttpStatusCode.Conflict);
    }

    // A allowlist publica limites apenas com moeda própria confirmada e oculta valores legados sem proveniência.
    [TestMethod]
    public async Task ResponseContainsOnlyAllowlistedCardFieldsAndKeepsOptionalValuesNull()
    {
        await using var fixture = await PostgreSqlAuthenticationFixture.CreateAsync();
        await fixture.Context.Database.MigrateAsync(CardLimitMigrationId);
        var userId = await fixture.SeedUserAsync();
        await AddConnectionAsync(fixture.Context, userId, ConnectionId, "external-item-sentinel");
        var confirmedCard = CardAccount.Create(
            FirstCardId, userId, ConnectionId, "external-card-sentinel", "BRL", "Cartão principal", "1234", 900m, 1200m);
        confirmedCard.ConfirmCreditLimits(1200m, 900m, "BRL", LimitConfirmedAtUtc, TotalObservationId);
        var legacyCard = CardAccount.Create(
            SecondCardId, userId, ConnectionId, "legacy-card-sentinel", "USD", "Cartão legado", null, 10m, 20m);
        var emptyCard = CardAccount.Create(
            ThirdCardId, userId, ConnectionId, "external-card-empty", "JPY");
        var zeroCard = CardAccount.Create(
            FourthCardId, userId, ConnectionId, "external-card-zero", "JPY");
        zeroCard.ConfirmCreditLimits(0m, 0m, "JPY", LimitConfirmedAtUtc, TotalObservationId);
        var negativeCard = CardAccount.Create(
            FifthCardId, userId, ConnectionId, "external-card-negative", "USD");
        negativeCard.ConfirmCreditLimits(-10.1234m, 12m, "USD", LimitConfirmedAtUtc, TotalObservationId);
        var mixedCurrencyCard = CardAccount.Create(
            SixthCardId, userId, ConnectionId, "external-card-mixed", "EUR");
        mixedCurrencyCard.ConfirmCreditLimits(100m, null, "USD", LimitConfirmedAtUtc, MixedTotalObservationId);
        mixedCurrencyCard.ConfirmCreditLimits(null, 50m, "EUR", LimitConfirmedAtUtc, MixedAvailableObservationId);
        var separateObservationCard = CardAccount.Create(
            SeventhCardId, userId, ConnectionId, "external-card-separate-observation", "BRL");
        separateObservationCard.ConfirmCreditLimits(
            100m, null, "BRL", LimitConfirmedAtUtc, SameTimeTotalObservationId);
        separateObservationCard.ConfirmCreditLimits(
            null, 50m, "BRL", LimitConfirmedAtUtc, SameTimeAvailableObservationId);
        fixture.Context.Set<CardAccount>().AddRange(
            confirmedCard, legacyCard, emptyCard, zeroCard, negativeCard, mixedCurrencyCard, separateObservationCard);
        await fixture.Context.SaveChangesAsync();
        var token = await fixture.TokenAsync();

        using var response = await GetCardsAsync(fixture.Client, token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(json);
        Assert.AreEqual(7, body.RootElement.GetArrayLength());
        var first = body.RootElement.EnumerateArray().Single(card =>
            card.GetProperty("id").GetGuid() == FirstCardId);
        CollectionAssert.AreEquivalent(
            new[]
            {
                "id", "name", "lastFour", "currencyCode",
                "totalCreditLimit", "totalCreditLimitCurrencyCode", "totalCreditLimitConfirmedAtUtc",
                "availableCreditLimit", "availableCreditLimitCurrencyCode", "availableCreditLimitConfirmedAtUtc",
                "committedLimitPercent", "committedLimitPercentRange", "committedLimitConfirmedAtUtc"
            },
            first.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.AreEqual("Cartão principal", first.GetProperty("name").GetString());
        Assert.AreEqual("1234", first.GetProperty("lastFour").GetString());
        Assert.AreEqual("BRL", first.GetProperty("currencyCode").GetString());
        Assert.AreEqual("1200.0000", first.GetProperty("totalCreditLimit").GetString());
        Assert.AreEqual("900.0000", first.GetProperty("availableCreditLimit").GetString());
        Assert.AreEqual("BRL", first.GetProperty("totalCreditLimitCurrencyCode").GetString());
        Assert.AreEqual("BRL", first.GetProperty("availableCreditLimitCurrencyCode").GetString());
        Assert.AreEqual(LimitConfirmedAtUtc,
            first.GetProperty("totalCreditLimitConfirmedAtUtc").GetDateTimeOffset());
        Assert.AreEqual(LimitConfirmedAtUtc,
            first.GetProperty("availableCreditLimitConfirmedAtUtc").GetDateTimeOffset());
        Assert.AreEqual("25.00", first.GetProperty("committedLimitPercent").GetString());
        Assert.AreEqual("withinRange", first.GetProperty("committedLimitPercentRange").GetString());
        Assert.AreEqual(LimitConfirmedAtUtc,
            first.GetProperty("committedLimitConfirmedAtUtc").GetDateTimeOffset());
        var second = body.RootElement.EnumerateArray().Single(card =>
            card.GetProperty("id").GetGuid() == SecondCardId);
        Assert.AreEqual("Cartão legado", second.GetProperty("name").GetString());
        Assert.AreEqual("USD", second.GetProperty("currencyCode").GetString());
        Assert.AreEqual(JsonValueKind.Null, second.GetProperty("totalCreditLimit").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, second.GetProperty("totalCreditLimitCurrencyCode").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, second.GetProperty("totalCreditLimitConfirmedAtUtc").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, second.GetProperty("availableCreditLimit").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, second.GetProperty("availableCreditLimitCurrencyCode").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, second.GetProperty("availableCreditLimitConfirmedAtUtc").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, second.GetProperty("committedLimitPercent").ValueKind);
        var third = body.RootElement.EnumerateArray().Single(card =>
            card.GetProperty("id").GetGuid() == ThirdCardId);
        Assert.AreEqual(JsonValueKind.Null, third.GetProperty("totalCreditLimit").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, third.GetProperty("availableCreditLimit").ValueKind);
        var fourth = body.RootElement.EnumerateArray().Single(card =>
            card.GetProperty("id").GetGuid() == FourthCardId);
        Assert.AreEqual("0.0000", fourth.GetProperty("totalCreditLimit").GetString());
        Assert.AreEqual("0.0000", fourth.GetProperty("availableCreditLimit").GetString());
        Assert.AreEqual(JsonValueKind.Null, fourth.GetProperty("committedLimitPercent").ValueKind);
        var fifth = body.RootElement.EnumerateArray().Single(card =>
            card.GetProperty("id").GetGuid() == FifthCardId);
        Assert.AreEqual("-10.1234", fifth.GetProperty("totalCreditLimit").GetString());
        Assert.AreEqual("12.0000", fifth.GetProperty("availableCreditLimit").GetString());
        Assert.AreEqual(JsonValueKind.Null, fifth.GetProperty("committedLimitPercent").ValueKind);
        var sixth = body.RootElement.EnumerateArray().Single(card =>
            card.GetProperty("id").GetGuid() == SixthCardId);
        Assert.AreEqual("USD", sixth.GetProperty("totalCreditLimitCurrencyCode").GetString());
        Assert.AreEqual("EUR", sixth.GetProperty("availableCreditLimitCurrencyCode").GetString());
        Assert.AreEqual(JsonValueKind.Null, sixth.GetProperty("committedLimitPercent").ValueKind);
        var seventh = body.RootElement.EnumerateArray().Single(card =>
            card.GetProperty("id").GetGuid() == SeventhCardId);
        Assert.AreEqual(LimitConfirmedAtUtc,
            seventh.GetProperty("totalCreditLimitConfirmedAtUtc").GetDateTimeOffset());
        Assert.AreEqual(LimitConfirmedAtUtc,
            seventh.GetProperty("availableCreditLimitConfirmedAtUtc").GetDateTimeOffset());
        Assert.AreEqual(JsonValueKind.Null, seventh.GetProperty("committedLimitPercent").ValueKind);
        Assert.IsFalse(json.Contains("external-item-sentinel", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("external-card-sentinel", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("legacy-card-sentinel", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("external-card-zero", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("external-card-negative", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("external-card-mixed", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("external-card-separate-observation", StringComparison.Ordinal));
        Assert.AreEqual(0, await fixture.Context.Set<SyncRun>().CountAsync());
        Assert.IsFalse(json.Contains("ObservationId", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("observationId", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("providerMessage", StringComparison.Ordinal));
    }

    // Configuração mínima força 429 na segunda leitura autenticada, sem alterar o default de produção.
    private static Dictionary<string, string?> RateLimitConfiguration() => new()
    {
        ["RateLimiting:Protected:PermitLimit"] = "1",
        ["RateLimiting:Protected:WindowSeconds"] = "60"
    };

    // Cria vínculo sintético sem carregar identificadores da origem na resposta da API.
    private static async Task AddConnectionAsync(
        FinoraDbContext context,
        Guid userId,
        Guid connectionId,
        string externalItemId)
    {
        context.Set<FinancialConnection>().Add(
            FinancialConnection.Create(connectionId, userId, "pluggy", externalItemId));
        await context.SaveChangesAsync();
    }

    // Cada chamada recebe seu próprio Bearer; a variante anônima exercita o challenge HTTP real.
    private static async Task<HttpResponseMessage> GetCardsAsync(HttpClient client, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/cards");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    // A resposta 429 mantém somente o código fixo de Problem Details e traceId.
    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        Assert.AreEqual(expectedStatus, response.StatusCode);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(json);
        Assert.AreEqual((int)expectedStatus, problem.RootElement.GetProperty("status").GetInt32());
        Assert.AreEqual(expectedCode, problem.RootElement.GetProperty("code").GetString());
        Assert.IsFalse(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("traceId").GetString()));
        Assert.IsFalse(json.Contains("sentinel", StringComparison.Ordinal));
    }
}
