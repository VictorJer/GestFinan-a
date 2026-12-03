using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Finora.Api.Cors;

// Mantém uma única allowlist explícita; a ausência de configuração cria política fechada, sem bloquear HTTP sem Origin.
internal static class FinoraCors
{
    internal const string PolicyName = "FinoraBrowserClients";
    internal const string SyncIntentPolicyName = "FinoraSyncIntentBrowserClients";
    internal const string InvestmentMutationPolicyName = "FinoraInvestmentMutationBrowserClients";

    // A allowlist é validada antes da composição para que configuração inválida nunca amplie acesso silenciosamente.
    internal static IServiceCollection AddFinoraCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = ReadOrigins(configuration);
        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy => ConfigurePolicy(policy, origins, includeIdempotencyKey: false));
            options.AddPolicy(SyncIntentPolicyName, policy => ConfigurePolicy(policy, origins, includeIdempotencyKey: true));
            options.AddPolicy(InvestmentMutationPolicyName, policy => ConfigureInvestmentMutationPolicy(policy, origins));
        });

        // O provider escolhe as políticas contextuais de sincronização ou carteira no mesmo UseCors.
        services.AddSingleton<ICorsPolicyProvider, FinoraCorsPolicyProvider>();
        return services;
    }

    // Política base e sincronização compartilham origens/métodos; somente a sincronização inclui Idempotency-Key.
    private static void ConfigurePolicy(CorsPolicyBuilder policy, string[] origins, bool includeIdempotencyKey)
    {
        if (origins.Length == 0) { return; }

        var headers = includeIdempotencyKey
            ? new[] { "Authorization", "Content-Type", "Idempotency-Key" }
            : new[] { "Authorization", "Content-Type" };

        policy.WithOrigins(origins)
            .WithMethods("GET", "POST", "PATCH")
            .WithHeaders(headers);
    }

    // A política de carteira preserva origem e cabeçalhos base, acrescentando PUT/DELETE apenas no despacho contextual.
    private static void ConfigureInvestmentMutationPolicy(CorsPolicyBuilder policy, string[] origins)
    {
        if (origins.Length == 0) { return; }

        policy.WithOrigins(origins)
            .WithMethods("GET", "POST", "PATCH", "PUT", "DELETE")
            .WithHeaders("Authorization", "Content-Type");
    }

    // A política adicional vale para POST efetivo ou seu preflight, sem aceitar prefixos ou métodos duplicados.
    internal static bool IsSyncIntentRequest(HttpRequest request)
    {
        if (!IsSyncIntentPath(request.Path)) { return false; }
        if (HttpMethods.IsPost(request.Method)) { return true; }
        if (!HttpMethods.IsOptions(request.Method)) { return false; }

        var requestedMethods = request.Headers["Access-Control-Request-Method"];
        return requestedMethods.Count == 1 &&
            string.Equals(requestedMethods[0], HttpMethods.Post, StringComparison.OrdinalIgnoreCase);
    }

    // Seleciona a política ampliada somente para mutação efetiva ou preflight exato de item da carteira.
    internal static bool IsInvestmentMutationRequest(HttpRequest request)
    {
        if (!IsInvestmentItemPath(request.Path)) { return false; }
        if (HttpMethods.IsPut(request.Method) || HttpMethods.IsDelete(request.Method)) { return true; }
        if (!HttpMethods.IsOptions(request.Method)) { return false; }

        var requestedMethods = request.Headers["Access-Control-Request-Method"];
        return requestedMethods.Count == 1 &&
            (string.Equals(requestedMethods[0], HttpMethods.Put, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(requestedMethods[0], HttpMethods.Delete, StringComparison.OrdinalIgnoreCase));
    }

    // A comparação de caminho completo impede que endpoints semelhantes herdem a exceção de cabeçalho.
    private static bool IsSyncIntentPath(PathString path) =>
        string.Equals(path.Value, "/api/connections/current/sync", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path.Value, "/api/connections/current/sync/on-entry", StringComparison.OrdinalIgnoreCase);

    // Exige os quatro segmentos completos do endpoint sem tentar validar ou interpretar o identificador.
    private static bool IsInvestmentItemPath(PathString path)
    {
        var segments = path.Value?.Split('/');
        return segments is { Length: 4 } &&
            segments[0].Length == 0 &&
            string.Equals(segments[1], "api", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[2], "investments", StringComparison.OrdinalIgnoreCase) &&
            segments[3].Length > 0;
    }

    // Aceita somente origens HTTP(S) completas, sem wildcard, path, credenciais, query ou fragmento.
    private static string[] ReadOrigins(IConfiguration configuration)
    {
        var configured = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var origins = new List<string>(configured.Length);
        foreach (var origin in configured)
        {
            if (string.IsNullOrWhiteSpace(origin) || !string.Equals(origin, origin.Trim(), StringComparison.Ordinal) ||
                !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" ||
                !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
                !string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Cors:AllowedOrigins contém origem inválida.");
            }

            if (origins.Contains(origin, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Cors:AllowedOrigins contém origens duplicadas.");
            }

            origins.Add(origin);
        }

        return origins.ToArray();
    }
}
