using System.Globalization;
using Npgsql;
using Finora.Application.FinancialData;
using Finora.Application.Pluggy;
using Finora.Domain.FinancialData;
using Finora.Domain.Transactions;
using Finora.Infrastructure.Identity;
using Finora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

// Confirma no PostgreSQL que o filtro de cartão não revela se um ID está ausente ou pertence a outro titular.
[DoNotParallelize]
[TestClass]
public sealed class PostgreSqlTransactionsQueryTests
{
    private static readonly Guid OwnerId = Guid.Parse("c8353882-a00c-4213-801b-23f0485b3b03");
    private static readonly Guid OtherUserId = Guid.Parse("e3c20710-0b4b-4703-9914-116aa29b5489");
    private static readonly Guid OwnerConnectionId = Guid.Parse("1c65e203-c4fe-4f53-9a63-f46d452eaac6");
    private static readonly Guid OtherConnectionId = Guid.Parse("8ed9514a-1561-451b-9c13-4ca4b7e2a0ef");
    private static readonly Guid OwnerCardId = Guid.Parse("f68a8842-4e67-458f-9868-d108a54136e7");
    private static readonly Guid OtherCardId = Guid.Parse("f9952da0-929b-4c48-ad02-38372f67c7ae");
    private static readonly Guid OwnerSecondConnectionId = Guid.Parse("488b33bd-c0d0-48b5-a4ba-d4258bf1ad45");
    private static readonly Guid OwnerSecondCardId = Guid.Parse("2612b61d-60c6-4b1e-a1ef-493e69c330ee");
    private static readonly Guid SameConnectionOtherCardId = Guid.Parse("766da44a-784a-46aa-9d9e-42c2ca826f31");
    private static readonly Guid OwnerCategoryId = Guid.Parse("8c620338-9ca8-41b6-9ac5-dc5e76501387");
    private static readonly Guid OwnerOtherCategoryId = Guid.Parse("29271f15-615d-4402-816d-4fb3393dbfca");
    private static readonly Guid OtherCategoryId = Guid.Parse("cf69c46f-aa4d-4336-9d75-d81e75d11a8e");
    private static readonly Guid UnknownPendingDateTransactionId = Guid.Parse("17e32e76-a258-46d4-b524-dfbce100551b");
    private static readonly Guid PendingTransactionId = Guid.Parse("563c4c7f-fd98-4148-9a59-d78e4967e315");
    private static readonly Guid OtherConnectionTransactionId = Guid.Parse("8738ab2b-1b38-4a9a-a0bb-489fab4628f9");
    private static readonly Guid OtherOwnerTransactionId = Guid.Parse("0fbec09e-843a-4415-a420-57a1d93d0301");
    private static readonly Guid TieLowTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000101");
    private static readonly Guid TieHighTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000102");
    private static readonly Guid FromBoundaryTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000103");
    private static readonly Guid ToExclusiveBoundaryTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000104");
    private static readonly Guid SameConnectionOtherCardTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000105");
    private static readonly Guid OtherCategoryTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000106");
    private static readonly Guid EffectiveTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000107");
    private static readonly Guid LiteralSearchDecoyTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000108");
    private static readonly Guid NullDateLowTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000109");
    private static readonly Guid NullDateHighTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000110");
    private static readonly Guid ExportSystemCategoryId = Guid.Parse("00000000-0000-0000-0000-000000000301");
    private static readonly Guid ExportSystemCategoryTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000302");
    private static readonly Guid ExportConcurrentTransactionId = Guid.Parse("00000000-0000-0000-0000-000000000999");
    private static readonly Guid DashboardUnknownNatureId = Guid.Parse("00000000-0000-0000-0000-000000000201");
    private static readonly Guid DashboardBillPaymentId = Guid.Parse("00000000-0000-0000-0000-000000000202");
    private static readonly Guid DashboardRefundId = Guid.Parse("00000000-0000-0000-0000-000000000203");
    private static readonly Guid DashboardFeeId = Guid.Parse("00000000-0000-0000-0000-000000000204");
    private static readonly Guid DashboardPendingFeeId = Guid.Parse("00000000-0000-0000-0000-000000000205");
    private static readonly Guid DashboardFutureInstallmentId = Guid.Parse("00000000-0000-0000-0000-000000000206");
    private static readonly Guid DashboardAdjustmentId = Guid.Parse("00000000-0000-0000-0000-000000000207");
    private static readonly Guid DashboardPurchaseId = Guid.Parse("00000000-0000-0000-0000-000000000208");
    private static readonly DateOnly ReferenceDate = new(2026, 11, 23);
    private static readonly DateTimeOffset PromotionStartedAtUtc = new(2026, 11, 23, 13, 0, 0, TimeSpan.Zero);

    // Cartão próprio é aceito; cartão alheio e ID inexistente retornam o mesmo estado sem filtro validado.
    [TestMethod]
    public async Task ForeignAndMissingCardFiltersAreIndistinguishable()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedTwoOwnersAsync(fixture.Context);

        var handler = new GetTransactionsQueryHandler(
            new SyncRunCurrentConnectionReader(fixture.Context),
            new TransactionCardOwnershipReader(fixture.Context),
            new TransactionMovementReader(fixture.Context));
        var owned = await handler.Handle(
            new GetTransactionsQuery(OwnerId, CardId: OwnerCardId.ToString("D")),
            CancellationToken.None);
        var foreign = await handler.Handle(
            new GetTransactionsQuery(OwnerId, CardId: OtherCardId.ToString("D")),
            CancellationToken.None);
        var missing = await handler.Handle(
            new GetTransactionsQuery(OwnerId, CardId: Guid.Parse("2dc9e58e-24f0-48d7-9403-ff0a833b4ac5").ToString("D")),
            CancellationToken.None);

