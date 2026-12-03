using System.Net;
using Finora.Domain.FinancialData;
using Finora.Infrastructure.Identity;
using Finora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Finora.Api.Tests;

// Valida upgrade/rollback e ausência de migration automática somente no PostgreSQL descartável autorizado.
[DoNotParallelize]
[TestClass]
public sealed class PostgreSqlCardLimitObservationMigrationTests
{
    private const string MigrationId = "20261202045901_AddCardLimitObservationProvenance";
    private static readonly Guid UserId = Guid.Parse("1bf4e427-0291-46b7-84ba-55e1d50efbca");
    private static readonly Guid ConnectionId = Guid.Parse("bb6f32e9-9576-4781-9d28-3f85fd9d4d0b");
    private static readonly Guid LegacyCardId = Guid.Parse("8d02c51c-9b4d-43e9-b7e7-a65fab64db49");
    private static readonly Guid EmptyCardId = Guid.Parse("8915346e-5600-4de4-b856-da88a8775399");
    private static readonly Guid TotalObservationId = Guid.Parse("41e83fde-b3ca-4375-95a4-9ee0065354a7");
    private static readonly Guid AvailableObservationId = Guid.Parse("681cad2a-1bec-416b-8ed7-7cf4abeb4630");
    private static readonly DateTimeOffset TotalConfirmedAtUtc = new(2026, 12, 2, 10, 15, 30, TimeSpan.Zero);
    private static readonly DateTimeOffset AvailableConfirmedAtUtc = new(2026, 12, 2, 10, 16, 45, TimeSpan.Zero);
    private const decimal LegacyTotalLimit = 123456789012345.6789m;
    private const decimal LegacyAvailableLimit = -12.3456m;

    // O upgrade não inventa proveniência; round-trip e rollback preservam os campos monetários preexistentes.
    [TestMethod]
    public async Task UpgradeAndRollbackPreserveLegacyLimitsAndIndependentProvenance()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        var context = fixture.Context;
        await context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedLegacyCardsAsync(context);

        await context.Database.MigrateAsync(MigrationId);
        context.ChangeTracker.Clear();

        CollectionAssert.AreEquivalent(
            new[]
            {
                "AvailableCreditLimit", "TotalCreditLimit", "AvailableCreditLimitConfirmedAtUtc",
                "AvailableCreditLimitCurrencyCode", "AvailableCreditLimitObservationId",
                "TotalCreditLimitConfirmedAtUtc", "TotalCreditLimitCurrencyCode", "TotalCreditLimitObservationId"
            },
            await ReadLimitColumnsAsync(context));
        var upgradedCards = await context.Set<CardAccount>().AsNoTracking().OrderBy(card => card.Id).ToArrayAsync();
        Assert.AreEqual(2, upgradedCards.Length);
        var legacyCard = upgradedCards.Single(card => card.Id == LegacyCardId);
        Assert.AreEqual(LegacyTotalLimit, legacyCard.TotalCreditLimit);
        Assert.AreEqual(LegacyAvailableLimit, legacyCard.AvailableCreditLimit);
        AssertUnknownProvenance(legacyCard);
        AssertUnknownProvenance(upgradedCards.Single(card => card.Id == EmptyCardId));

        // Escritas SQL parametrizadas exercitam a representação PostgreSQL sem antecipar setters de promoção.
        await SetIndependentProvenanceAsync(context);
        context.ChangeTracker.Clear();
        var roundTripped = await context.Set<CardAccount>().AsNoTracking().SingleAsync(card => card.Id == LegacyCardId);
        Assert.AreEqual("USD", roundTripped.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("EUR", roundTripped.AvailableCreditLimitCurrencyCode);
        Assert.AreEqual(TotalConfirmedAtUtc, roundTripped.TotalCreditLimitConfirmedAtUtc);
        Assert.AreEqual(AvailableConfirmedAtUtc, roundTripped.AvailableCreditLimitConfirmedAtUtc);
        Assert.AreEqual(TotalObservationId, roundTripped.TotalCreditLimitObservationId);
        Assert.AreEqual(AvailableObservationId, roundTripped.AvailableCreditLimitObservationId);

        // Down remove exclusivamente a proveniência nova e mantém os valores legados numeric(19,4).
        context.ChangeTracker.Clear();
        await context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        var remainingLimitColumns = await ReadLimitColumnsAsync(context);
        CollectionAssert.AreEquivalent(new[] { "AvailableCreditLimit", "TotalCreditLimit" }, remainingLimitColumns);
        var legacyLimitsAfterRollback = await ReadStoredLimitsAsync(context, LegacyCardId);
        Assert.AreEqual(LegacyTotalLimit, legacyLimitsAfterRollback.Total);
        Assert.AreEqual(LegacyAvailableLimit, legacyLimitsAfterRollback.Available);
        var emptyLimitsAfterRollback = await ReadStoredLimitsAsync(context, EmptyCardId);
        Assert.IsNull(emptyLimitsAfterRollback.Total);
        Assert.IsNull(emptyLimitsAfterRollback.Available);

        // Reaplicar a migration recria seis campos vazios, sem recuperar procedência apagada pelo downgrade.
        await context.Database.MigrateAsync(MigrationId);
        context.ChangeTracker.Clear();
        var reappliedLegacy = await context.Set<CardAccount>().AsNoTracking().SingleAsync(card => card.Id == LegacyCardId);
        Assert.AreEqual(LegacyTotalLimit, reappliedLegacy.TotalCreditLimit);
        Assert.AreEqual(LegacyAvailableLimit, reappliedLegacy.AvailableCreditLimit);
        AssertUnknownProvenance(reappliedLegacy);
        var reappliedEmpty = await context.Set<CardAccount>().AsNoTracking().SingleAsync(card => card.Id == EmptyCardId);
        Assert.IsNull(reappliedEmpty.TotalCreditLimit);
        Assert.IsNull(reappliedEmpty.AvailableCreditLimit);
        AssertUnknownProvenance(reappliedEmpty);
    }

