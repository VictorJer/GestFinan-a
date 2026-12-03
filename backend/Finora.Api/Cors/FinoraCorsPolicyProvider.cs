using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Finora.Api.Cors;

// Seleciona políticas contextuais para sincronização e carteira, mantendo a política base como fallback.
internal sealed class FinoraCorsPolicyProvider(IOptions<CorsOptions> corsOptions) : ICorsPolicyProvider
{
    // A exceção de sincronização permanece prioritária; PUT/DELETE só recebem a política ampliada na rota de item.
    public Task<CorsPolicy?> GetPolicyAsync(HttpContext context, string? policyName)
    {
        var selectedPolicyName = policyName;
        if (string.Equals(policyName, FinoraCors.PolicyName, StringComparison.Ordinal))
        {
            if (FinoraCors.IsSyncIntentRequest(context.Request))
            {
                selectedPolicyName = FinoraCors.SyncIntentPolicyName;
            }
            else if (FinoraCors.IsInvestmentMutationRequest(context.Request))
            {
                selectedPolicyName = FinoraCors.InvestmentMutationPolicyName;
            }
        }

        var selectedPolicy = selectedPolicyName is null
            ? null
            : corsOptions.Value.GetPolicy(selectedPolicyName);
        return Task.FromResult(selectedPolicy);
    }
}
