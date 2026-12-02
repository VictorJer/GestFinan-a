using Finora.Application.FinancialData;
using Finora.Application.Pluggy;
using Finora.Domain.FinancialData;
using Finora.Domain.Transactions;
using Finora.Infrastructure.Identity;
using Finora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Finora.Api.Tests;

// Confirma proveniência por campo no commit da promoção e usa apenas PostgreSQL descartável com contas sintéticas.
[DoNotParallelize]
[TestClass]
public sealed class PostgreSqlCardLimitPromotionTests
{
    private const string MigrationId = "20261202045901_AddCardLimitObservationProvenance";
    private static readonly Guid UserId = Guid.Parse("af201398-1761-4758-8991-672c40a2162d");
    private static readonly Guid ConnectionId = Guid.Parse("2aa91915-9601-4c7a-887a-69a31c0b760f");
    private static readonly DateOnly RequestedDateFrom = new(2025, 12, 2);
    private static readonly DateOnly ReferenceDate = new(2026, 12, 2);
    private static readonly DateTimeOffset StartedAtUtc = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FirstFinishedAtUtc = StartedAtUtc.AddMinutes(1);
    private static readonly DateTimeOffset SecondFinishedAtUtc = StartedAtUtc.AddMinutes(2);

    // Omissões preservam procedência por campo mesmo quando moeda/valor se repetem ou a conta muda de moeda.
    [TestMethod]
    public async Task PartialAndRepeatedPromotionsPreserveIndependentObservationMetadata()
    {
        await using var fixture = await CreateMigratedDatabaseAsync();
        var connection = Connection("synthetic-item");

        await PromoteAsync(connection, Snapshot(
            Account("synthetic-card", "BRL", total: 100m, available: 50m),
            Account("card-without-limits", "JPY", total: null, available: null)),
            StartedAtUtc, FirstFinishedAtUtc);

        var initiallyStored = await ReadCardsAsync();
        var initialCard = initiallyStored.Single(card => card.ExternalId == "synthetic-card");
        var initialObservationId = AssertValidSharedObservation(initialCard);
        Assert.AreEqual(100m, initialCard.TotalCreditLimit);
        Assert.AreEqual(50m, initialCard.AvailableCreditLimit);
        Assert.AreEqual("BRL", initialCard.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("BRL", initialCard.AvailableCreditLimitCurrencyCode);
        Assert.AreEqual(FirstFinishedAtUtc, initialCard.TotalCreditLimitConfirmedAtUtc);
        Assert.AreEqual(FirstFinishedAtUtc, initialCard.AvailableCreditLimitConfirmedAtUtc);
        var emptyCard = initiallyStored.Single(card => card.ExternalId == "card-without-limits");
        AssertNoObservation(emptyCard);

        // Só o total chega após mudança BRL→USD; o disponível continua ligado ao fato BRL anterior.
        await PromoteAsync(connection, Snapshot(
            Account("synthetic-card", "USD", total: 100m, available: null)),
            FirstFinishedAtUtc, SecondFinishedAtUtc);
        var afterCurrencyChange = (await ReadCardsAsync()).Single(card => card.ExternalId == "synthetic-card");
        Assert.AreEqual("USD", afterCurrencyChange.CurrencyCode);
        Assert.AreEqual("USD", afterCurrencyChange.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("BRL", afterCurrencyChange.AvailableCreditLimitCurrencyCode);
        Assert.AreEqual(SecondFinishedAtUtc, afterCurrencyChange.TotalCreditLimitConfirmedAtUtc);
        Assert.AreEqual(FirstFinishedAtUtc, afterCurrencyChange.AvailableCreditLimitConfirmedAtUtc);
        Assert.AreNotEqual(initialObservationId, afterCurrencyChange.TotalCreditLimitObservationId);
        Assert.AreEqual(initialObservationId, afterCurrencyChange.AvailableCreditLimitObservationId);
        var changedObservationId = afterCurrencyChange.TotalCreditLimitObservationId;

        // Mesmo valor, moeda e horário ainda representam nova coleta e invalidam a confirmação conjunta.
        await PromoteAsync(connection, Snapshot(
            Account("synthetic-card", "USD", total: 100m, available: null)),
            SecondFinishedAtUtc, SecondFinishedAtUtc);
        var afterIdenticalRepeat = (await ReadCardsAsync()).Single(card => card.ExternalId == "synthetic-card");
        Assert.AreEqual(100m, afterIdenticalRepeat.TotalCreditLimit);
        Assert.AreEqual("USD", afterIdenticalRepeat.TotalCreditLimitCurrencyCode);
        Assert.AreEqual(SecondFinishedAtUtc, afterIdenticalRepeat.TotalCreditLimitConfirmedAtUtc);
        Assert.AreNotEqual(changedObservationId, afterIdenticalRepeat.TotalCreditLimitObservationId);
        Assert.AreEqual(initialObservationId, afterIdenticalRepeat.AvailableCreditLimitObservationId);

        // Omissão de ambos mantém valor/moeda/data/identidade antigos, sem rotular nenhum limite como EUR.
        await PromoteAsync(connection, Snapshot(
            Account("synthetic-card", "EUR", total: null, available: null)),
            SecondFinishedAtUtc, SecondFinishedAtUtc.AddMinutes(1));
        var afterOmission = (await ReadCardsAsync()).Single(card => card.ExternalId == "synthetic-card");
        Assert.AreEqual("EUR", afterOmission.CurrencyCode);
        Assert.AreEqual(100m, afterOmission.TotalCreditLimit);
        Assert.AreEqual(50m, afterOmission.AvailableCreditLimit);
        Assert.AreEqual("USD", afterOmission.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("BRL", afterOmission.AvailableCreditLimitCurrencyCode);
        Assert.AreEqual(afterIdenticalRepeat.TotalCreditLimitObservationId, afterOmission.TotalCreditLimitObservationId);
        Assert.AreEqual(initialObservationId, afterOmission.AvailableCreditLimitObservationId);
        Assert.AreEqual(afterIdenticalRepeat.TotalCreditLimitConfirmedAtUtc, afterOmission.TotalCreditLimitConfirmedAtUtc);
        Assert.AreEqual(FirstFinishedAtUtc, afterOmission.AvailableCreditLimitConfirmedAtUtc);
    }

    // Valores zero, negativos e disponível superior ao total são persistidos sem correção ou descarte.
    [TestMethod]
    public async Task PromotionPersistsZeroNegativeAndNonOrderedLimits()
    {
        await using var fixture = await CreateMigratedDatabaseAsync();
        var connection = Connection("synthetic-item");

        await PromoteAsync(connection, Snapshot(Account("synthetic-card", "JPY", total: 0m, available: 0m)),
            StartedAtUtc, FirstFinishedAtUtc);
        var zeroCard = (await ReadCardsAsync()).Single();
        Assert.AreEqual(0m, zeroCard.TotalCreditLimit);
        Assert.AreEqual(0m, zeroCard.AvailableCreditLimit);

        await PromoteAsync(connection, Snapshot(
            Account("synthetic-card", "USD", total: -10.1234m, available: -1.0001m)),
            FirstFinishedAtUtc, SecondFinishedAtUtc);
        var negativeCard = (await ReadCardsAsync()).Single();
        Assert.AreEqual(-10.1234m, negativeCard.TotalCreditLimit);
        Assert.AreEqual(-1.0001m, negativeCard.AvailableCreditLimit);
        Assert.AreEqual("USD", negativeCard.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("USD", negativeCard.AvailableCreditLimitCurrencyCode);
        AssertValidSharedObservation(negativeCard);

        await PromoteAsync(connection, Snapshot(
            Account("synthetic-card", "EUR", total: 10m, available: 12m)),
            SecondFinishedAtUtc, SecondFinishedAtUtc.AddMinutes(1));
        var nonOrderedCard = (await ReadCardsAsync()).Single();
        Assert.AreEqual(10m, nonOrderedCard.TotalCreditLimit);
        Assert.AreEqual(12m, nonOrderedCard.AvailableCreditLimit);
        AssertValidSharedObservation(nonOrderedCard);
    }

    // Falha após gravações EF reverte metadados, valores, movimento e sucesso anterior no mesmo commit.
    [TestMethod]
    public async Task FailedCommitRollsBackLimitProvenanceAndLeavesAnnotationsAndLastSuccessUntouched()
    {
        await using var fixture = await CreateMigratedDatabaseAsync();
        var connection = Connection("synthetic-item");
        var originalSnapshot = SnapshotWithTransactions(
            Account("synthetic-card", "BRL", total: 100m, available: 40m),
            Transaction("synthetic-transaction", 5m));
        await PromoteAsync(connection, originalSnapshot, StartedAtUtc, FirstFinishedAtUtc);

        Guid originalObservationId;
        Guid transactionId;
        await using (var seed = CreateContext())
        {
            var card = await seed.Set<CardAccount>().SingleAsync();
            originalObservationId = AssertValidSharedObservation(card);
            var transaction = await seed.Set<FinancialTransaction>().SingleAsync();
            transactionId = transaction.Id;
            seed.Set<TransactionAnnotation>().Add(TransactionAnnotation.Create(
                transactionId, UserId, null, null, "nota sintética preservada", FirstFinishedAtUtc));
            await seed.SaveChangesAsync();
        }

        var failedSnapshot = SnapshotWithTransactions(
            Account("synthetic-card", "USD", total: 999m, available: null),
            Transaction("synthetic-transaction", 999m));
        await using (var failingContext = CreateContext(new FailBeforePhysicalCommitInterceptor()))
        {
            var failed = await new FinancialTransactionImportPromoter(failingContext).PromoteAsync(
                connection, failedSnapshot, ReferenceDate, FirstFinishedAtUtc, SecondFinishedAtUtc,
                CancellationToken.None);
            Assert.IsFalse(failed.Succeeded);
            Assert.AreEqual(TransactionImportFailureCode.CommitUncertain, failed.FailureCode);
        }

        await using var verification = CreateContext();
        var cardAfterRollback = await verification.Set<CardAccount>().SingleAsync();
        Assert.AreEqual(100m, cardAfterRollback.TotalCreditLimit);
        Assert.AreEqual(40m, cardAfterRollback.AvailableCreditLimit);
        Assert.AreEqual("BRL", cardAfterRollback.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("BRL", cardAfterRollback.AvailableCreditLimitCurrencyCode);
        Assert.AreEqual(originalObservationId, cardAfterRollback.TotalCreditLimitObservationId);
        Assert.AreEqual(originalObservationId, cardAfterRollback.AvailableCreditLimitObservationId);
        Assert.AreEqual(FirstFinishedAtUtc, await verification.Set<FinancialConnection>()
            .Select(value => value.LastSuccessfulImportAtUtc).SingleAsync());
        Assert.AreEqual(5m, await verification.Set<FinancialTransaction>().Where(value => value.Id == transactionId)
            .Select(value => value.Amount).SingleAsync());
        Assert.AreEqual("nota sintética preservada", await verification.Set<TransactionAnnotation>()
            .Select(value => value.Note).SingleAsync());
        Assert.AreEqual(1, await verification.Set<SyncRun>().CountAsync());
    }

    // Reconexão comprovada pelo mesmo ID opaco de cartão promove novos limites no mesmo commit do novo item.
    [TestMethod]
    public async Task VerifiedReconnectionPromotesLimitsWithoutReplacingCardIdentity()
    {
        await using var fixture = await CreateMigratedDatabaseAsync("synthetic-old-item");
        var originalConnection = Connection("synthetic-old-item");
        await PromoteAsync(originalConnection,
            Snapshot(Account("synthetic-card", "BRL", total: 100m, available: 80m)),
            StartedAtUtc, FirstFinishedAtUtc);
        var oldCard = (await ReadCardsAsync()).Single();
        var oldObservationId = AssertValidSharedObservation(oldCard);

        await using (var reconnectContext = CreateContext())
        {
            var result = await new FinancialTransactionImportPromoter(reconnectContext).PromoteReconnectionAsync(
                originalConnection,
                "synthetic-new-item",
                Snapshot(Account("synthetic-card", "USD", total: 90m, available: null)),
                ReferenceDate,
                FirstFinishedAtUtc,
                SecondFinishedAtUtc,
                CancellationToken.None);
            Assert.IsTrue(result.Succeeded);
        }

        await using var verification = CreateContext();
        var connection = await verification.Set<FinancialConnection>().SingleAsync();
        Assert.AreEqual("synthetic-new-item", connection.ExternalItemId);
        var identities = await verification.Set<FinancialConnectionItemIdentity>().ToArrayAsync();
        Assert.IsNotNull(identities.Single(identity => identity.ExternalItemId == "synthetic-old-item").RetiredAtUtc);
        Assert.IsNull(identities.Single(identity => identity.ExternalItemId == "synthetic-new-item").RetiredAtUtc);
        var card = await verification.Set<CardAccount>().SingleAsync();
        Assert.AreEqual(oldCard.Id, card.Id);
        Assert.AreEqual(90m, card.TotalCreditLimit);
        Assert.AreEqual(80m, card.AvailableCreditLimit);
        Assert.AreEqual("USD", card.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("BRL", card.AvailableCreditLimitCurrencyCode);
        Assert.AreNotEqual(oldObservationId, card.TotalCreditLimitObservationId);
        Assert.AreEqual(oldObservationId, card.AvailableCreditLimitObservationId);
    }

    // Duas coletas parciais não se combinam; outro cartão mantém um par antigo válido quando uma coleta omite ambos.
    [TestMethod]
    public async Task PartialCollectionsStayUnavailableWhileAnOmittedOldPairRemainsCalculable()
    {
        await using var fixture = await CreateMigratedDatabaseAsync();
        var connection = Connection("synthetic-item");
        await PromoteAsync(connection, Snapshot(
            Account("partial-card", "BRL", total: 100m, available: null),
            Account("old-pair-card", "BRL", total: 100m, available: 50m)),
            StartedAtUtc, FirstFinishedAtUtc);

        // A próxima coleta confirma somente o disponível no primeiro cartão e omite integralmente o par do segundo.
        await PromoteAsync(connection, Snapshot(
            Account("partial-card", "BRL", total: null, available: 70m),
            Account("old-pair-card", "BRL", total: null, available: null)),
            FirstFinishedAtUtc, SecondFinishedAtUtc);

        await using var readContext = CreateContext();
        var result = await new GetCurrentCardsHandler(new CurrentCardsReader(readContext)).Handle(
            new GetCurrentCardsQuery(UserId), CancellationToken.None);

        Assert.AreEqual(CurrentCardsQueryStatus.Found, result.Status);
        var cards = result.Cards!;
        var partialCard = cards.Single(card => card.Name == "partial-card");
        Assert.AreEqual(100m, partialCard.TotalCreditLimit);
        Assert.AreEqual(70m, partialCard.AvailableCreditLimit);
        Assert.AreEqual("BRL", partialCard.TotalCreditLimitCurrencyCode);
        Assert.AreEqual("BRL", partialCard.AvailableCreditLimitCurrencyCode);
        Assert.AreEqual(FirstFinishedAtUtc, partialCard.TotalCreditLimitConfirmedAtUtc);
        Assert.AreEqual(SecondFinishedAtUtc, partialCard.AvailableCreditLimitConfirmedAtUtc);
        Assert.IsNull(partialCard.CommittedLimitPercent);
        Assert.IsNull(partialCard.CommittedLimitPercentRange);
        Assert.IsNull(partialCard.CommittedLimitConfirmedAtUtc);

        var oldPairCard = cards.Single(card => card.Name == "old-pair-card");
        Assert.AreEqual("50.00", oldPairCard.CommittedLimitPercent);
        Assert.AreEqual("withinRange", oldPairCard.CommittedLimitPercentRange);
        Assert.AreEqual(FirstFinishedAtUtc, oldPairCard.CommittedLimitConfirmedAtUtc);
        Assert.AreEqual(FirstFinishedAtUtc, oldPairCard.TotalCreditLimitConfirmedAtUtc);
        Assert.AreEqual(FirstFinishedAtUtc, oldPairCard.AvailableCreditLimitConfirmedAtUtc);
    }

    // Prepara somente PostgreSQL allowlisted: cria identidade legacy e aplica as migrations até o novo schema.
    private static async Task<DisposablePostgresMigrationFixture> CreateMigratedDatabaseAsync(
        string externalItemId = "synthetic-item")
    {
        var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        fixture.Context.Users.Add(new ApplicationUser(UserId));
        await fixture.Context.SaveChangesAsync();
        fixture.Context.Set<FinancialConnection>().Add(FinancialConnection.Create(
            ConnectionId, UserId, "pluggy", externalItemId));
        await fixture.Context.SaveChangesAsync();
        await fixture.Context.Database.MigrateAsync(MigrationId);
        return fixture;
    }

    // A transação de promoção recebe uma projeção da conexão e somente dados criados pelas fixtures deste arquivo.
    private static async Task PromoteAsync(
        TransactionImportConnection connection,
        TransactionImportSnapshot snapshot,
        DateTimeOffset startedAtUtc,
        DateTimeOffset finishedAtUtc)
    {
        await using var context = CreateContext();
        var result = await new FinancialTransactionImportPromoter(context).PromoteAsync(
            connection, snapshot, ReferenceDate, startedAtUtc, finishedAtUtc, CancellationToken.None);
        Assert.IsTrue(result.Succeeded, result.FailureCode?.ToString());
    }

    // Cada leitura usa contexto novo para confirmar apenas estado efetivamente persistido no PostgreSQL de teste.
    private static async Task<CardAccount[]> ReadCardsAsync()
    {
        await using var context = CreateContext();
        return await context.Set<CardAccount>().AsNoTracking().OrderBy(card => card.ExternalId).ToArrayAsync();
    }

    // Monta snapshot completo de uma coleta, mantendo limites opcionais separados dos movimentos sintéticos.
    private static TransactionImportSnapshot Snapshot(params TransactionImportAccount[] accounts) =>
        new(
            accounts,
            [],
            RequestedDateFrom,
            PaginationCompleted: true,
            PagesRead: 1,
            ReceivedCount: 0);

    // Cenários de rollback também incluem movimentos sintéticos para provar que a promoção é toda atômica.
    private static TransactionImportSnapshot SnapshotWithTransactions(
        TransactionImportAccount account,
        params PluggyTransactionData[] transactions) =>
        new(
            [account],
            transactions,
            RequestedDateFrom,
            PaginationCompleted: true,
            PagesRead: 1,
            ReceivedCount: transactions.Length);

    // A conta fornece somente os limites e a moeda escolhidos pelo cenário, sem coerção financeira.
    private static TransactionImportAccount Account(string externalId, string currency, decimal? total, decimal? available) =>
        new(externalId, "CREDIT", "CREDIT_CARD", currency,
            Name: externalId, TotalCreditLimit: total, AvailableCreditLimit: available);

    // O movimento tem fatos sintéticos suficientes para a reconciliação normal do importador.
    private static PluggyTransactionData Transaction(string externalId, decimal amount) => new(
        externalId, "synthetic-card", "synthetic transaction", amount,
        "BRL", "2026-11-18", "DEBIT", "POSTED", "TARIFA");

    // A validação central confirma que dois limites recebidos na mesma promoção compartilham UUID não vazio.
    private static Guid AssertValidSharedObservation(CardAccount card)
    {
        Assert.IsNotNull(card.TotalCreditLimitObservationId);
        Assert.IsNotNull(card.AvailableCreditLimitObservationId);
        Assert.AreNotEqual(Guid.Empty, card.TotalCreditLimitObservationId!.Value);
        Assert.AreEqual(card.TotalCreditLimitObservationId, card.AvailableCreditLimitObservationId);
        return card.TotalCreditLimitObservationId.Value;
    }

    // Cartão sem limite recebido não recebe valor, moeda, horário nem identidade de coleta fictícios.
    private static void AssertNoObservation(CardAccount card)
    {
        Assert.IsNull(card.TotalCreditLimit);
        Assert.IsNull(card.AvailableCreditLimit);
        Assert.IsNull(card.TotalCreditLimitCurrencyCode);
        Assert.IsNull(card.AvailableCreditLimitCurrencyCode);
        Assert.IsNull(card.TotalCreditLimitConfirmedAtUtc);
        Assert.IsNull(card.AvailableCreditLimitConfirmedAtUtc);
        Assert.IsNull(card.TotalCreditLimitObservationId);
        Assert.IsNull(card.AvailableCreditLimitObservationId);
    }

    // Reutiliza a conexão com identidade persistida ativa exigida antes da promoção.
    private static TransactionImportConnection Connection(string externalItemId) =>
        new(ConnectionId, UserId, "pluggy", externalItemId, null);

    // Os contextos usam exclusivamente a variável de conexão validada pela fixture descartável.
    private static FinoraDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var settings = DisposablePostgresTestConfiguration.ReadRequired();
        var options = new DbContextOptionsBuilder<FinoraDbContext>();
        FinoraDbContextConfiguration.Configure(options, settings.ConnectionString);
        options.AddInterceptors(interceptors);
        return new FinoraDbContext(options.Options);
    }

    // Interrompe o commit físico para provar rollback de limites, movimentos, anotações e sucesso anterior.
    private sealed class FailBeforePhysicalCommitInterceptor : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            System.Data.Common.DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromException<InterceptionResult>(new InvalidOperationException("synthetic pre-commit failure"));
    }
}