    // Iniciar a API contra uma base no schema anterior não executa nem registra migrations no startup.
    [TestMethod]
    public async Task ApiStartupDoesNotApplyPendingCardLimitMigration()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        var migrationsBeforeStartup = (await fixture.Context.Database.GetAppliedMigrationsAsync()).ToArray();

        await using var factory = new AuthenticationApiFactory(
            AuthenticationAvailabilityTests.Configuration(fixture.Context.Database.GetConnectionString()));
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var migrationsAfterStartup = (await fixture.Context.Database.GetAppliedMigrationsAsync()).ToArray();
        CollectionAssert.AreEqual(migrationsBeforeStartup, migrationsAfterStartup);
        Assert.IsFalse(migrationsAfterStartup.Contains(MigrationId, StringComparer.Ordinal));
    }

    // As fixtures representam valor legado e cartão sem limites sem exigir colunas introduzidas pela nova migration.
    private static async Task SeedLegacyCardsAsync(FinoraDbContext context)
    {
        context.Users.Add(new ApplicationUser(UserId));
        context.Set<FinancialConnection>().Add(
            FinancialConnection.Create(ConnectionId, UserId, "pluggy", "card-limit-migration-item"));
        await context.SaveChangesAsync();

        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "CardAccount"
                ("Id", "UserId", "ConnectionId", "ExternalId", "CurrencyCode", "AvailableCreditLimit", "TotalCreditLimit")
            VALUES
                ({LegacyCardId}, {UserId}, {ConnectionId}, {"legacy-card-with-limits"}, {"BRL"}, {LegacyAvailableLimit}, {LegacyTotalLimit}),
                ({EmptyCardId}, {UserId}, {ConnectionId}, {"legacy-card-without-limits"}, {"JPY"}, NULL, NULL);
            """);
    }

    // O teste grava valores distintos por campo para verificar tipos sem atrelar procedência à moeda atual da conta.
    private static Task<int> SetIndependentProvenanceAsync(FinoraDbContext context) =>
        context.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "CardAccount"
            SET "TotalCreditLimitCurrencyCode" = {"USD"},
                "AvailableCreditLimitCurrencyCode" = {"EUR"},
                "TotalCreditLimitConfirmedAtUtc" = {TotalConfirmedAtUtc},
                "AvailableCreditLimitConfirmedAtUtc" = {AvailableConfirmedAtUtc},
                "TotalCreditLimitObservationId" = {TotalObservationId},
                "AvailableCreditLimitObservationId" = {AvailableObservationId}
            WHERE "Id" = {LegacyCardId};
            """);

    // Todos os campos são nulos após upgrade/rollback porque um limite legado não prova moeda, instante ou coleta.
    private static void AssertUnknownProvenance(CardAccount account)
    {
        Assert.IsNull(account.TotalCreditLimitCurrencyCode);
        Assert.IsNull(account.AvailableCreditLimitCurrencyCode);
        Assert.IsNull(account.TotalCreditLimitConfirmedAtUtc);
        Assert.IsNull(account.AvailableCreditLimitConfirmedAtUtc);
        Assert.IsNull(account.TotalCreditLimitObservationId);
        Assert.IsNull(account.AvailableCreditLimitObservationId);
    }

    // A consulta do catálogo permite conferir o schema predecessor sem materializar CardAccount com colunas ausentes.
    private static Task<string[]> ReadLimitColumnsAsync(FinoraDbContext context) => context.Database.SqlQueryRaw<string>("""
        SELECT column_name AS "Value"
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'CardAccount'
          AND column_name IN (
              'AvailableCreditLimit', 'TotalCreditLimit',
              'AvailableCreditLimitConfirmedAtUtc', 'AvailableCreditLimitCurrencyCode',
              'AvailableCreditLimitObservationId', 'TotalCreditLimitConfirmedAtUtc',
              'TotalCreditLimitCurrencyCode', 'TotalCreditLimitObservationId')
        ORDER BY column_name;
        """).ToArrayAsync();

    // A leitura ADO.NET mantém a conferência dos numeric(19,4) possível após remover os campos do modelo atual.
    private static async Task<(decimal? Available, decimal? Total)> ReadStoredLimitsAsync(
        FinoraDbContext context,
        Guid cardId)
    {
        await context.Database.OpenConnectionAsync();
        try
        {
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT \"AvailableCreditLimit\", \"TotalCreditLimit\" FROM \"CardAccount\" WHERE \"Id\" = @id";
            var idParameter = command.CreateParameter();
            idParameter.ParameterName = "id";
            idParameter.Value = cardId;
            command.Parameters.Add(idParameter);

            await using var reader = await command.ExecuteReaderAsync();
            Assert.IsTrue(await reader.ReadAsync());
            decimal? available = reader.IsDBNull(0) ? null : reader.GetDecimal(0);
            decimal? total = reader.IsDBNull(1) ? null : reader.GetDecimal(1);
            return (available, total);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
