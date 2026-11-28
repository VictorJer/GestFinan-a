using System.Globalization;
using System.Text;
using Finora.Api.Exports;
using Finora.Application.FinancialData;
using Finora.Domain.Transactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

// Fixa bytes, colunas, cultura e neutralização de fórmulas do contrato CSV da API.
[DoNotParallelize]
[TestClass]
public sealed class TransactionExportCsvWriterTests
{
    private const string Header =
        "descricao;dataOriginal;dataTecnica;valor;moeda;natureza;situacao;categoria;observacao\r\n";

    // BOM, cabeçalho, nove colunas e CRLF são invariantes inclusive para uma seleção vazia.
    [TestMethod]
    public async Task WritesUtf8BomFixedHeaderAndCrlfForEmptySelection()
    {
        var bytes = await SerializeAsync();

        CollectionAssert.AreEqual(Encoding.UTF8.GetPreamble(), bytes.Take(3).ToArray());
        Assert.AreEqual(Header, Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }

    // Cultura pt-BR não altera ponto decimal, duas casas, sinal, moeda ou campos opcionais vazios.
    [TestMethod]
    public async Task WritesInvariantAmountsDatesCurrenciesAndEmptyOptionalValues()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
            var bytes = await SerializeAsync(
                Movement(
                    "compra sintética", "2026-11-23", new DateOnly(2026, 11, 23), 17.25m, "BRL",
                    TransactionNature.Purchase, TransactionSituation.Effective, "Categoria própria", "nota"),
                Movement(
                    "fatura sintética", "2026-11-22", null, -9.10m, "USD",
                    TransactionNature.BillPayment, TransactionSituation.Pending, null, null));

            AssertCsvBody(bytes,
                Header
                + "compra sintética;2026-11-23;2026-11-23;17.25;BRL;Purchase;Effective;Categoria própria;nota\r\n"
                + "fatura sintética;2026-11-22;;-9.10;USD;BillPayment;Pending;;\r\n");
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    // Delimitadores/aspas/quebras são escapados e os quatro prefixos perigosos são neutralizados antes do escaping.
    [TestMethod]
    public async Task EscapesCsvFieldsAndNeutralizesFormulaPrefixesAfterWhitespaceAndControls()
    {
        var bytes = await SerializeAsync(Movement(
            description: "=1+1",
            originalDate: " \t+texto",
            transactionDate: null,
            amount: -9.10m,
            currency: "-moeda",
            nature: TransactionNature.Unknown,
            situation: TransactionSituation.FutureInstallment,
            category: "\r@SUM(1,1)",
            note: "texto; com \"aspas\"\r\nsegunda linha"));

        AssertCsvBody(bytes,
            Header
            + "'=1+1;' +texto;;-9.10;'-moeda;Unknown;FutureInstallment;'@SUM(1,1);\""
            + "texto; com \"\"aspas\"\"\r\nsegunda linha\"\r\n");
    }

    // A falha do enumerador é propagada em vez de ser tratada como EOF normal pelo serializador.
    [TestMethod]
    public async Task PropagatesEnumerationFailureInsteadOfCompletingCsv()
    {
        using var destination = new MemoryStream();
        var writer = new TransactionExportCsvWriter();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await writer.WriteAsync(destination, FailingRowsAsync(), CancellationToken.None));
    }

    // Cada fixture é projetada exatamente nas nove colunas, sem IDs ou metadados internos.
    private static TransactionExportMovement Movement(
        string description,
        string originalDate,
        DateOnly? transactionDate,
        decimal amount,
        string currency,
        TransactionNature nature,
        TransactionSituation situation,
        string? category,
        string? note) => new(
        description, originalDate, transactionDate, amount, currency, nature, situation, category, note);

    // O helper consome o stream writer em memória apenas nos testes; produção escreve em arquivo por demanda.
    private static async Task<byte[]> SerializeAsync(params TransactionExportMovement[] rows)
    {
        using var destination = new MemoryStream();
        await new TransactionExportCsvWriter().WriteAsync(destination, RowsAsync(rows), CancellationToken.None);
        return destination.ToArray();
    }

    // A fixture assíncrona força o serializador a consumir uma sequência, não uma lista materializada na API.
    private static async IAsyncEnumerable<TransactionExportMovement> RowsAsync(
        IEnumerable<TransactionExportMovement> rows)
    {
        foreach (var row in rows)
        {
            await Task.Yield();
            yield return row;
        }
    }

    // A falha sintética ocorre depois do cabeçalho e prova que a enumeração incompleta não retorna sucesso.
    private static async IAsyncEnumerable<TransactionExportMovement> FailingRowsAsync()
    {
        await Task.Yield();
        yield return Movement(
            "primeira linha", "2026-11-23", null, 1m, "BRL",
            TransactionNature.Fee, TransactionSituation.Effective, null, null);
        await Task.Yield();
        throw new InvalidOperationException("iterator-sentinel");
    }

    // A comparação ignora somente o preâmbulo UTF-8 já verificado separadamente.
    private static void AssertCsvBody(byte[] bytes, string expected)
    {
        CollectionAssert.AreEqual(Encoding.UTF8.GetPreamble(), bytes.Take(3).ToArray());
        Assert.AreEqual(expected, Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }
}
