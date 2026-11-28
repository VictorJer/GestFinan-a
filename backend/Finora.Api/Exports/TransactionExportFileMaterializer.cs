namespace Finora.Api.Exports;

// Só publica um handle de arquivo depois que toda a exportação foi gravada e fechada com sucesso.
internal sealed class TransactionExportFileMaterializer
{
    private readonly TransactionExportCsvWriter _csvWriter;
    private readonly string _temporaryDirectory;

    // O caminho padrão é o diretório temporário do processo; testes podem fornecer uma pasta isolada.
    public TransactionExportFileMaterializer(
        TransactionExportCsvWriter csvWriter,
        string? temporaryDirectory = null)
    {
        _csvWriter = csvWriter;
        _temporaryDirectory = temporaryDirectory ?? Path.GetTempPath();
    }

    // A falha ou o cancelamento apaga o arquivo parcial e nunca retorna um handle apresentável ao Controller.
    public async Task<TransactionExportFile> MaterializeAsync(
        IAsyncEnumerable<Finora.Application.FinancialData.TransactionExportMovement> movements,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(
            _temporaryDirectory,
            $"finora-transaction-export-{Guid.NewGuid():N}.csv");
        try
        {
            // CreateNew evita sobrescrita/symlink preexistente; Unix usa acesso somente do usuário do processo.
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                BufferSize = 64 * 1024,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            await using (var destination = new FileStream(path, options))
            {
                await _csvWriter.WriteAsync(destination, movements, cancellationToken);
                await destination.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new TransactionExportFile(path);
        }
        catch
        {
            // O arquivo incompleto não pode escapar como uma seleção válida nem permanecer após falha comum.
            TryDelete(path);
            throw;
        }
    }

    // A limpeza de falha preserva a exceção original para que a fronteira HTTP aplique seu mapeamento sanitizado.
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Uma falha de limpeza não transforma o erro de geração em resposta CSV parcial.
        }
        catch (UnauthorizedAccessException)
        {
            // O caminho fica aleatório e restrito; nenhuma mensagem de sistema é encaminhada ao cliente.
        }
    }
}

// Mantém o arquivo privado até o término da resposta e torna explícita a responsabilidade de descartá-lo.
internal sealed class TransactionExportFile(string path) : IAsyncDisposable
{
    private int _disposed;

    internal string FilePath { get; } = path;

    // O acesso de leitura só é aberto após materialização completa e permite remoção no fechamento da resposta.
    internal FileStream OpenRead()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return new FileStream(
            FilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
    }

    // A operação é idempotente para que caminhos de sucesso/erro possam compartilhar o mesmo cleanup.
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            File.Delete(FilePath);
        }

        return ValueTask.CompletedTask;
    }
}