        Assert.AreEqual(TransactionsQueryStatus.Ready, owned.Status);
        Assert.AreEqual(OwnerCardId, owned.Query?.CardId);
        Assert.AreEqual(TransactionsQueryStatus.CardNotFound, foreign.Status);
        Assert.AreEqual(foreign.Status, missing.Status);
        Assert.IsNull(foreign.Query);
        Assert.IsNull(missing.Query);
    }

    // A projeção preserva estados ambíguos e opcionais, limitando movimentos e anotações ao titular/conexão pedidos.
    [TestMethod]
    public async Task MovementReaderProjectsConservativeDetailsAndExcludesOtherOwnersAndConnections()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedMovementGraphAsync(fixture.Context);

        var reader = new TransactionMovementReader(fixture.Context);
        var result = await reader.ReadAsync(
            new ValidatedTransactionsQuery(OwnerId, OwnerConnectionId, null, null, null, null, null, null, 1, 25),
            CancellationToken.None);
        var movements = result.Items;

        Assert.AreEqual(2, movements.Count);
        CollectionAssert.AreEquivalent(
            new[] { UnknownPendingDateTransactionId, PendingTransactionId },
            movements.Select(movement => movement.Id).ToArray());

        // A ambiguidade de natureza e data permanece explícita junto à anotação pessoal já persistida.
        var ambiguous = movements.Single(movement => movement.Id == UnknownPendingDateTransactionId);
        Assert.AreEqual(OwnerCardId, ambiguous.CardId);
        Assert.AreEqual("movimento ambíguo sintético", ambiguous.Description);
        Assert.AreEqual(17.2500m, ambiguous.Amount);
        Assert.AreEqual("BRL", ambiguous.CurrencyCode);
        Assert.AreEqual("2026-99-99T00:00:00Z", ambiguous.OriginalDate);
        Assert.IsNull(ambiguous.TransactionDate);
        Assert.AreEqual(TransactionExclusionReason.InvalidDate, ambiguous.DateReason);
        Assert.AreEqual(TransactionNature.Unknown, ambiguous.Nature);
        Assert.AreEqual(TransactionExclusionReason.UnknownOperationType, ambiguous.NatureReason);
        Assert.AreEqual(TransactionSituation.Effective, ambiguous.Situation);
        Assert.AreEqual(OwnerCategoryId, ambiguous.CategoryId);
        Assert.AreEqual("nota pessoal do titular", ambiguous.Note);
        Assert.IsNull(ambiguous.InstallmentNumber);
        Assert.IsNull(ambiguous.TotalInstallments);

        // PENDING continua separado da natureza e não ganha categoria, anotação ou parcela por inferência.
        var pending = movements.Single(movement => movement.Id == PendingTransactionId);
        Assert.AreEqual(TransactionNature.Fee, pending.Nature);
        Assert.AreEqual(TransactionSituation.Pending, pending.Situation);
        Assert.AreEqual(TransactionExclusionReason.NotEffective, pending.SituationReason);
        Assert.AreEqual(new DateOnly(2026, 11, 20), pending.TransactionDate);
        Assert.IsNull(pending.InstallmentNumber);
        Assert.IsNull(pending.TotalInstallments);
        Assert.IsNull(pending.CategoryId);
        Assert.IsNull(pending.Note);
    }

    // Combina os filtros validados, trata curingas/escape como texto e ordena datas empatadas/nulas sem entrada SQL livre.
    [TestMethod]
    public async Task MovementReaderCombinesLiteralFiltersAndOrdersDatesDeterministically()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedFilterGraphAsync(fixture.Context);

        var reader = new TransactionMovementReader(fixture.Context);
        var intersection = await reader.ReadAsync(
            CreateValidatedQuery(
                cardId: OwnerCardId,
                categoryId: OwnerCategoryId,
                situation: TransactionSituation.Pending,
                from: "2026-11-19",
                toExclusive: "2026-11-21",
                search: "compra 50%_ \\abc"),
            CancellationToken.None);
        CollectionAssert.AreEqual(
            new[] { TieHighTransactionId, TieLowTransactionId, FromBoundaryTransactionId },
            intersection.Items.Select(movement => movement.Id).ToArray());
        Assert.AreEqual(3, intersection.FilteredCount);

        // Sem data, dias conhecidos vêm primeiro; empates e datas nulas usam ID interno decrescente.
        var ordered = await reader.ReadAsync(
            CreateValidatedQuery(cardId: OwnerCardId),
            CancellationToken.None);
        CollectionAssert.AreEqual(
            new[]
            {
                ToExclusiveBoundaryTransactionId,
                LiteralSearchDecoyTransactionId,
                EffectiveTransactionId,
                OtherCategoryTransactionId,
                TieHighTransactionId,
                TieLowTransactionId,
                FromBoundaryTransactionId,
                NullDateHighTransactionId,
                NullDateLowTransactionId
            },
            ordered.Items.Select(movement => movement.Id).ToArray());
    }

    // A exportação enumera mais de uma página sem repetição, com desempate por ID e datas nulas ao final.
    [TestMethod]
    public async Task ExportReaderStreamsFullOwnedSetInStableOrderWithoutLeakingOtherOwners()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedMovementGraphAsync(fixture.Context);

        // IDs crescentes compartilham a mesma data para provar ordenação determinística e leitura acima de 100 linhas.
        var additionalMovements = Enumerable.Range(1, 105).Select(index => CreateMovement(
            Guid.Parse($"00000000-0000-0000-0000-{index:D12}"),
            OwnerId,
            OwnerCardId,
            "owner-movement-card",
            $"export-incremental-{index:D3}",
            $"movimento incremental {index:D3}",
            "2026-11-20",
            "POSTED",
            "TARIFA"));
        fixture.Context.Set<FinancialTransaction>().AddRange(additionalMovements);
        await fixture.Context.SaveChangesAsync();

        var rows = await ReadExportRowsAsync(
            new TransactionExportReader(fixture.Context).ReadAsync(
                new ValidatedTransactionExportQuery(
                    OwnerId, OwnerConnectionId, null, null, null, null, null, null),
                CancellationToken.None),
            CancellationToken.None);

        Assert.AreEqual(107, rows.Count);
        Assert.AreEqual(rows.Count, rows.Select(row => row.Description).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual("tarifa pendente sintética", rows[0].Description);
        CollectionAssert.AreEqual(
            Enumerable.Range(1, 105).Reverse()
                .Select(index => $"movimento incremental {index:D3}").ToArray(),
            rows.Skip(1).Take(105).Select(row => row.Description).ToArray());
        Assert.AreEqual("movimento ambíguo sintético", rows[rows.Count - 1].Description);

        // A categoria própria e a observação são mantidas; movimento de outro titular/conexão não entra na projeção.
        var annotated = rows.Single(row => row.Description == "movimento ambíguo sintético");
        Assert.AreEqual("Categoria própria", annotated.CategoryName);
        Assert.AreEqual("nota pessoal do titular", annotated.Note);
        Assert.IsFalse(rows.Any(row => row.Description is "movimento de outro titular" or "movimento de outra conexão"));
    }

    // O leitor combina filtros do contrato, resolve nomes próprios/de sistema e mantém categoria alheia indistinguível.
    [TestMethod]
    public async Task ExportReaderAppliesCombinedFiltersAndOnlyProjectsPermittedCategoryNames()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedFilterGraphAsync(fixture.Context);

        var reader = new TransactionExportReader(fixture.Context);
        var combined = new ValidatedTransactionExportQuery(
            OwnerId,
            OwnerConnectionId,
            OwnerCardId,
            OwnerCategoryId,
            TransactionSituation.Pending,
            new DateOnly(2026, 11, 19),
            new DateOnly(2026, 11, 21),
            "compra 50%_ \\abc");
        var filteredRows = await ReadExportRowsAsync(
            reader.ReadAsync(combined, CancellationToken.None),
            CancellationToken.None);

        Assert.AreEqual(3, filteredRows.Count);
        Assert.IsTrue(filteredRows.All(row => row.Description == "Compra 50%_ \\AbC movimento sintético"));
        Assert.IsTrue(filteredRows.All(row => row.CategoryName == "Categoria filtrada"));

        // Uma categoria de sistema usa somente escopo vazio e ainda pode nomear a anotação própria do titular.
        fixture.Context.Set<Category>().Add(Category.Create(
            ExportSystemCategoryId,
            userId: null,
            isSystem: true,
            "Categoria do sistema",
            "categoria-do-sistema"));
        fixture.Context.Set<FinancialTransaction>().Add(CreateMovement(
            ExportSystemCategoryTransactionId,
            OwnerId,
            OwnerCardId,
            "owner-filter-card",
            "export-system-category",
            "movimento de categoria de sistema",
            "2026-11-22",
            "POSTED",
            "TARIFA"));
        await fixture.Context.SaveChangesAsync();
        fixture.Context.Set<TransactionAnnotation>().Add(TransactionAnnotation.Create(
            ExportSystemCategoryTransactionId,
            OwnerId,
            ExportSystemCategoryId,
            Guid.Empty,
            "observação permitida",
            new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero)));
        await fixture.Context.SaveChangesAsync();

        var allOwnedCardRows = await ReadExportRowsAsync(
            reader.ReadAsync(
                new ValidatedTransactionExportQuery(
                    OwnerId, OwnerConnectionId, OwnerCardId, null, null, null, null, null),
                CancellationToken.None),
            CancellationToken.None);
        var systemCategoryRow = allOwnedCardRows.Single(row => row.Description == "movimento de categoria de sistema");
        Assert.AreEqual("Categoria do sistema", systemCategoryRow.CategoryName);
        Assert.AreEqual("observação permitida", systemCategoryRow.Note);

        // O filtro pela categoria de outro titular não revela nome nem movimentos associados a terceiros.
        var foreignCategoryRows = await ReadExportRowsAsync(
            reader.ReadAsync(
                new ValidatedTransactionExportQuery(
                    OwnerId, OwnerConnectionId, OwnerCardId, OtherCategoryId, null, null, null, null),
                CancellationToken.None),
            CancellationToken.None);
        Assert.AreEqual(0, foreignCategoryRows.Count);
    }

    // Uma escrita confirmada após o primeiro yield não altera o snapshot exportado e a seleção coincide com a lista.
    [TestMethod]
    public async Task ExportReaderKeepsSnapshotStableDuringConcurrentInsertAndMatchesListPages()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedFilterGraphAsync(fixture.Context);

        fixture.Context.Set<FinancialTransaction>().AddRange(Enumerable.Range(1, 105).Select(index => CreateMovement(
            Guid.Parse($"00000000-0000-0000-0000-{index + 1000:D12}"),
            OwnerId,
            OwnerCardId,
            "owner-filter-card",
            $"export-concurrent-seed-{index:D3}",
            $"movimento concorrência {index:D3}",
            "2026-11-20",
            "POSTED",
            "TARIFA")));
        await fixture.Context.SaveChangesAsync();

        var criteria = new ValidatedTransactionExportQuery(
            OwnerId, OwnerConnectionId, null, null, null, null, null, null);
        var exportRows = new List<TransactionExportMovement>();
        var enumerator = new TransactionExportReader(fixture.Context)
            .ReadAsync(criteria, CancellationToken.None)
            .GetAsyncEnumerator();
        try
        {
            Assert.IsTrue(await enumerator.MoveNextAsync());
            exportRows.Add(enumerator.Current);

            // As duas páginas da lista veem o mesmo estado estável antes da escrita concorrente.
            await using var listContext = CreateContext();
            var listHandler = new GetTransactionsQueryHandler(
                new SyncRunCurrentConnectionReader(listContext),
                new TransactionCardOwnershipReader(listContext),
                new TransactionMovementReader(listContext));
            var firstPage = await listHandler.Handle(
                new GetTransactionsQuery(OwnerId, Page: "1", PageSize: "100"),
                CancellationToken.None);
            var secondPage = await listHandler.Handle(
                new GetTransactionsQuery(OwnerId, Page: "2", PageSize: "100"),
                CancellationToken.None);
            Assert.AreEqual(115, firstPage.Page?.FilteredCount);
            Assert.AreEqual(115, secondPage.Page?.FilteredCount);
            var listDescriptions = firstPage.Page!.Items.Select(item => item.Description)
                .Concat(secondPage.Page!.Items.Select(item => item.Description))
                .ToArray();

            // Um contexto independente confirma uma inserção enquanto o cursor/snapshot de exportação continua aberto.
            await using (var concurrentContext = CreateContext())
            {
                concurrentContext.Set<FinancialTransaction>().Add(CreateMovement(
                    ExportConcurrentTransactionId,
                    OwnerId,
                    OwnerCardId,
                    "owner-filter-card",
                    "export-concurrent-insert",
                    "movimento concorrente após snapshot",
                    "2026-11-20",
                    "POSTED",
                    "TARIFA"));
                await concurrentContext.SaveChangesAsync();
            }

            while (await enumerator.MoveNextAsync())
            {
                exportRows.Add(enumerator.Current);
            }

            Assert.AreEqual(115, exportRows.Count);
            CollectionAssert.AreEqual(listDescriptions, exportRows.Select(row => row.Description).ToArray());
            Assert.IsFalse(exportRows.Any(row => row.Description == "movimento concorrente após snapshot"));
        }
        finally
        {
            await enumerator.DisposeAsync();
        }

        // Exportação é somente leitura de snapshots e não cria qualquer execução de sincronização.
        Assert.AreEqual(0, await fixture.Context.Set<SyncRun>().CountAsync());
    }

    // Cancelamento após uma linha interrompe a enumeração com exceção, não como fim normal de arquivo completo.
    [TestMethod]
    public async Task ExportReaderPropagatesMidStreamCancellationAndReleasesSnapshot()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedMovementGraphAsync(fixture.Context);
        using var cancellation = new CancellationTokenSource();
        var enumerator = new TransactionExportReader(fixture.Context)
            .ReadAsync(
                new ValidatedTransactionExportQuery(
                    OwnerId, OwnerConnectionId, null, null, null, null, null, null),
                cancellation.Token)
            .GetAsyncEnumerator();
        var partialRows = new List<TransactionExportMovement>();

        try
        {
            Assert.IsTrue(await enumerator.MoveNextAsync());
            partialRows.Add(enumerator.Current);
            cancellation.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            {
                // O consumidor recebe cancelamento em vez de um false que significaria EOF bem-sucedido.
                var completed = await enumerator.MoveNextAsync();
                Assert.IsFalse(completed);
            });
        }
        finally
        {
            await enumerator.DisposeAsync();
        }

        Assert.AreEqual(1, partialRows.Count);
        Assert.AreEqual(System.Data.ConnectionState.Closed, fixture.Context.Database.GetDbConnection().State);
        Assert.AreEqual(0, await fixture.Context.Set<SyncRun>().CountAsync());
    }

    // Falha ao abrir a persistência ocorre antes da primeira linha e não pode ser confundida com seleção vazia.
    [TestMethod]
    public async Task ExportReaderFailsBeforeYieldWhenPostgreSqlIsUnavailable()
    {
        var optionsBuilder = new DbContextOptionsBuilder<FinoraDbContext>();
        FinoraDbContextConfiguration.Configure(
            optionsBuilder,
            "Host=127.0.0.1;Port=1;Database=finora_integration_test;Username=finora_test;Password=synthetic;Timeout=1;Pooling=false");
        await using var context = new FinoraDbContext(optionsBuilder.Options);
        var enumerator = new TransactionExportReader(context)
            .ReadAsync(
                new ValidatedTransactionExportQuery(
                    OwnerId, OwnerConnectionId, null, null, null, null, null, null),
                CancellationToken.None)
            .GetAsyncEnumerator();

        try
        {
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                // Nenhuma linha é produzida antes que a conexão e o snapshot estejam disponíveis.
                var hasRow = await enumerator.MoveNextAsync();
                Assert.IsFalse(hasRow);
            });
            Assert.IsInstanceOfType<NpgsqlException>(failure.InnerException);
        }
        finally
        {
            await enumerator.DisposeAsync();
        }

        Assert.AreEqual(System.Data.ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    // Categoria de outro titular e ID inexistente produzem o mesmo conjunto vazio no filtro persistido.
    [TestMethod]
    public async Task ForeignAndMissingCategoryFiltersReturnTheSameEmptyUniverse()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedFilterGraphAsync(fixture.Context);

        var reader = new TransactionMovementReader(fixture.Context);
        var owned = await reader.ReadAsync(
            CreateValidatedQuery(cardId: OwnerCardId, categoryId: OwnerCategoryId),
            CancellationToken.None);
        var foreign = await reader.ReadAsync(
            CreateValidatedQuery(cardId: OwnerCardId, categoryId: OtherCategoryId),
            CancellationToken.None);
        var missing = await reader.ReadAsync(
            CreateValidatedQuery(
                cardId: OwnerCardId,
                categoryId: Guid.Parse("4b9ffb6c-6467-490e-82ce-c4670c5b3b91")),
            CancellationToken.None);

        Assert.AreEqual(8, owned.FilteredCount);
        Assert.AreEqual(0, foreign.FilteredCount);
        Assert.AreEqual(foreign.FilteredCount, missing.FilteredCount);
        Assert.AreEqual(0, foreign.Items.Count);
        Assert.AreEqual(0, missing.Items.Count);
    }

    // O dashboard e a lista usam o mesmo predicado para filtros combinados e categorias alheias/inexistentes.
    [TestMethod]
    public async Task DashboardFilteredCountMatchesListForCombinedAndUnownedCategoryFilters()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedFilterGraphAsync(fixture.Context);

        var listReader = new TransactionMovementReader(fixture.Context);
        var combined = CreateValidatedQuery(
            cardId: OwnerCardId,
            categoryId: OwnerCategoryId,
            situation: TransactionSituation.Pending,
            from: "2026-11-19",
            toExclusive: "2026-11-21",
            search: "compra 50%_ \\abc");
        var listResult = await listReader.ReadAsync(combined, CancellationToken.None);
        var commandCapture = new ReadCommandCaptureInterceptor();
        await using var dashboardContext = CreateContext(commandCapture);
        var dashboardReader = new TransactionDashboardReader(dashboardContext);
        var dashboardResult = await dashboardReader.ReadAsync(ToDashboardQuery(combined), CancellationToken.None);

        Assert.AreEqual(3, listResult.FilteredCount);
        Assert.AreEqual(listResult.FilteredCount, dashboardResult.FilteredCount);
        Assert.IsFalse(commandCapture.Commands.Any(command =>
            command.Contains("\"Amount\"", StringComparison.Ordinal)));

        // Categoria alheia e ID inexistente permanecem no mesmo universo vazio em ambos os readers.
        foreach (var categoryId in new[]
        {
            OtherCategoryId,
            Guid.Parse("4b9ffb6c-6467-490e-82ce-c4670c5b3b91")
        })
        {
            var filteredList = await listReader.ReadAsync(
                CreateValidatedQuery(cardId: OwnerCardId, categoryId: categoryId),
                CancellationToken.None);
            var dashboardQuery = new ValidatedTransactionDashboardQuery(
                OwnerId,
                OwnerConnectionId,
                OwnerCardId,
                categoryId,
                null,
                null,
                null,
                null);
            var filteredDashboard = await dashboardReader.ReadAsync(dashboardQuery, CancellationToken.None);

            Assert.AreEqual(0, filteredList.FilteredCount);
            Assert.AreEqual(filteredList.FilteredCount, filteredDashboard.FilteredCount);
        }
    }

    // Os eixos mantêm classificações independentes e incluem natureza/situação desconhecidas sem valores monetários.
    [TestMethod]
    public async Task DashboardGroupsNatureAndSituationIndependentlyAndIncludesZeroBuckets()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedDashboardGraphAsync(fixture.Context);

        var result = await new TransactionDashboardReader(fixture.Context).ReadAsync(
            new ValidatedTransactionDashboardQuery(
                OwnerId,
                OwnerConnectionId,
                null,
                null,
                null,
                null,
                null,
                null),
            CancellationToken.None);

        Assert.AreEqual(8, result.FilteredCount);
        Assert.AreEqual(result.FilteredCount, result.CountsByNature.Sum(value => value.Count));
        Assert.AreEqual(result.FilteredCount, result.CountsBySituation.Sum(value => value.Count));
        Assert.AreEqual(Enum.GetValues<TransactionNature>().Length, result.CountsByNature.Count);
        Assert.AreEqual(Enum.GetValues<TransactionSituation>().Length, result.CountsBySituation.Count);
        Assert.AreEqual(1, NatureCount(result, TransactionNature.Purchase));
        Assert.AreEqual(1, NatureCount(result, TransactionNature.Refund));
        Assert.AreEqual(1, NatureCount(result, TransactionNature.BillPayment));
        Assert.AreEqual(3, NatureCount(result, TransactionNature.Fee));
        Assert.AreEqual(1, NatureCount(result, TransactionNature.Adjustment));
        Assert.AreEqual(1, NatureCount(result, TransactionNature.Unknown));
        Assert.AreEqual(6, SituationCount(result, TransactionSituation.Effective));
        Assert.AreEqual(1, SituationCount(result, TransactionSituation.Pending));
        Assert.AreEqual(1, SituationCount(result, TransactionSituation.FutureInstallment));
        Assert.AreEqual(0, SituationCount(result, TransactionSituation.Unknown));
        Assert.IsNull(result.Coverage.LastSuccessfulImportAtUtc);
        Assert.IsNull(result.Coverage.LastSuccessfulWindow);
        Assert.IsNull(result.Coverage.LatestExecution);

        // Um filtro vazio conserva todos os códigos permitidos com zero no mesmo contrato de resposta.
        var emptyResult = await new TransactionDashboardReader(fixture.Context).ReadAsync(
            new ValidatedTransactionDashboardQuery(
                OwnerId,
                OwnerConnectionId,
                null,
                null,
                TransactionSituation.Unknown,
                null,
                null,
                null),
            CancellationToken.None);
        Assert.AreEqual(0, emptyResult.FilteredCount);
        Assert.IsTrue(emptyResult.CountsByNature.All(value => value.Count == 0));
        Assert.IsTrue(emptyResult.CountsBySituation.All(value => value.Count == 0));
    }

    // Contagem precede a paginação, repete-se entre páginas e permanece correta numa página além do fim.
    [TestMethod]
    public async Task MovementReaderCountsBeforePaginationAndReturnsEmptyPageWithRealCount()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync(PostgreSqlPersistenceTests.CoreMigrationId);
        await SeedFilterGraphAsync(fixture.Context);

        var reader = new TransactionMovementReader(fixture.Context);
        var first = await reader.ReadAsync(
            CreateValidatedQuery(cardId: OwnerCardId, page: 1, pageSize: 3),
            CancellationToken.None);
        var second = await reader.ReadAsync(
            CreateValidatedQuery(cardId: OwnerCardId, page: 2, pageSize: 3),
            CancellationToken.None);
        var pastEnd = await reader.ReadAsync(
            CreateValidatedQuery(cardId: OwnerCardId, page: 4, pageSize: 3),
            CancellationToken.None);

        Assert.AreEqual(9, first.FilteredCount);
        Assert.AreEqual(first.FilteredCount, second.FilteredCount);
        Assert.AreEqual(first.FilteredCount, pastEnd.FilteredCount);
        Assert.AreEqual(1, first.Page);
        Assert.AreEqual(3, first.PageSize);
        Assert.AreEqual(3, first.Items.Count);
        CollectionAssert.AreEqual(
            new[] { ToExclusiveBoundaryTransactionId, LiteralSearchDecoyTransactionId, EffectiveTransactionId },
            first.Items.Select(movement => movement.Id).ToArray());
        CollectionAssert.AreEqual(
            new[] { OtherCategoryTransactionId, TieHighTransactionId, TieLowTransactionId },
            second.Items.Select(movement => movement.Id).ToArray());
        Assert.AreEqual(4, pastEnd.Page);
        Assert.AreEqual(0, pastEnd.Items.Count);
    }

    // A leitura RepeatableRead deve ignorar promoção confirmada depois da contagem, sem misturar página e total.
    [TestMethod]
    public async Task MovementReaderKeepsCountAndPageOnSnapshotDuringConcurrentPromotion()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync();
        await SeedFilterGraphAsync(fixture.Context, includeConnectionIdentity: true);

        var interceptor = new PromoteAfterCountCommandInterceptor(PromoteConcurrentSnapshotAsync);
        await using var readContext = CreateContext(interceptor);
        var result = await new TransactionMovementReader(readContext).ReadAsync(
            CreateValidatedQuery(cardId: OwnerCardId, page: 1, pageSize: 3),
            CancellationToken.None);

        Assert.IsTrue(interceptor.WasTriggered, "A promoção precisa ocorrer após a contagem dentro da leitura.");
        Assert.AreEqual(9, result.FilteredCount);
        CollectionAssert.AreEqual(
            new[] { ToExclusiveBoundaryTransactionId, LiteralSearchDecoyTransactionId, EffectiveTransactionId },
            result.Items.Select(movement => movement.Id).ToArray());

        // Um escopo novo vê o commit da promoção, enquanto a resposta anterior conserva o snapshot inicial.
        await using var verification = CreateContext();
        Assert.AreEqual(10, await verification.Set<FinancialTransaction>()
            .CountAsync(transaction => transaction.UserId == OwnerId && transaction.CardAccountId == OwnerCardId));
        Assert.AreEqual(1, await verification.Set<FinancialTransaction>()
            .CountAsync(transaction => transaction.ExternalId == "concurrent-promotion-transaction"));
    }

    // Contagens, grupos e cobertura do dashboard permanecem no snapshot anterior à promoção concorrente.
    [TestMethod]
    public async Task DashboardReaderKeepsCountsAndCoverageOnSnapshotDuringConcurrentPromotion()
    {
        await using var fixture = DisposablePostgresMigrationFixture.CreateValidated();
        await fixture.ResetToEmptySchemaAsync();
        await fixture.Context.Database.MigrateAsync();
        await SeedFilterGraphAsync(fixture.Context, includeConnectionIdentity: true);

        var interceptor = new PromoteAfterCountCommandInterceptor(PromoteConcurrentSnapshotAsync);
        await using var readContext = CreateContext(interceptor);
        var result = await new TransactionDashboardReader(readContext).ReadAsync(
            ToDashboardQuery(CreateValidatedQuery(cardId: OwnerCardId)),
            CancellationToken.None);

        Assert.IsTrue(interceptor.WasTriggered, "A promoção deve ocorrer após a contagem no snapshot do dashboard.");
        Assert.AreEqual(9, result.FilteredCount);
        Assert.AreEqual(result.FilteredCount, result.CountsByNature.Sum(value => value.Count));
        Assert.AreEqual(result.FilteredCount, result.CountsBySituation.Sum(value => value.Count));
        Assert.IsNull(result.Coverage.LastSuccessfulImportAtUtc);
        Assert.IsNull(result.Coverage.LastSuccessfulWindow);
        Assert.IsNull(result.Coverage.LatestExecution);

        // Uma leitura nova vê a promoção e sua cobertura; a resposta anterior continua no estado inicial.
        await using var verification = CreateContext();
        var promoted = await new TransactionDashboardReader(verification).ReadAsync(
            ToDashboardQuery(CreateValidatedQuery(cardId: OwnerCardId)),
            CancellationToken.None);
        Assert.AreEqual(10, promoted.FilteredCount);
        Assert.AreEqual(SyncRunState.Succeeded, promoted.Coverage.LatestExecution?.State);
        Assert.IsNotNull(promoted.Coverage.LastSuccessfulImportAtUtc);
    }

    // Semeia movimentos anotados do titular, de outra conexão e de outro usuário para provar ambos os limites no SQL.
    private static async Task SeedMovementGraphAsync(FinoraDbContext context)
    {
        context.Users.AddRange(new ApplicationUser(OwnerId), new ApplicationUser(OtherUserId));
        await context.SaveChangesAsync();

        context.Set<FinancialConnection>().AddRange(
            FinancialConnection.Create(OwnerConnectionId, OwnerId, "pluggy", "owner-movement-item"),
            FinancialConnection.Create(OwnerSecondConnectionId, OwnerId, "pluggy", "owner-second-movement-item"),
            FinancialConnection.Create(OtherConnectionId, OtherUserId, "pluggy", "other-movement-item"));
        await context.SaveChangesAsync();

        context.Set<CardAccount>().AddRange(
            CardAccount.Create(OwnerCardId, OwnerId, OwnerConnectionId, "owner-movement-card", "BRL"),
            CardAccount.Create(OwnerSecondCardId, OwnerId, OwnerSecondConnectionId, "owner-second-movement-card", "BRL"),
            CardAccount.Create(OtherCardId, OtherUserId, OtherConnectionId, "other-movement-card", "USD"));
        context.Set<Category>().AddRange(
            Category.Create(OwnerCategoryId, OwnerId, isSystem: false, "Categoria própria", "categoria-propria"),
            Category.Create(OtherCategoryId, OtherUserId, isSystem: false, "Categoria alheia", "categoria-alheia"));
        await context.SaveChangesAsync();

        context.Set<FinancialTransaction>().AddRange(
            CreateMovement(
                UnknownPendingDateTransactionId,
                OwnerId,
                OwnerCardId,
                "owner-movement-card",
                "unknown-pending-date",
                "movimento ambíguo sintético",
                "2026-99-99T00:00:00Z",
                "POSTED",
                "PAGAMENTO"),
            CreateMovement(
                PendingTransactionId,
                OwnerId,
                OwnerCardId,
                "owner-movement-card",
                "pending-transaction",
                "tarifa pendente sintética",
                "2026-11-20",
                "PENDING",
                "TARIFA"),
            CreateMovement(
                OtherConnectionTransactionId,
                OwnerId,
                OwnerSecondCardId,
                "owner-second-movement-card",
                "other-connection-transaction",
                "movimento de outra conexão",
                "2026-11-19",
                "POSTED",
                "TARIFA"),
            CreateMovement(
                OtherOwnerTransactionId,
                OtherUserId,
                OtherCardId,
                "other-movement-card",
                "other-owner-transaction",
                "movimento de outro titular",
                "2026-11-18",
                "POSTED",
                "TARIFA"));
        await context.SaveChangesAsync();

        context.Set<TransactionAnnotation>().AddRange(
            TransactionAnnotation.Create(
                UnknownPendingDateTransactionId,
                OwnerId,
                OwnerCategoryId,
                OwnerId,
                "nota pessoal do titular",
                new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero)),
            TransactionAnnotation.Create(
                OtherConnectionTransactionId,
                OwnerId,
                OwnerCategoryId,
                OwnerId,
                "nota de outra conexão",
                new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero)),
            TransactionAnnotation.Create(
                OtherOwnerTransactionId,
                OtherUserId,
                OtherCategoryId,
                OtherUserId,
                "nota de outro titular",
                new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero)));
        await context.SaveChangesAsync();
    }

    // Cria registros que diferem em uma condição por vez para comprovar interseção, limites e desempates.
    private static async Task SeedFilterGraphAsync(
        FinoraDbContext context,
        bool includeConnectionIdentity = false)
    {
        context.Users.AddRange(new ApplicationUser(OwnerId), new ApplicationUser(OtherUserId));
        await context.SaveChangesAsync();

        context.Set<FinancialConnection>().Add(
            FinancialConnection.Create(OwnerConnectionId, OwnerId, "pluggy", "owner-filter-item"));
        await context.SaveChangesAsync();
        if (includeConnectionIdentity)
        {
            context.Set<FinancialConnectionItemIdentity>().Add(FinancialConnectionItemIdentity.CreateActive(
                OwnerConnectionId, OwnerId, "pluggy", "owner-filter-item"));
            await context.SaveChangesAsync();
        }

        // Dois cartões e duas categorias próprias permitem provar os filtros sem usar identidades de terceiros.
        context.Set<CardAccount>().AddRange(
            CardAccount.Create(OwnerCardId, OwnerId, OwnerConnectionId, "owner-filter-card", "BRL"),
            CardAccount.Create(SameConnectionOtherCardId, OwnerId, OwnerConnectionId, "owner-other-filter-card", "BRL"));
        context.Set<Category>().AddRange(
            Category.Create(OwnerCategoryId, OwnerId, isSystem: false, "Categoria filtrada", "categoria-filtrada"),
            Category.Create(OwnerOtherCategoryId, OwnerId, isSystem: false, "Outra categoria", "outra-categoria"),
            Category.Create(OtherCategoryId, OtherUserId, isSystem: false, "Categoria alheia", "categoria-alheia"));
        await context.SaveChangesAsync();

        // Descrições coincidem por caixa e substring; o decoy só seria aceito se % e _ virassem curingas.
        const string literalDescription = "Compra 50%_ \\AbC movimento sintético";
        context.Set<FinancialTransaction>().AddRange(
            CreateMovement(TieLowTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-tie-low", literalDescription, "2026-11-20", "PENDING", "TARIFA"),
            CreateMovement(TieHighTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-tie-high", literalDescription, "2026-11-20", "PENDING", "TARIFA"),
            CreateMovement(FromBoundaryTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-from", literalDescription, "2026-11-19", "PENDING", "TARIFA"),
            CreateMovement(ToExclusiveBoundaryTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-to-exclusive", literalDescription, "2026-11-21", "PENDING", "TARIFA"),
            CreateMovement(SameConnectionOtherCardTransactionId, OwnerId, SameConnectionOtherCardId, "owner-other-filter-card", "filter-other-card", literalDescription, "2026-11-20", "PENDING", "TARIFA"),
            CreateMovement(OtherCategoryTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-other-category", literalDescription, "2026-11-20", "PENDING", "TARIFA"),
            CreateMovement(EffectiveTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-effective", literalDescription, "2026-11-20", "POSTED", "TARIFA"),
            CreateMovement(LiteralSearchDecoyTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-decoy", "Compra 50XX \\AbC movimento sintético", "2026-11-20", "PENDING", "TARIFA"),
            CreateMovement(NullDateLowTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-null-date-low", literalDescription, "2026-99-99T00:00:00Z", "PENDING", "TARIFA"),
            CreateMovement(NullDateHighTransactionId, OwnerId, OwnerCardId, "owner-filter-card", "filter-null-date-high", literalDescription, "2026-99-99T00:00:00Z", "PENDING", "TARIFA"));
        await context.SaveChangesAsync();

        // Anotações próprias vinculam categoria e movimento; a categoria alternativa é válida, mas não satisfaz o filtro.
        var annotatedTransactions = new[]
        {
            TieLowTransactionId,
            TieHighTransactionId,
            FromBoundaryTransactionId,
            ToExclusiveBoundaryTransactionId,
            SameConnectionOtherCardTransactionId,
            EffectiveTransactionId,
            LiteralSearchDecoyTransactionId,
            NullDateLowTransactionId,
            NullDateHighTransactionId
        };
        context.Set<TransactionAnnotation>().AddRange(annotatedTransactions.Select(id =>
            TransactionAnnotation.Create(
                id,
                OwnerId,
                OwnerCategoryId,
                OwnerId,
                null,
                new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero))));
        context.Set<TransactionAnnotation>().Add(TransactionAnnotation.Create(
            OtherCategoryTransactionId,
            OwnerId,
            OwnerOtherCategoryId,
            OwnerId,
            null,
            new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero)));
        await context.SaveChangesAsync();
    }

    // Constrói critérios somente após validar o mesmo formato e os limites usados pela Application.
    private static ValidatedTransactionsQuery CreateValidatedQuery(
        Guid? cardId = null,
        Guid? categoryId = null,
        TransactionSituation? situation = null,
        string? from = null,
        string? toExclusive = null,
        string? search = null,
        int page = 1,
        int pageSize = 25)
    {
        var request = new GetTransactionsQuery(
            OwnerId,
            CardId: cardId?.ToString("D"),
            CategoryId: categoryId?.ToString("D"),
            Situation: situation?.ToString(),
            From: from,
            ToExclusive: toExclusive,
            Search: search,
            Page: page.ToString(CultureInfo.InvariantCulture),
            PageSize: pageSize.ToString(CultureInfo.InvariantCulture));
        Assert.IsTrue(TransactionQueryFilterValidator.TryValidate(request.FilterInput, out var filters));
        Assert.IsNotNull(filters);
        Assert.IsTrue(TransactionQueryFilterValidator.TryValidatePagination(
            request.Page, request.PageSize, out var validatedPage, out var validatedPageSize));

        return new ValidatedTransactionsQuery(
            filters.UserId,
            OwnerConnectionId,
            filters.CardId,
            filters.CategoryId,
            filters.Situation,
            filters.From,
            filters.ToExclusive,
            filters.Search,
            validatedPage,
            validatedPageSize);
    }

    // Consome o contrato incremental sem alterar a ordem e só materializa a lista na fixture de teste.
    private static async Task<IReadOnlyList<TransactionExportMovement>> ReadExportRowsAsync(
        IAsyncEnumerable<TransactionExportMovement> stream,
        CancellationToken cancellationToken)
    {
        var rows = new List<TransactionExportMovement>();
        await foreach (var row in stream.WithCancellation(cancellationToken))
        {
            rows.Add(row);
        }

        return rows;
    }

    // A adaptação mantém apenas filtros já validados e remove paginação antes de consultar o resumo.
    private static ValidatedTransactionDashboardQuery ToDashboardQuery(ValidatedTransactionsQuery query) => new(
        query.UserId,
        query.ConnectionId,
        query.CardId,
        query.CategoryId,
        query.Situation,
        query.From,
        query.ToExclusive,
        query.Search);

    // Cada eixo retorna o código solicitado mesmo quando sua contagem é zero.
    private static int NatureCount(
        TransactionMovementDashboardSummary result,
        TransactionNature nature) =>
        result.CountsByNature.Single(value => value.Nature == nature).Count;

    // A situação permanece separada de natureza e dos sinais dos valores de origem.
    private static int SituationCount(
        TransactionMovementDashboardSummary result,
        TransactionSituation situation) =>
        result.CountsBySituation.Single(value => value.Situation == situation).Count;

    // Semeia naturezas e situações independentes com sinais/moedas mistos e parcela futura explícita.
    private static async Task SeedDashboardGraphAsync(FinoraDbContext context)
    {
        context.Users.Add(new ApplicationUser(OwnerId));
        await context.SaveChangesAsync();
        context.Set<FinancialConnection>().Add(FinancialConnection.Create(
            OwnerConnectionId,
            OwnerId,
            "pluggy",
            "owner-dashboard-item"));
        await context.SaveChangesAsync();
        context.Set<CardAccount>().Add(CardAccount.Create(
            OwnerCardId,
            OwnerId,
            OwnerConnectionId,
            "owner-dashboard-card",
            "BRL"));
        await context.SaveChangesAsync();

        context.Set<FinancialTransaction>().AddRange(
            CreateMovement(
                DashboardUnknownNatureId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-unknown",
                "pagamento ambíguo", "2026-11-20", "POSTED", "PAGAMENTO"),
            CreateMovement(
                DashboardBillPaymentId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-bill-payment",
                "pagamento de fatura", "2026-11-20", "POSTED", "PAGAMENTO_FATURA",
                transactionType: "CREDIT", amount: -15.50m),
            CreateMovement(
                DashboardRefundId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-refund",
                "estorno", "2026-11-20", "POSTED", "ESTORNO",
                transactionType: "CREDIT", amount: -3.25m, currencyCode: "USD"),
            CreateMovement(
                DashboardFeeId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-fee",
                "tarifa", "2026-11-20", "POSTED", "TARIFA", amount: 2.75m),
            CreateMovement(
                DashboardPendingFeeId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-pending-fee",
                "tarifa pendente", "2026-11-20", "PENDING", "TARIFA", amount: 4.00m),
            CreateMovement(
                DashboardFutureInstallmentId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-future-fee",
                "tarifa parcelada futura", "2026-12-15", "PENDING", "TARIFA", amount: 5.00m,
                installmentNumber: 2, totalInstallments: 4, billForecastDate: "2026-12-15",
                paymentType: "INSTALLMENT"),
            CreateMovement(
                DashboardAdjustmentId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-adjustment",
                "ajuste cashback", "2026-11-20", "POSTED", "CASHBACK",
                transactionType: "CREDIT", amount: -1.00m),
            CreateMovement(
                DashboardPurchaseId, OwnerId, OwnerCardId, "owner-dashboard-card", "dashboard-purchase",
                "compra sintética", "2026-11-20", "POSTED", operationType: null,
                amount: 11.00m, positivePurchaseRuleConfirmed: true));
        await context.SaveChangesAsync();
    }

    // A promoção real de uma página sintética é disparada pelo interceptor após a primeira consulta COUNT.
    private static async Task PromoteConcurrentSnapshotAsync(CancellationToken cancellationToken)
    {
        await using var context = CreateContext();
        var snapshot = new TransactionImportSnapshot(
            [new TransactionImportAccount("owner-filter-card", "CREDIT", "CREDIT_CARD", "BRL")],
            [new PluggyTransactionData(
                "concurrent-promotion-transaction",
                "owner-filter-card",
                "movimento promovido durante a leitura",
                21.7500m,
                "BRL",
                "2026-11-22",
                "DEBIT",
                "POSTED",
                "TARIFA")],
            new DateOnly(2026, 11, 1),
            PaginationCompleted: true,
            PagesRead: 1,
            ReceivedCount: 1,
            ObservedFrom: new DateOnly(2026, 11, 22),
            ObservedTo: new DateOnly(2026, 11, 22));
        var connection = new TransactionImportConnection(
            OwnerConnectionId, OwnerId, "pluggy", "owner-filter-item", null);
        var result = await new FinancialTransactionImportPromoter(context).PromoteAsync(
            connection,
            snapshot,
            ReferenceDate,
            PromotionStartedAtUtc,
            PromotionStartedAtUtc.AddMinutes(1),
            cancellationToken);
        Assert.IsTrue(result.Succeeded, result.FailureCode?.ToString());
    }

    // A factory normaliza fatos sintéticos sem alterar dados de origem nem interpretar campos externos adicionais.
    private static FinancialTransaction CreateMovement(
        Guid id,
        Guid userId,
        Guid cardId,
        string externalAccountId,
        string externalId,
        string description,
        string originalDate,
        string status,
        string? operationType,
        string transactionType = "DEBIT",
        decimal amount = 17.2500m,
        string currencyCode = "BRL",
        int? installmentNumber = null,
        int? totalInstallments = null,
        string? billForecastDate = null,
        string? paymentType = null,
        bool positivePurchaseRuleConfirmed = false)
    {
        var facts = new TransactionFacts(
            externalId,
            externalAccountId,
            description,
            amount,
            currencyCode,
            originalDate,
            transactionType,
            status,
            operationType,
            installmentNumber,
            totalInstallments,
            BillForecastDate: billForecastDate,
            PaymentType: paymentType);
        var normalization = TransactionNormalizer.Normalize(
            facts,
            ReferenceDate,
            positivePurchaseRuleConfirmed);
        return FinancialTransaction.Create(
            id,
            userId,
            cardId,
            normalization,
            "transactions-query-test-v1",
            ReferenceDate);
    }

    // O reader usa somente identidades sintéticas coerentes com as FKs compostas da persistência.
    private static async Task SeedTwoOwnersAsync(FinoraDbContext context)
    {
        context.Users.AddRange(new ApplicationUser(OwnerId), new ApplicationUser(OtherUserId));
        await context.SaveChangesAsync();
        context.Set<FinancialConnection>().AddRange(
            FinancialConnection.Create(OwnerConnectionId, OwnerId, "pluggy", "owner-item"),
            FinancialConnection.Create(OtherConnectionId, OtherUserId, "pluggy", "other-item"));
        await context.SaveChangesAsync();
        context.Set<CardAccount>().AddRange(
            CardAccount.Create(OwnerCardId, OwnerId, OwnerConnectionId, "owner-card", "BRL"),
            CardAccount.Create(OtherCardId, OtherUserId, OtherConnectionId, "other-card", "USD"));
        await context.SaveChangesAsync();
    }

    // Contextos independentes permitem uma promoção concorrente sem compartilhar o DbContext da consulta.
    private static FinoraDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var settings = DisposablePostgresTestConfiguration.ReadRequired();
        var optionsBuilder = new DbContextOptionsBuilder<FinoraDbContext>();
        FinoraDbContextConfiguration.Configure(optionsBuilder, settings.ConnectionString);
        if (interceptors.Length > 0)
        {
            optionsBuilder.AddInterceptors(interceptors);
        }

        return new FinoraDbContext(optionsBuilder.Options);
    }

    // O callback ocorre após o SELECT COUNT executar e antes de a consulta materializar os itens da página.
    private sealed class PromoteAfterCountCommandInterceptor(
        Func<CancellationToken, Task> promote) : DbCommandInterceptor
    {
        private int _triggered;

        public bool WasTriggered => Volatile.Read(ref _triggered) == 1;

        public override async ValueTask<System.Data.Common.DbDataReader> ReaderExecutedAsync(
            System.Data.Common.DbCommand command,
            CommandExecutedEventData eventData,
            System.Data.Common.DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("count(", StringComparison.OrdinalIgnoreCase)
                && Interlocked.Exchange(ref _triggered, 1) == 0)
            {
                await promote(cancellationToken);
            }

            return result;
        }
    }

    // Captura somente SQL emitido pelo reader agregado para impedir seleção acidental de valores monetários.
    private sealed class ReadCommandCaptureInterceptor : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<System.Data.Common.DbDataReader> ReaderExecutedAsync(
            System.Data.Common.DbCommand command,
            CommandExecutedEventData eventData,
            System.Data.Common.DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
