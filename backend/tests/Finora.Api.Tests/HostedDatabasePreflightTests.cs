using Finora.DatabasePreflight;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

/// <summary>Testa as barreiras locais do preflight sem resolver hosts nem abrir conexões.</summary>
[TestClass]
public sealed class HostedDatabasePreflightTests
{
    private const string PasswordSentinel = "do-not-print-preflight-password";
    private static readonly HostedDatabasePreflightOptions Expected = new(
        "db.example.invalid",
        5432,
        "finora_hosted",
        18,
        40,
        20,
        5);

    // Mantém uma connection string sintética com TLS integral e orçamento explícito para todos os casos.
    private static string ConnectionString(
        string host = "db.example.invalid",
        int port = 5432,
        string database = "finora_hosted",
        string sslMode = "VerifyFull",
        int maxPoolSize = 20) =>
        $"Host={host};Port={port};Database={database};Username=synthetic;Password={PasswordSentinel};" +
        $"SSL Mode={sslMode};Maximum Pool Size={maxPoolSize}";

    // A ausência de conexão deve falhar antes de qualquer tentativa de DNS, socket ou acesso remoto.
    [TestMethod]
    public void MissingConnectionStringIsRejectedWithoutNetworkAccess()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => HostedDatabasePreflight.ValidateConnectionString(null, Expected));

        Assert.IsFalse(exception.Message.Contains(PasswordSentinel, StringComparison.Ordinal));
    }

    // Host ou database divergentes são comparados em memória e nunca chegam à abertura de conexão.
    [TestMethod]
    [DataRow("other.example.invalid", 5432, "finora_hosted")]
    [DataRow("db.example.invalid", 5432, "other_database")]
    [DataRow("db.example.invalid", 5433, "finora_hosted")]
    public void DivergentDestinationIsRejectedWithoutResolvingOrConnecting(
        string host,
        int port,
        string database)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => HostedDatabasePreflight.ValidateConnectionString(
                ConnectionString(host, port, database),
                Expected));

        Assert.IsFalse(exception.Message.Contains(PasswordSentinel, StringComparison.Ordinal));
        Assert.IsFalse(exception.Message.Contains(host, StringComparison.Ordinal));
    }

    // Uma connection string multi-host não identifica um único destino operacional verificável.
    [TestMethod]
    public void MultipleHostsAreRejectedBeforeNetworkAccess()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => HostedDatabasePreflight.ValidateConnectionString(
                ConnectionString("db.example.invalid,other.example.invalid"),
                Expected));

        Assert.IsFalse(exception.Message.Contains(PasswordSentinel, StringComparison.Ordinal));
    }

    // Certificado não verificado ou pool acima do orçamento não podem passar no preflight local.
    [TestMethod]
    [DataRow("Require", 20)]
    [DataRow("VerifyFull", 21)]
    public void InsecureTlsOrOversizedPoolIsRejected(
        string sslMode,
        int maxPoolSize)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => HostedDatabasePreflight.ValidateConnectionString(
                ConnectionString(
                    sslMode: sslMode,
                    maxPoolSize: maxPoolSize),
                Expected));

        Assert.IsFalse(exception.Message.Contains(PasswordSentinel, StringComparison.Ordinal));
    }

    // O orçamento declarado também precisa reservar capacidade do plano além do pool da aplicação.
    [TestMethod]
    public void PoolAndReservedSlotsCannotExceedPlanLimit()
    {
        var constrainedPlan = Expected with { PlanConnectionLimit = 24 };
        var exception = Assert.Throws<InvalidOperationException>(
            () => HostedDatabasePreflight.ValidateConnectionString(
                ConnectionString(),
                constrainedPlan));

        Assert.IsFalse(exception.Message.Contains(PasswordSentinel, StringComparison.Ordinal));
    }
}
