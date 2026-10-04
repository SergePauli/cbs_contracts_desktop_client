using System.IO;
using CbsContractsDesktopClient.Models.Export;
using CbsContractsDesktopClient.Services.Table;

namespace CbsContractsDesktopClient.Services.Export;

public sealed class ActivityReportExcelExportService
{
    public async Task ExportAsync(string title, IReadOnlyList<LoadedExcelSheet> sheets,
        TablePresentationContext presentation, string path, IProgress<TableExportProgress> progress,
        CancellationToken cancellationToken)
    {
        if (sheets.Count == 0)
            throw new InvalidOperationException("Отчёт ещё не сформирован.");
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var total = sheets.Sum(sheet => sheet.Rows.Count);
                var written = 0;
                progress.Report(new(0, total));
                using var writer = new ExcelTableWriter(temporaryPath, title, presentation);
                foreach (var sheet in sheets)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.BeginSheet(sheet.Definition);
                    foreach (var row in sheet.Rows)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        writer.WriteRow(row);
                        written++;
                    }
                    progress.Report(new(written, total));
                }
                cancellationToken.ThrowIfCancellationRequested();
                writer.Complete();
            }, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }
}
