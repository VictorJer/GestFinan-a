using System.Data;
using Finora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Finora.DatabasePreflight;

/// <summary>Limites e identidade esperados, fornecidos pelo operador sem incluir credenciais.</summary>
public sealed record HostedDatabasePreflightOptions(
    string ExpectedHost,
    int ExpectedPort,
    string ExpectedDatabase,
    int ExpectedPostgresMajor,
    int PlanConnectionLimit,
    int ApplicationPoolBudget,
    int ReservedConnectionSlots);

/// <summary>Resumo sanitizado da leitura PostgreSQL; não contém host, usuário ou connection string.</summary>
public sealed record HostedDatabasePreflightReport(
    int PostgresMajor,
    string PostgresVersion,
    int ServerConnectionLimit,
    int AppliedMigrationCount,
    int PendingMigrationCount,
    int UnknownAppliedMigrationCount,
    bool TransactionWasReadOnly)
{
    /// <summary>Indica se major e histórico permitem avançar sem migration pendente ou desconhecida.</summary>
    public bool IsReadyForDependentRelease =>
        PendingMigrationCount == 0 && UnknownAppliedMigrationCount == 0 && TransactionWasReadOnly;
}

/// <summary>Valida configuração antes da rede e, somente por chamada explícita, inspeciona o destino em modo read-only.</summary>
public static class HostedDatabasePreflight
{
    private const string ConnectionVariable = "ConnectionStrings__Finora";

