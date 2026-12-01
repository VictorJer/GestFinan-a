using Finora.DatabasePreflight;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

// Exercita o estado do histórico em PostgreSQL local descartável, sem Neon nem credenciais de runtime.
[DoNotParallelize]
[TestClass]
public sealed class PostgreSqlHostedDatabasePreflightTests
{
    // Um schema sem tabela de histórico deve ser interpretado como zero aplicadas e todas conhecidas pendentes.
    [TestMethod]
    public async Task MissingHistoryTableReturnsAllMigrationsPendingWithoutCreatingHistory()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        var migrationCount = fixture.Context.Database.GetMigrations().Count();

        var report = await HostedDatabasePreflight.InspectReadOnlyContextAsync(
            fixture.Context,
            CreateOptions());

        Assert.AreEqual(0, report.AppliedMigrationCount);
        Assert.AreEqual(migrationCount, report.PendingMigrationCount);
        Assert.AreEqual(0, report.UnknownAppliedMigrationCount);
        Assert.AreEqual(18, report.PostgresMajor);
        StringAssert.StartsWith(report.PostgresVersion, "18.");
        Assert.IsTrue(report.TransactionWasReadOnly);
        Assert.IsFalse(await HistoryTableExistsAsync(fixture.Context));
    }

    // Um histórico existente mantém separadas as migrations conhecidas aplicadas, pendentes e IDs desconhecidos.
    [TestMethod]
    public async Task ExistingHistoryPreservesAppliedPendingAndUnknownMigrationCounts()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        var migrations = fixture.Context.Database.GetMigrations().ToArray();
        Assert.IsTrue(migrations.Length > 1, "A fixture deve conter uma cadeia de migrations real.");

        // Cria somente o formato da tabela no banco descartável para preparar o cenário, sem executar uma migration.
        await fixture.Context.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE public."__EFMigrationsHistory" (
                "MigrationId" character varying(150) NOT NULL PRIMARY KEY,
                "ProductVersion" character varying(32) NOT NULL
            );
            """);
        const string unknownMigration = "99991231235959_UnknownExternalMigration";
        await fixture.Context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ({migrations[0]}, '10.0.15'), ({unknownMigration}, '10.0.15');
            """);

        var report = await HostedDatabasePreflight.InspectReadOnlyContextAsync(
            fixture.Context,
            CreateOptions());

        Assert.AreEqual(2, report.AppliedMigrationCount);
        Assert.AreEqual(migrations.Length - 1, report.PendingMigrationCount);
        Assert.AreEqual(1, report.UnknownAppliedMigrationCount);
        Assert.AreEqual(18, report.PostgresMajor);
        StringAssert.StartsWith(report.PostgresVersion, "18.");
        Assert.IsTrue(report.TransactionWasReadOnly);
        Assert.IsTrue(await HistoryTableExistsAsync(fixture.Context));
    }

    // Deriva os limites do host de teste já allowlisted; esse contexto não é usado no preflight operacional remoto.
    private static HostedDatabasePreflightOptions CreateOptions()
    {
        var settings = DisposablePostgresTestConfiguration.ReadRequired();
        var host = settings.Host ?? throw new InvalidOperationException("O host loopback validado está ausente.");
        var database = settings.Database ?? throw new InvalidOperationException("O database allowlisted está ausente.");
        return new HostedDatabasePreflightOptions(
            host,
            settings.Port,
            database,
            18,
            100,
            20,
            5);
    }

    // Verifica por catálogo que a inspeção não criou a tabela ausente nem removeu a existente.
    private static async Task<bool> HistoryTableExistsAsync(Finora.Infrastructure.Persistence.FinoraDbContext context)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT to_regclass('public.\"__EFMigrationsHistory\"') IS NOT NULL;";
        return (bool)(await command.ExecuteScalarAsync())!;
    }
}
