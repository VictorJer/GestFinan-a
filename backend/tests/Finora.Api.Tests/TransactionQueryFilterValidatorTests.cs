using Finora.Application.FinancialData;
using Finora.Domain.Transactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

// Prova os limites sintáticos do filtro sem banco, HTTP ou dependência de cultura local.
[TestClass]
public sealed class TransactionQueryFilterValidatorTests
{
    private static readonly Guid UserId = Guid.Parse("d082609b-d6bd-41c5-9088-2252950fae21");

    // Filtros comuns preservam busca literal e datas unilaterais sem incorporar estado de paginação.
    [TestMethod]
    public void AcceptsCommonFiltersAndLiteralSearch()
    {
        Assert.IsTrue(TransactionQueryFilterValidator.TryValidate(
            new TransactionQueryFilterInput(UserId, From: "2026-01-15", Search: "%_ literal"),
            out var lowerBound));
        Assert.IsNotNull(lowerBound);
        Assert.AreEqual(new DateOnly(2026, 1, 15), lowerBound.From);
        Assert.IsNull(lowerBound.ToExclusive);
        Assert.AreEqual("%_ literal", lowerBound.Search);

        Assert.IsTrue(TransactionQueryFilterValidator.TryValidate(
            new TransactionQueryFilterInput(UserId, ToExclusive: "2026-02-01", Situation: "Pending"),
            out var upperBound));
        Assert.IsNotNull(upperBound);
        Assert.IsNull(upperBound.From);
        Assert.AreEqual(new DateOnly(2026, 2, 1), upperBound.ToExclusive);
        Assert.AreEqual(TransactionSituation.Pending, upperBound.Situation);
    }

    // A paginação permanece validada apenas pela lista e conserva os defaults e o limite anteriormente publicado.
    [TestMethod]
    public void ValidatesListPaginationSeparatelyFromCommonFilters()
    {
        Assert.IsTrue(TransactionQueryFilterValidator.TryValidatePagination(null, null, out var defaultPage, out var defaultSize));
        Assert.AreEqual(1, defaultPage);
        Assert.AreEqual(25, defaultSize);
        Assert.IsTrue(TransactionQueryFilterValidator.TryValidatePagination("3", "100", out var page, out var size));
        Assert.AreEqual(3, page);
        Assert.AreEqual(100, size);

        foreach (var (pageInput, pageSizeInput) in new (string?, string?)[]
        {
            ("invalid", null),
            ("0", null),
            (null, "invalid"),
            (null, "0"),
            (null, "101")
        })
        {
            Assert.IsFalse(TransactionQueryFilterValidator.TryValidatePagination(
                pageInput, pageSizeInput, out _, out _));
        }
    }

    // Entrada inválida é recusada inteira, evitando corrigir silenciosamente datas, IDs ou situação.
    [TestMethod]
    public void RejectsMalformedIdsDatesSituationsRangesAndLongSearch()
    {
        var invalidRequests = new[]
        {
            new TransactionQueryFilterInput(Guid.Empty),
            new TransactionQueryFilterInput(UserId, CardId: "not-a-guid"),
            new TransactionQueryFilterInput(UserId, CategoryId: "not-a-guid"),
            new TransactionQueryFilterInput(UserId, Situation: "99"),
            new TransactionQueryFilterInput(UserId, Situation: "not-a-situation"),
            new TransactionQueryFilterInput(UserId, From: "2026-02-30"),
            new TransactionQueryFilterInput(UserId, ToExclusive: "01/02/2026"),
            new TransactionQueryFilterInput(UserId, From: "2026-02-01", ToExclusive: "2026-02-01"),
            new TransactionQueryFilterInput(UserId, From: "2026-02-02", ToExclusive: "2026-02-01"),
            new TransactionQueryFilterInput(UserId, Search: new string('x', 201))
        };

        foreach (var request in invalidRequests)
        {
            Assert.IsFalse(TransactionQueryFilterValidator.TryValidate(request, out _),
                $"A entrada inválida {request} foi aceita.");
        }
    }
}