    /// <summary>Recusa destino, TLS ou orçamento divergente sem resolver DNS nem abrir conexão.</summary>
    public static NpgsqlConnectionStringBuilder ValidateConnectionString(
        string? connectionString,
        HostedDatabasePreflightOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateExpectedOptions(options);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} não foi fornecida por configuração protegida.");
        }

        NpgsqlConnectionStringBuilder settings;
        try
        {
            settings = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} não contém uma connection string Npgsql válida.");
        }

        var hosts = (settings.Host ?? string.Empty).Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (hosts.Length != 1 ||
            !string.Equals(hosts[0], options.ExpectedHost, StringComparison.OrdinalIgnoreCase) ||
            settings.Port != options.ExpectedPort ||
            !string.Equals(settings.Database, options.ExpectedDatabase, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "O host, a porta ou o database não correspondem ao destino esperado.");
        }

        if (settings.SslMode != SslMode.VerifyFull)
        {
            throw new InvalidOperationException(
                "A conexão exige SSL Mode VerifyFull e validação integral do certificado do host.");
        }

        if (settings.MaxPoolSize > options.ApplicationPoolBudget ||
            (long)options.ApplicationPoolBudget + options.ReservedConnectionSlots > options.PlanConnectionLimit)
        {
            throw new InvalidOperationException(
                "O pool da aplicação e as conexões reservadas excedem o orçamento informado do plano.");
        }

        return settings;
    }

    /// <summary>Consulta major, limite do servidor e migrations numa transação PostgreSQL explicitamente read-only.</summary>
    public static async Task<HostedDatabasePreflightReport> InspectReadOnlyAsync(
        string connectionString,
        HostedDatabasePreflightOptions options,
        CancellationToken cancellationToken = default)
    {
        var settings = ValidateConnectionString(connectionString, options);
        var builder = new DbContextOptionsBuilder<FinoraDbContext>();
        FinoraDbContextConfiguration.Configure(builder, settings.ConnectionString);

        // Abre a conexão somente depois que os dados secretos e o destino passaram pela validação em memória.
        await using var context = new FinoraDbContext(builder.Options);
        return await InspectReadOnlyContextAsync(context, options, cancellationToken);
    }

    // Compartilha a inspeção real com os testes PostgreSQL descartáveis sem expor uma rota que contorne a validação de destino.
    internal static async Task<HostedDatabasePreflightReport> InspectReadOnlyContextAsync(
        FinoraDbContext context,
        HostedDatabasePreflightOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(options);
        ValidateExpectedOptions(options);

        // Mantém metadados do servidor e histórico EF sob uma única transação explicitamente somente leitura.
        await context.Database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await context.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", cancellationToken);

        // Lê somente metadados do servidor e confirma que a sessão está protegida contra escrita.
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = """
            SELECT current_setting('server_version_num')::integer,
                   current_database(),
                   current_setting('max_connections')::integer,
                   current_setting('transaction_read_only') = 'on';
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("O destino não retornou os metadados esperados.");
        }

        var serverVersionNumber = reader.GetInt32(0);
        var postgresMajor = serverVersionNumber / 10_000;
        var postgresVersion = postgresMajor >= 10
            ? $"{postgresMajor}.{serverVersionNumber % 10_000}"
            : $"{postgresMajor}.{(serverVersionNumber / 100) % 100}.{serverVersionNumber % 100}";
        var actualDatabase = reader.GetString(1);
        var serverConnectionLimit = reader.GetInt32(2);
        var transactionWasReadOnly = reader.GetBoolean(3);
        await reader.DisposeAsync();

        if (!string.Equals(actualDatabase, options.ExpectedDatabase, StringComparison.Ordinal) ||
            postgresMajor != options.ExpectedPostgresMajor ||
            !transactionWasReadOnly)
        {
            throw new InvalidOperationException(
                "O database, o major PostgreSQL ou o modo somente leitura divergem do preflight aprovado.");
        }

        if ((long)options.ApplicationPoolBudget + options.ReservedConnectionSlots > serverConnectionLimit)
        {
            throw new InvalidOperationException(
                "O orçamento de conexões excede o limite observado no servidor PostgreSQL.");
        }

        // Confere o catálogo do schema padrão sem consultar a relação ausente nem disparar UndefinedTable.
        var migrations = context.Database.GetMigrations().ToArray();
        var knownMigrations = migrations.ToHashSet(StringComparer.Ordinal);
        await using var historyCommand = context.Database.GetDbConnection().CreateCommand();
        historyCommand.Transaction = transaction.GetDbTransaction();
        historyCommand.CommandText = "SELECT to_regclass('public.\"__EFMigrationsHistory\"') IS NOT NULL;";
        var historyExists = (bool)(await historyCommand.ExecuteScalarAsync(cancellationToken))!;

        // Sem histórico, nenhuma migration está aplicada e todas as migrations conhecidas continuam pendentes; não cria DDL.
        var appliedMigrations = historyExists
            ? (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray()
            : [];
        var pendingMigrations = historyExists
            ? (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray()
            : migrations;
        var unknownAppliedMigrations = appliedMigrations.Count(
            migration => !knownMigrations.Contains(migration));

        return new HostedDatabasePreflightReport(
            postgresMajor,
            postgresVersion,
            serverConnectionLimit,
            appliedMigrations.Length,
            pendingMigrations.Length,
            unknownAppliedMigrations,
            transactionWasReadOnly);
    }

    // Recusa limites incompletos antes de interpretar segredos ou permitir qualquer tentativa de conexão.
    private static void ValidateExpectedOptions(HostedDatabasePreflightOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ExpectedHost) || options.ExpectedHost.Contains(',') ||
            options.ExpectedHost.Any(char.IsWhiteSpace) ||
            options.ExpectedPort is < 1 or > 65_535 ||
            string.IsNullOrWhiteSpace(options.ExpectedDatabase) ||
            options.ExpectedPostgresMajor < 1 ||
            options.PlanConnectionLimit < 1 ||
            options.ApplicationPoolBudget < 1 ||
            options.ReservedConnectionSlots < 0)
        {
            throw new InvalidOperationException("Os valores esperados do preflight estão ausentes ou inválidos.");
        }

        if ((long)options.ApplicationPoolBudget + options.ReservedConnectionSlots > options.PlanConnectionLimit)
        {
            throw new InvalidOperationException(
                "O orçamento da aplicação e as conexões reservadas excedem o limite informado do plano.");
        }
    }
}
