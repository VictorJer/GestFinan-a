namespace Finora.DatabasePreflight;

internal static class Program
{
    // Executa validação sem rede por padrão; conexão de inspeção só ocorre com opt-in explícito.
    internal static async Task<int> Main(string[] args)
    {
        try
        {
            var arguments = PreflightArguments.Parse(args);
            var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Finora");
            HostedDatabasePreflight.ValidateConnectionString(connectionString, arguments.Options);
            Console.WriteLine("Destino esperado, TLS VerifyFull e orçamento do pool validados; connection string omitida.");

            if (!arguments.ConnectReadOnly)
            {
                Console.WriteLine("Modo de validação local: nenhuma conexão de rede foi aberta.");
                return 0;
            }

            // A leitura remota permanece explícita e só consulta metadados dentro de transação read-only.
            var report = await HostedDatabasePreflight.InspectReadOnlyAsync(
                connectionString!,
                arguments.Options);
            Console.WriteLine(
                $"PostgreSQL {report.PostgresVersion} (major {report.PostgresMajor}); servidor {report.ServerConnectionLimit} conexões; " +
                $"migrations aplicadas {report.AppliedMigrationCount}, pendentes {report.PendingMigrationCount}, " +
                $"desconhecidas {report.UnknownAppliedMigrationCount}; transação read-only {report.TransactionWasReadOnly}.");

            if (!report.IsReadyForDependentRelease)
            {
                Console.Error.WriteLine("Preflight incompleto: merge/deploy dependente deve permanecer bloqueado.");
                return 2;
            }

            Console.WriteLine("Preflight compatível; nenhum schema foi alterado.");
            return 0;
        }
        catch (Exception)
        {
            // O erro intencionalmente não inclui exceção, valores de configuração ou detalhes do endpoint.
            Console.Error.WriteLine("Preflight recusado ou inconclusivo; detalhes operacionais foram omitidos.");
            return 1;
        }
    }
}
