using System.Runtime.CompilerServices;
using Finora.Api.Exports;
using Finora.Application.FinancialData;
using Finora.Domain.Transactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Finora.Api.Tests;

// Confirma que o arquivo só se torna disponível completo e é removido após sucesso, falha ou cancelamento.
[DoNotParallelize]
[TestClass]
public sealed class TransactionExportFileMaterializerTests
{
    private const string Header =
        "descricao;dataOriginal;dataTecnica;valor;moeda;natureza;situacao;categoria;observacao\r\n";

    // Seleção vazia ainda materializa o cabeçalho, e o handle remove o arquivo ao terminar a resposta.
    [TestMethod]
    public async Task MaterializesEmptySelectionAndDeletesFileWhenHandleIsDisposed()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var file = await CreateMaterializer(directory).MaterializeAsync(EmptyRowsAsync(), CancellationToken.None);
            Assert.IsTrue(File.Exists(file.FilePath));
            await using (var stream = file.OpenRead())
            using (var reader = new StreamReader(stream))
            {
                Assert.AreEqual(Header, await reader.ReadToEndAsync());
            }

            await file.DisposeAsync();
            Assert.IsFalse(File.Exists(file.FilePath));
            Assert.AreEqual(0, Directory.GetFiles(directory).Length);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    // Uma falha depois da primeira linha apaga os bytes parciais e não devolve handle de arquivo ao chamador.
    [TestMethod]
    public async Task DeletesPartialFileWhenEnumerationFailsBeforeMaterializationCompletes()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await CreateMaterializer(directory).MaterializeAsync(FailingRowsAsync(), CancellationToken.None));

            Assert.AreEqual(0, Directory.GetFiles(directory).Length);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    // Cancelamento durante a enumeração também remove o arquivo parcial antes de propagar o cancelamento.
    [TestMethod]
    public async Task DeletesPartialFileWhenEnumerationIsCanceled()
    {
        var directory = CreateTemporaryDirectory();
        using var cancellation = new CancellationTokenSource();
        try
        {
            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await CreateMaterializer(directory).MaterializeAsync(
                    CancelingRowsAsync(cancellation), cancellation.Token));

            Assert.AreEqual(0, Directory.GetFiles(directory).Length);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    // Cada caso usa diretório aleatório isolado para não ler nem remover arquivos temporários de outras execuções.
    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"finora-export-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    // A limpeza atua somente sobre a pasta randômica criada por este método de teste.
    private static void DeleteTemporaryDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    // O materializador recebe o writer real e aponta para a pasta isolada da prova.
    private static TransactionExportFileMaterializer CreateMaterializer(string directory) =>
        new(new TransactionExportCsvWriter(), directory);

    // Uma seleção vazia mantém o contrato assíncrono e deve produzir somente o cabeçalho CSV.
    private static async IAsyncEnumerable<TransactionExportMovement> EmptyRowsAsync()
    {
        await Task.Yield();
        yield break;
    }

    // A exceção após o primeiro movimento simula falha de leitura antes da publicação do anexo.
    private static async IAsyncEnumerable<TransactionExportMovement> FailingRowsAsync()
    {
        await Task.Yield();
        yield return CreateMovement();
        await Task.Yield();
        throw new InvalidOperationException("materialization-failure-sentinel");
    }

    // O token é cancelado após um movimento para testar descarte de um CSV efetivamente parcial.
    private static async IAsyncEnumerable<TransactionExportMovement> CancelingRowsAsync(
        CancellationTokenSource cancellation,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();
        yield return CreateMovement();
        cancellation.Cancel();
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
    }

    // A linha sintética é mínima; o teste observa materialização e ciclo de vida, não regra financeira.
    private static TransactionExportMovement CreateMovement() => new(
        "movimento sintético",
        "2026-11-28",
        new DateOnly(2026, 11, 28),
        1m,
        "BRL",
        TransactionNature.Fee,
        TransactionSituation.Effective,
        null,
        null);
}
