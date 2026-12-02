using System.Net;
using System.Text;
using Finora.Application.Pluggy;
using Finora.Infrastructure.Pluggy;

namespace Finora.Api.Tests;

// Exercita statusDetail de cartões com fixtures HTTP sintéticas e sem atribuir avisos de produto a contas individuais.
[TestClass]
public sealed class PluggyCreditCardWarningTests
{
    private const string ItemId = "synthetic-warning-item";
    private const string PrivateMessage = "provider-warning-private-sentinel";

    // CC_007 com produto atualizado é sinal sanitizado; o cartão permanece sem limites informados nesta coleta.
    [TestMethod]
    public async Task UpdatedItemKeepsCreditLimitWarningWithoutInventingOrAssigningLimits()
    {
        var response = ItemResponse("UPDATED", "SUCCESS", isUpdated: true, includeWarning: true);
        var rig = CreateReader(response);
        using var api = rig.Api;

        var result = await new PluggyTransactionImportReader(api, TimeProvider.System)
            .ReadAsync(ItemId, new DateOnly(2026, 12, 2), CancellationToken.None);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Snapshot);
        Assert.IsTrue(result.Snapshot.CreditCardsUpdated);
        Assert.IsTrue(result.Snapshot.HasCreditLimitUnavailableWarning);
        var account = result.Snapshot.Accounts.Single();
        Assert.IsNull(account.TotalCreditLimit);
        Assert.IsNull(account.AvailableCreditLimit);
        Assert.IsFalse(result.ToString()!.Contains(PrivateMessage, StringComparison.Ordinal));
        Assert.IsFalse(result.Snapshot.ToString()!.Contains(PrivateMessage, StringComparison.Ordinal));
        Assert.AreEqual(4, rig.Requests.Count);
    }

    // Produto explicitamente incompleto ou execução parcial continua recusado mesmo quando o warning é conhecido.
    [TestMethod]
    [DataRow("UPDATED", "PARTIAL_SUCCESS", false)]
    [DataRow("UPDATED", "SUCCESS", false)]
    [DataRow("WAITING_USER_INPUT", "SUCCESS", true)]
    public async Task IncompleteProductOrItemStateDoesNotReturnSnapshot(
        string status,
        string executionStatus,
        bool isUpdated)
    {
        var rig = CreateReader(ItemResponse(status, executionStatus, isUpdated, includeWarning: true));
        using var api = rig.Api;

        var result = await new PluggyTransactionImportReader(api, TimeProvider.System)
            .ReadAsync(ItemId, new DateOnly(2026, 12, 2), CancellationToken.None);

        Assert.IsFalse(result.Succeeded);
        Assert.IsNull(result.Snapshot);
        Assert.AreEqual(TransactionImportFailureCode.ProviderUnavailable, result.FailureCode);
        Assert.AreEqual(2, rig.Requests.Count);
        Assert.IsFalse(result.ToString()!.Contains(PrivateMessage, StringComparison.Ordinal));
    }

    // Falha HTTP do item mantém a tradução existente e nunca repassa texto bruto da origem.
    [TestMethod]
    public async Task ExternalItemFailureRemainsSanitizedAndDoesNotReachAccounts()
    {
        var rig = CreateReader(null, failItem: true);
        using var api = rig.Api;

        var result = await new PluggyTransactionImportReader(api, TimeProvider.System)
            .ReadAsync(ItemId, new DateOnly(2026, 12, 2), CancellationToken.None);

        Assert.IsFalse(result.Succeeded);
        Assert.IsNull(result.Snapshot);
        Assert.AreEqual(TransactionImportFailureCode.ProviderUnavailable, result.FailureCode);
        Assert.AreEqual(2, rig.Requests.Count);
        Assert.IsFalse(result.ToString()!.Contains(PrivateMessage, StringComparison.Ordinal));
    }

    // Monta JSON de item compatível com statusDetail e inclui mensagens que nunca devem atravessar o DTO allowlisted.
    private static string ItemResponse(string status, string executionStatus, bool isUpdated, bool includeWarning)
    {
        var warnings = includeWarning
            ? $"[{{\"code\":\"OTHER_001\",\"message\":\"{PrivateMessage}\"}},{{\"code\":\"CC_007\",\"message\":\"{PrivateMessage}\",\"providerMessage\":\"{PrivateMessage}\"}}]"
            : "[]";
        return $"{{\"status\":\"{status}\",\"executionStatus\":\"{executionStatus}\",\"consentExpiresAt\":\"2030-01-01T00:00:00Z\",\"error\":null,\"statusDetail\":{{\"creditCards\":{{\"isUpdated\":{isUpdated.ToString().ToLowerInvariant()},\"warnings\":{warnings}}}}}}}";
    }

    // Mantém falha externa distinta de item válido e limita todos os requests a caminhos da API fixa.
    private static ReaderRig CreateReader(string? itemResponse, bool failItem = false)
    {
        var requests = new List<string>();
        var handler = new WarningHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            requests.Add(path);
            return path switch
            {
                "/auth" => JsonResponse("{\"apiKey\":\"synthetic-api-key\"}"),
                $"/items/{ItemId}" when failItem => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = new StringContent(PrivateMessage, Encoding.UTF8, "text/plain")
                },
                $"/items/{ItemId}" => JsonResponse(itemResponse!),
                "/accounts" => JsonResponse(
                    $"{{\"page\":1,\"total\":1,\"totalPages\":1,\"results\":[{{\"id\":\"warning-card\",\"itemId\":\"{ItemId}\",\"type\":\"CREDIT\",\"subtype\":\"CREDIT_CARD\",\"currencyCode\":\"BRL\"}}]}}"),
                "/v2/transactions" => JsonResponse("{\"results\":[],\"next\":null}"),
                _ => throw new AssertFailedException("Request sintético inesperado: " + path)
            };
        });
        var api = new PluggyApiClient(
            new HttpClient(handler) { BaseAddress = PluggyApiClient.BaseAddress },
            new PluggyOptions("synthetic-client", "synthetic-secret", null, null));
        return new ReaderRig(api, requests);
    }

    // Respostas JSON ficam em memória e contêm apenas identidades sintéticas.
    private static HttpResponseMessage JsonResponse(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    // Registra caminhos sem encaminhar qualquer request para rede externa.
    private sealed class WarningHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(respond(request));
    }

    // Agrupa cliente e requests sintéticos para conferir que falhas bloqueiam chamadas posteriores.
    private sealed record ReaderRig(PluggyApiClient Api, List<string> Requests);
}
