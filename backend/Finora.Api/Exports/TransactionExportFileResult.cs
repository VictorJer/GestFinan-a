using Microsoft.AspNetCore.Mvc;

namespace Finora.Api.Exports;

// Executa o anexo somente depois de pronto e remove o temporário mesmo se a transmissão falhar ou for cancelada.
internal sealed class TransactionExportFileResult(TransactionExportFile file) : IActionResult
{
    private const string ContentType = "text/csv; charset=utf-8";
    private const string DownloadName = "movimentos.csv";

    // Reutiliza o executor MVC para Content-Disposition e garante limpeza após completar/abortar a cópia.
    public async Task ExecuteResultAsync(ActionContext context)
    {
        try
        {
            await using var stream = file.OpenRead();
            var response = context.HttpContext.Response;
            response.Headers.CacheControl = "no-store";
            await new FileStreamResult(stream, ContentType)
            {
                FileDownloadName = DownloadName
            }.ExecuteResultAsync(context);
        }
        finally
        {
            await file.DisposeAsync();
        }
    }
}
