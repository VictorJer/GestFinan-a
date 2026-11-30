using System.Globalization;

namespace Finora.DatabasePreflight;

/// <summary>Argumentos públicos do preflight; credenciais só podem vir da configuração protegida do processo.</summary>
internal sealed record PreflightArguments(
    HostedDatabasePreflightOptions Options,
    bool ConnectReadOnly)
{
    private static readonly string[] RequiredOptions =
    [
        "--expected-host",
        "--expected-port",
        "--expected-database",
        "--expected-major",
        "--plan-max-connections",
        "--application-pool-budget",
        "--reserved-connections"
    ];

    // Faz parsing estrito de parâmetros não secretos e não aceita connection string na linha de comando.
    public static PreflightArguments Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var connectReadOnly = false;

        for (var index = 0; index < args.Length; index++)
        {
            if (string.Equals(args[index], "--connect-read-only", StringComparison.Ordinal))
            {
                if (connectReadOnly)
                {
                    throw new InvalidOperationException("A opção somente leitura foi repetida.");
                }

                connectReadOnly = true;
                continue;
            }

            if (!RequiredOptions.Contains(args[index], StringComparer.Ordinal) ||
                index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal) ||
                !values.TryAdd(args[index], args[index + 1]))
            {
                throw new InvalidOperationException("Os argumentos do preflight estão ausentes ou inválidos.");
            }

            index++;
        }

        if (RequiredOptions.Any(option => !values.ContainsKey(option)))
        {
            throw new InvalidOperationException("Os argumentos obrigatórios do preflight estão ausentes.");
        }

        return new PreflightArguments(
            new HostedDatabasePreflightOptions(
                values["--expected-host"],
                ParsePositiveInt(values["--expected-port"]),
                values["--expected-database"],
                ParsePositiveInt(values["--expected-major"]),
                ParsePositiveInt(values["--plan-max-connections"]),
                ParsePositiveInt(values["--application-pool-budget"]),
                ParseNonNegativeInt(values["--reserved-connections"])),
            connectReadOnly);
    }

    // Aceita somente inteiros decimais para evitar coerção cultural de portas, versões e limites.
    private static int ParsePositiveInt(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : throw new InvalidOperationException("Um limite numérico obrigatório é inválido.");

    // Permite zero apenas para conexões reservadas, sem aceitar sinais ou valores negativos.
    private static int ParseNonNegativeInt(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0
            ? parsed
            : throw new InvalidOperationException("O número de conexões reservadas é inválido.");
}
