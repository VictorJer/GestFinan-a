using Finora.Application.FinancialData;
using Finora.Domain.Transactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

// Exercita validação e fronteiras de autorização da seleção exportável sem banco ou provedor externo.
[TestClass]
public sealed class GetTransactionExportQueryHandlerTests
{
    private static readonly Guid UserId = Guid.Parse("d082609b-d6bd-41c5-9088-2252950fae21");
    private static readonly Guid ConnectionId = Guid.Parse("58d2f4c8-13f8-41f9-a27c-e06c7f2417a9");
    private static readonly Guid CardId = Guid.Parse("fa03c394-6cc8-441f-a733-0532c86d84bd");
    private static readonly Guid ForeignCardId = Guid.Parse("cb2475bc-6da6-4d16-9350-4e28f47d13e2");
    private static readonly Guid MissingCardId = Guid.Parse("8c2dff48-0b16-4ff1-a182-6f898b09f9bc");
    private static readonly Guid ForeignCategoryId = Guid.Parse("923ad8bb-9fd2-4e41-9cda-26b0e7bf61ce");

    // Todos os seis filtros são normalizados de forma compartilhada, mantendo curingas e escape como texto literal.
    [TestMethod]
    public async Task ValidatesCombinedFiltersAndReturnsUnpagedSelection()
    {
        var connectionReader = new FakeConnectionReader(
            new CurrentSyncConnectionResult(CurrentSyncConnectionStatus.Found, ConnectionId));
        var cardReader = new FakeCardOwnershipReader(isOwned: true);
        var exportReader = new FakeExportReader();
        var handler = CreateHandler(connectionReader, cardReader, exportReader);

        var result = await handler.Handle(
            new GetTransactionExportQuery(
                UserId,
                CardId.ToString("D"),
                ForeignCategoryId.ToString("D"),
                Situation: "Pending",
                From: "2026-11-01",
                ToExclusive: "2026-12-01",
                Search: "literal %_ \\ description"),
            CancellationToken.None);

        Assert.AreEqual(TransactionsQueryStatus.Ready, result.Status);
        Assert.IsNotNull(result.Query);
        Assert.AreEqual(UserId, result.Query.UserId);
        Assert.AreEqual(ConnectionId, result.Query.ConnectionId);
        Assert.AreEqual(CardId, result.Query.CardId);
        Assert.AreEqual(ForeignCategoryId, result.Query.CategoryId);
        Assert.AreEqual(TransactionSituation.Pending, result.Query.Situation);
        Assert.AreEqual(new DateOnly(2026, 11, 1), result.Query.From);
        Assert.AreEqual(new DateOnly(2026, 12, 1), result.Query.ToExclusive);
        Assert.AreEqual("literal %_ \\ description", result.Query.Search);
        Assert.AreEqual(1, connectionReader.Calls);
        Assert.AreEqual(1, cardReader.Calls);
        Assert.AreEqual(1, exportReader.Calls);
        Assert.AreEqual(ForeignCategoryId, exportReader.LastQuery?.CategoryId);
    }

    // IDs, datas, situação, intervalo e busca inválidos retornam 400 lógico antes de qualquer acesso persistido.
    [TestMethod]
    public async Task RejectsInvalidFiltersBeforeResolvingAccess()
    {
        var invalidRequests = new[]
        {
            new GetTransactionExportQuery(Guid.Empty),
            new GetTransactionExportQuery(UserId, CardId: "not-a-guid"),
            new GetTransactionExportQuery(UserId, CategoryId: "not-a-guid"),
            new GetTransactionExportQuery(UserId, Situation: "99"),
            new GetTransactionExportQuery(UserId, Situation: "not-a-situation"),
            new GetTransactionExportQuery(UserId, From: "2026-02-30"),
            new GetTransactionExportQuery(UserId, ToExclusive: "01/02/2026"),
            new GetTransactionExportQuery(UserId, From: "2026-02-01", ToExclusive: "2026-02-01"),
            new GetTransactionExportQuery(UserId, From: "2026-02-02", ToExclusive: "2026-02-01"),
            new GetTransactionExportQuery(UserId, Search: new string('x', 201))
        };

        foreach (var request in invalidRequests)
        {
            var connectionReader = FoundConnectionReader();
            var cardReader = new FakeCardOwnershipReader(isOwned: true);
            var exportReader = new FakeExportReader();
            var result = await CreateHandler(connectionReader, cardReader, exportReader).Handle(request, CancellationToken.None);

            Assert.AreEqual(TransactionsQueryStatus.InvalidRequest, result.Status, $"Entrada aceita: {request}");
            Assert.IsNull(result.Query);
            Assert.AreEqual(0, connectionReader.Calls);
            Assert.AreEqual(0, cardReader.Calls);
            Assert.AreEqual(0, exportReader.Calls);
        }
    }

    // Mesmo valor vazio continua sendo parâmetro presente; exportação não interpreta paginação como filtro ignorável.
    [TestMethod]
    public async Task RejectsPageAndPageSizeInsteadOfTruncatingTheExport()
    {
        foreach (var request in new[]
        {
            new GetTransactionExportQuery(UserId, HasPage: true),
            new GetTransactionExportQuery(UserId, HasPageSize: true)
        })
        {
            var connectionReader = FoundConnectionReader();
            var cardReader = new FakeCardOwnershipReader(isOwned: true);
            var exportReader = new FakeExportReader();
            var result = await CreateHandler(connectionReader, cardReader, exportReader).Handle(request, CancellationToken.None);

            Assert.AreEqual(TransactionsQueryStatus.InvalidRequest, result.Status);
            Assert.IsNull(result.Query);
            Assert.AreEqual(0, connectionReader.Calls);
            Assert.AreEqual(0, cardReader.Calls);
            Assert.AreEqual(0, exportReader.Calls);
        }
    }

