using System.Globalization;
using System.Net;
using System.Text;
using Finora.Application.Pluggy;
using Finora.Infrastructure.Pluggy;

namespace Finora.Api.Tests;

// Exercita a allowlist HTTP e a validação dos limites usando exclusivamente respostas sintéticas em memória.
[TestClass]
public sealed class PluggyCreditLimitImportTests
{
    private const string ItemId = "synthetic-limit-item";
    private const string AccountId = "synthetic-limit-card";
    private static readonly DateOnly DateFrom = new(2026, 12, 1);

    // Valores completos, parciais, nulos e extremos preservam moeda e semântica sem derivar um limite do outro.
    [TestMethod]
    [DataRow("\"creditData\":{\"creditLimit\":100.1234,\"availableCreditLimit\":75.0000}", "USD", "100.1234", "75.0000")]
    [DataRow("\"creditData\":{\"creditLimit\":125}", "BRL", "125", null)]
    [DataRow("\"creditData\":{\"creditLimit\":null,\"availableCreditLimit\":0}", "JPY", null, "0")]
    [DataRow("", "EUR", null, null)]
    [DataRow("\"creditData\":null", "CAD", null, null)]
    [DataRow("\"creditData\":{\"creditLimit\":0,\"availableCreditLimit\":0}", "BRL", "0", "0")]
    [DataRow("\"creditData\":{\"creditLimit\":-10.1234,\"availableCreditLimit\":-1.2345}", "USD", "-10.1234", "-1.2345")]
    [DataRow("\"creditData\":{\"creditLimit\":80,\"availableCreditLimit\":100}", "EUR", "80", "100")]
    [DataRow("\"creditData\":{\"creditLimit\":1.23000,\"availableCreditLimit\":999999999999999.9999}", "JPY", "1.23000", "999999999999999.9999")]
    public async Task ValidCreditLimitObservationsEnterSnapshotWithoutInference(
        string accountFields,
        string currencyCode,
        string? expectedTotal,
        string? expectedAvailable)
    {
        using var api = CreateApi(accountFields, currencyCode);

        var result = await new PluggyTransactionImportReader(api, TimeProvider.System)
            .ReadAsync(ItemId, DateFrom, CancellationToken.None);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Snapshot);
        var account = result.Snapshot.Accounts.Single();
        Assert.AreEqual(currencyCode, account.CurrencyCode);
        Assert.AreEqual(ParseExpected(expectedTotal), account.TotalCreditLimit);
        Assert.AreEqual(ParseExpected(expectedAvailable), account.AvailableCreditLimit);
    }

    // Tipo JSON incorreto, overflow ou fração não representável recusa o snapshot inteiro sem publicar limites parciais.
    [TestMethod]
    [DataRow("\"creditData\":{\"creditLimit\":\"100\"}")]
    [DataRow("\"creditData\":{\"availableCreditLimit\":true}")]
    [DataRow("\"creditData\":{\"creditLimit\":1.23456}")]
    [DataRow("\"creditData\":{\"availableCreditLimit\":-1.00001}")]
    [DataRow("\"creditData\":{\"creditLimit\":1000000000000000}")]
    [DataRow("\"creditData\":{\"availableCreditLimit\":1e100}")]
    [DataRow("\"creditData\":{\"creditLimit\":[]}")]
    [DataRow("\"creditData\":{\"availableCreditLimit\":{\"amount\":10}}")]
    [DataRow("\"creditData\":\"malformed-object\"")]
    public async Task InvalidCreditLimitShapeOrPrecisionRejectsWholeSnapshot(string accountFields)
    {
        using var api = CreateApi(accountFields, "BRL");

        var result = await new PluggyTransactionImportReader(api, TimeProvider.System)
            .ReadAsync(ItemId, DateFrom, CancellationToken.None);

        Assert.IsFalse(result.Succeeded);
        Assert.IsNull(result.Snapshot);
        Assert.AreEqual(TransactionImportFailureCode.InvalidResponse, result.FailureCode);
    }

    // Compõe somente envelopes HTTP mínimos e não abre rede nem inclui limites em logs ou resultados operacionais.
    private static PluggyApiClient CreateApi(string accountFields, string currencyCode)
    {
        var account =
            $"{{\"id\":\"{AccountId}\",\"itemId\":\"{ItemId}\",\"type\":\"CREDIT\",\"subtype\":\"CREDIT_CARD\",\"currencyCode\":\"{currencyCode}\""
            + (string.IsNullOrEmpty(accountFields) ? string.Empty : $",{accountFields}")
            + "}";
        var accountsPage =
            $"{{\"page\":1,\"total\":1,\"totalPages\":1,\"results\":[{account}]}}";

        return new PluggyApiClient(
            new HttpClient(new SyntheticImportHandler(path => path switch
            {
                "/auth" => JsonResponse("{\"apiKey\":\"synthetic-api-key\"}"),
                $"/items/{ItemId}" => JsonResponse(
                    "{\"status\":\"UPDATED\",\"executionStatus\":\"SUCCESS\",\"consentExpiresAt\":\"2030-01-01T00:00:00Z\",\"error\":null}"),
                "/accounts" => JsonResponse(accountsPage),
                "/v2/transactions" => JsonResponse("{\"results\":[],\"next\":null}"),
                _ => throw new AssertFailedException("Request sintético inesperado: " + path)
            }))
            {
                BaseAddress = PluggyApiClient.BaseAddress
            },
            new PluggyOptions("synthetic-client", "synthetic-secret", null, null));
    }

    // Mantém a comparação independente da cultura da máquina e preserva as casas decimais informadas no cenário.
    private static decimal? ParseExpected(string? value) => value is null
        ? null
        : decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture);

    // As respostas em memória cobrem autenticação, item válido, conta sintética e conjunto vazio de movimentos.
    private static HttpResponseMessage JsonResponse(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    // Encaminha somente o caminho da API fixa para o cenário correspondente, sem transporte externo.
    private sealed class SyntheticImportHandler(Func<string, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(respond(request.RequestUri!.AbsolutePath));
    }
}
