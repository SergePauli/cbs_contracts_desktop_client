using CommunityToolkit.Mvvm.ComponentModel;
using CbsContractsDesktopClient.Models.Table;

namespace CbsContractsDesktopClient.ViewModels.Reports;

public sealed partial class ActivityReportStore : ObservableObject
{
    [ObservableProperty]
    public partial DateTimeOffset StartDate { get; set; } = DateTimeOffset.Now.Date.AddDays(-1);

    [ObservableProperty]
    public partial DateTimeOffset EndDate { get; set; } = DateTimeOffset.Now.Date;

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ActivityReportSection> Sections { get; private set; } = [];

    public DateTimeOffset? LoadedStartDate { get; private set; }
    public DateTimeOffset? LoadedEndDate { get; private set; }

    public ActivityReportSnapshot CreateExportSnapshot()
    {
        var start = LoadedStartDate ?? throw new InvalidOperationException("Отчёт ещё не сформирован.");
        var end = LoadedEndDate ?? throw new InvalidOperationException("Отчёт ещё не сформирован.");
        return new(start, end, Sections.Select(section => section with
        {
            Rows = section.Rows.Select(row => row with
            {
                DisplayRow = new TableDataRow
                {
                    Values = row.DisplayRow.Values.ToDictionary(pair => pair.Key, pair => pair.Value.Clone())
                }
            }).ToArray()
        }).ToArray());
    }

    public async Task LoadAsync(ActivityReportLoader loader, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loader);
        IsLoading = true;
        ErrorMessage = null;
        var start = StartDate;
        var end = EndDate;
        try
        {
            var result = await loader.LoadAsync(start.Date, end.Date, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            LoadedStartDate = start;
            LoadedEndDate = end;
            Sections = result.Sections;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
