using System.Globalization;
using System.Text;
using Finora.Application.FinancialData;
using Finora.Domain.Transactions;

namespace Finora.Api.Exports;

// Serializa cada movimento no contrato CSV allowlisted sem materializar o conjunto inteiro.
internal sealed class TransactionExportCsvWriter
{
    private const string Header = "descricao;dataOriginal;dataTecnica;valor;moeda;natureza;situacao;categoria;observacao";
    private static readonly char[] CsvSpecialCharacters = [';', '"', '\r', '\n'];

    // O stream permanece sob responsabilidade do chamador, que decide quando disponibilizar ou descartar o arquivo.
    public async Task WriteAsync(
        Stream destination,
        IAsyncEnumerable<TransactionExportMovement> movements,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(movements);

        // O preâmbulo UTF-8 e o cabeçalho são emitidos mesmo quando a seleção não contém movimentos.
        await using var writer = new StreamWriter(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            bufferSize: 4096,
            leaveOpen: true);
        await writer.WriteAsync(Header.AsMemory(), cancellationToken);
        await writer.WriteAsync("\r\n".AsMemory(), cancellationToken);

        // A enumeração cancelável mantém somente uma linha por vez e deixa falhas visíveis ao materializador.
        await foreach (var movement in movements.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cells = new CsvCell[]
            {
                new(movement.Description, IsText: true),
                new(movement.OriginalDate, IsText: true),
                new(movement.TransactionDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                    IsText: false),
                new(movement.Amount.ToString("0.00", CultureInfo.InvariantCulture), IsText: false),
                new(movement.CurrencyCode, IsText: true),
                new(MapNature(movement.Nature), IsText: true),
                new(MapSituation(movement.Situation), IsText: true),
                new(movement.CategoryName ?? string.Empty, IsText: true),
                new(movement.Note ?? string.Empty, IsText: true)
            };
            await WriteRowAsync(writer, cells, cancellationToken);
        }

        // Flush com o token garante que cancelamento no fim não seja confundido com arquivo finalizado.
        await writer.FlushAsync(cancellationToken);
    }

    // Cada célula mantém a distinção entre texto não confiável e representações numéricas já tipadas.
    private static async Task WriteRowAsync(
        StreamWriter writer,
        IReadOnlyList<CsvCell> cells,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < cells.Count; index++)
        {
            if (index > 0)
            {
                await writer.WriteAsync(";".AsMemory(), cancellationToken);
            }

            var value = cells[index].IsText ? ProtectTextCell(cells[index].Value) : cells[index].Value;
            await writer.WriteAsync(EscapeCsv(value).AsMemory(), cancellationToken);
        }

        // Usa terminador fixo para que o arquivo seja idêntico em qualquer sistema operacional.
        await writer.WriteAsync("\r\n".AsMemory(), cancellationToken);
    }

    // Remove controles somente do prefixo e neutraliza fórmulas após espaços sem alterar valores numéricos.
    private static string ProtectTextCell(string value)
    {
        var prefixLength = 0;
        while (prefixLength < value.Length
               && (char.IsWhiteSpace(value[prefixLength]) || char.IsControl(value[prefixLength])))
        {
            prefixLength++;
        }

        var normalized = value;
        if (prefixLength > 0)
        {
            var prefix = new StringBuilder(prefixLength);
            for (var index = 0; index < prefixLength; index++)
            {
                if (!char.IsControl(value[index]))
                {
                    prefix.Append(value[index]);
                }
            }

            normalized = prefix.Append(value.AsSpan(prefixLength)).ToString();
        }

        var firstMeaningfulCharacter = 0;
        while (firstMeaningfulCharacter < normalized.Length
               && (char.IsWhiteSpace(normalized[firstMeaningfulCharacter])
                   || char.IsControl(normalized[firstMeaningfulCharacter])))
        {
            firstMeaningfulCharacter++;
        }

        if (firstMeaningfulCharacter < normalized.Length
            && normalized[firstMeaningfulCharacter] is '=' or '+' or '-' or '@')
        {
            return string.Concat("'", normalized);
        }

        return normalized;
    }

    // Campos que contêm delimitador, aspas ou quebra são citados conforme CSV e aspas internas duplicadas.
    private static string EscapeCsv(string value)
    {
        if (value.IndexOfAny(CsvSpecialCharacters) < 0)
        {
            return value;
        }

        return string.Concat('"', value.Replace("\"", "\"\"", StringComparison.Ordinal), '"');
    }

    // Enumera natureza por código público explícito, sem depender do número ou nome futuro do enum interno.
    private static string MapNature(TransactionNature nature) => nature switch
    {
        TransactionNature.Purchase => "Purchase",
        TransactionNature.Refund => "Refund",
        TransactionNature.BillPayment => "BillPayment",
        TransactionNature.Fee => "Fee",
        TransactionNature.Adjustment => "Adjustment",
        TransactionNature.Unknown => "Unknown",
        _ => throw new ArgumentOutOfRangeException(nameof(nature))
    };

    // A situação é serializada separadamente e também usa uma allowlist textual estável.
    private static string MapSituation(TransactionSituation situation) => situation switch
    {
        TransactionSituation.Effective => "Effective",
        TransactionSituation.Pending => "Pending",
        TransactionSituation.FutureInstallment => "FutureInstallment",
        TransactionSituation.Unknown => "Unknown",
        _ => throw new ArgumentOutOfRangeException(nameof(situation))
    };

    // O marcador informa se a célula pode conter texto externo interpretável por planilhas.
    private readonly record struct CsvCell(string Value, bool IsText);
}