    // Cartão alheio e inexistente compartilham status de 404 sem permitir consulta posterior da seleção.
    [TestMethod]
    public async Task ReturnsSameCardNotFoundStatusForForeignAndMissingCards()
    {
        foreach (var requestedCard in new[] { ForeignCardId, MissingCardId })
        {
            var connectionReader = FoundConnectionReader();
            var cardReader = new FakeCardOwnershipReader(isOwned: false);
            var exportReader = new FakeExportReader();
            var result = await CreateHandler(connectionReader, cardReader, exportReader).Handle(
                new GetTransactionExportQuery(UserId, CardId: requestedCard.ToString("D")),
                CancellationToken.None);

            Assert.AreEqual(TransactionsQueryStatus.CardNotFound, result.Status);
            Assert.IsNull(result.Query);
            Assert.AreEqual(1, connectionReader.Calls);
            Assert.AreEqual(1, cardReader.Calls);
            Assert.AreEqual(0, exportReader.Calls);
        }
    }

    // Categoria alheia não gera erro distinguível nem consulta de existência; o leitor aplicará predicado de conjunto vazio.
    [TestMethod]
    public async Task KeepsForeignCategoryAsOpaqueSelectionFilter()
    {
        var connectionReader = FoundConnectionReader();
        var cardReader = new FakeCardOwnershipReader(isOwned: true);
        var exportReader = new FakeExportReader();
        var result = await CreateHandler(connectionReader, cardReader, exportReader).Handle(
            new GetTransactionExportQuery(UserId, CategoryId: ForeignCategoryId.ToString("D")),
            CancellationToken.None);

        Assert.AreEqual(TransactionsQueryStatus.Ready, result.Status);
        Assert.AreEqual(ForeignCategoryId, result.Query?.CategoryId);
        Assert.AreEqual(0, cardReader.Calls);
        Assert.AreEqual(1, exportReader.Calls);
        Assert.AreEqual(ForeignCategoryId, exportReader.LastQuery?.CategoryId);
    }

    // Estados de conexão ausente e ambígua permanecem distintos para o mapeamento HTTP 404/409 da API.
    [TestMethod]
    public async Task PreservesMissingAndAmbiguousConnectionStatuses()
    {
        foreach (var (connectionStatus, expectedStatus) in new[]
        {
            (CurrentSyncConnectionStatus.NotFound, TransactionsQueryStatus.ConnectionNotFound),
            (CurrentSyncConnectionStatus.Ambiguous, TransactionsQueryStatus.ConnectionAmbiguous)
        })
        {
            var connectionReader = new FakeConnectionReader(new CurrentSyncConnectionResult(connectionStatus));
            var cardReader = new FakeCardOwnershipReader(isOwned: true);
            var exportReader = new FakeExportReader();
            var result = await CreateHandler(connectionReader, cardReader, exportReader).Handle(
                new GetTransactionExportQuery(UserId),
                CancellationToken.None);

            Assert.AreEqual(expectedStatus, result.Status);
            Assert.IsNull(result.Query);
            Assert.AreEqual(1, connectionReader.Calls);
            Assert.AreEqual(0, cardReader.Calls);
            Assert.AreEqual(0, exportReader.Calls);
        }
    }

    // A fábrica mantém os dublês explícitos para observar a ordem de validação, conexão e posse de cartão.
    private static GetTransactionExportQueryHandler CreateHandler(
        FakeConnectionReader connectionReader,
        FakeCardOwnershipReader cardReader,
        FakeExportReader exportReader) =>
        new(connectionReader, cardReader, exportReader);

    // A conexão própria determinística isola os casos em que a sessão pode avançar até validar o cartão.
    private static FakeConnectionReader FoundConnectionReader() => new(
        new CurrentSyncConnectionResult(CurrentSyncConnectionStatus.Found, ConnectionId));

    // O dublê de conexão conta chamadas para provar que filtros inválidos falham antes de acessar persistência.
    private sealed class FakeConnectionReader(CurrentSyncConnectionResult result) : ICurrentSyncConnectionReader
    {
        public int Calls { get; private set; }

        public Task<CurrentSyncConnectionResult> ResolveAsync(Guid userId, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    // O dublê representa a verificação de propriedade sem distinguir cartão ausente de cartão alheio.
    private sealed class FakeCardOwnershipReader(bool isOwned) : ITransactionCardOwnershipReader
    {
        public int Calls { get; private set; }

        public Task<bool> IsOwnedAsync(
            Guid userId,
            Guid connectionId,
            Guid cardId,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(isOwned);
        }
    }

    // O dublê captura a seleção autorizada e deixa a enumeração vazia sem executar persistência real.
    private sealed class FakeExportReader : ITransactionExportReader
    {
        public int Calls { get; private set; }
        public ValidatedTransactionExportQuery? LastQuery { get; private set; }

        public IAsyncEnumerable<TransactionExportMovement> ReadAsync(
            ValidatedTransactionExportQuery query,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastQuery = query;
            return EmptyAsync();
        }

        // O fluxo vazio mantém o contrato assíncrono sem retornar nenhuma linha de teste sintética.
        private static async IAsyncEnumerable<TransactionExportMovement> EmptyAsync()
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
