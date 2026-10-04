using System.ComponentModel;
using CbsContractsDesktopClient.Models.Export;
using CbsContractsDesktopClient.Models.Table;
using CbsContractsDesktopClient.Services;
using CbsContractsDesktopClient.Services.Export;
using CbsContractsDesktopClient.ViewModels.Reports;
using CbsContractsDesktopClient.Views.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Text;
using Windows.Storage.Pickers;

namespace CbsContractsDesktopClient.Views.Shell;

public sealed partial class ActivityReportHostView
{
    private CancellationTokenSource? _exportCts;

    private bool CanExport => App.Services.GetRequiredService<IUserService>().CurrentUser?.Role
        .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Contains("excel", StringComparer.OrdinalIgnoreCase) == true;

    private void OnExportStoreChanged(object? sender, PropertyChangedEventArgs e) => RefreshExportAvailability();

    private void RefreshExportAvailability()
    {
        ExportPanel.Visibility = CanExport ? Visibility.Visible : Visibility.Collapsed;
        ExportButton.IsEnabled = CanExport && _store.Sections.Count > 0 && !_store.IsLoading && _exportCts is null;
    }

    private void CancelExport_Click(object sender, RoutedEventArgs e) => _exportCts?.Cancel();

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        using var cancellation = new CancellationTokenSource();
        _exportCts = cancellation;
        RefreshExportAvailability();
        try
        {
            if (!CanExport) throw new UnauthorizedAccessException("Для экспорта требуется роль excel.");
            var snapshot = _store.CreateExportSnapshot();
            var title = $"Активность_{snapshot.StartDate:yyyy-MM-dd}_{snapshot.EndDate:yyyy-MM-dd}";
            var sheets = snapshot.Sections.Select((section, index) =>
            {
                var table = _sectionTables[index];
                var visibleColumns = table.Columns.Where(column => column.IsVisible).ToArray();
                var definitions = ActivityReportTableDefinitions.BuildColumns(section.Kind)
                    .ToDictionary(column => column.FieldKey);
                return new LoadedExcelSheet(new(section.Title,
                    visibleColumns.Select(column => definitions[column.FieldKey]).ToArray(),
                    CbsTableRowStyleKey.None, visibleColumns.Select(CbsTableView.GetColumnPixelWidth).ToArray()),
                    section.Rows.Select(row => row.DisplayRow).ToArray());
            }).ToArray();
            var presentation = TablePresentationResources.Capture(false, CbsTableDensity.Compact);
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = title
            };
            picker.FileTypeChoices.Add("Excel", [".xlsx"]);
            WinRT.Interop.InitializeWithWindow.Initialize(picker,
                WinRT.Interop.WindowNative.GetWindowHandle(App.CurrentWindow));
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            cancellation.Token.ThrowIfCancellationRequested();
            ExportProgressText.FontWeight = FontWeights.Normal;
            ExportProgressText.Text = "Подготовка…";
            CancelExportButton.Visibility = Visibility.Visible;
            var progress = new Progress<TableExportProgress>(value =>
            {
                if (!cancellation.IsCancellationRequested && ReferenceEquals(_exportCts, cancellation))
                {
                    ExportProgressText.FontWeight = FontWeights.SemiBold;
                    ExportProgressText.Text = $"{value.Written:N0} / {value.Total:N0}";
                }
            });
            await App.Services.GetRequiredService<ActivityReportExcelExportService>()
                .ExportAsync(title, sheets, presentation, file.Path, progress, cancellation.Token);
            ExportProgressText.FontWeight = FontWeights.Normal;
            ExportProgressText.Text = "Сохранено";
            ToolTipService.SetToolTip(ExportProgressText, file.Path);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            ExportProgressText.FontWeight = FontWeights.Normal;
            ExportProgressText.Text = "Отменено";
        }
        catch (Exception ex)
        {
            ExportProgressText.FontWeight = FontWeights.Normal;
            ExportProgressText.Text = "Ошибка экспорта";
            MessageBar.Message = ex.Message;
            MessageBar.IsOpen = true;
        }
        finally
        {
            CancelExportButton.Visibility = Visibility.Collapsed;
            _exportCts = null;
            RefreshExportAvailability();
        }
    }
}
