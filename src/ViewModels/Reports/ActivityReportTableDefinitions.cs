using CbsContractsDesktopClient.Models.Data;
using CbsContractsDesktopClient.Models.Table;

namespace CbsContractsDesktopClient.ViewModels.Reports;

public static class ActivityReportTableDefinitions
{
    public static IReadOnlyList<CbsTableColumnDefinition> BuildColumns(ActivityReportSectionKind kind)
    {
        var columns = new List<CbsTableColumnDefinition>
        {
            Column("num", "Номер", "7rem"),
            Column("is_gov", "Гос", "3rem", CbsTableColumnAlignment.Center, CbsTableBodyMode.BooleanIcon),
            DateColumn("start", "Дата", "7rem"),
            Column("contragent", "Контрагент", "18rem"),
            Column("cost", "Сумма", "8rem", CbsTableColumnAlignment.Right, bodyTemplateKey: "ActivityReportDeletedAmount")
        };
        if (kind is ActivityReportSectionKind.StatusChanges or ActivityReportSectionKind.DeadlineChanges)
        {
            columns.Add(Column("old_value", "Предыдущий", "8rem"));
            columns.Add(Column("new_value", "Новый", "8rem"));
        }
        else if (kind == ActivityReportSectionKind.AddedContracts)
        {
            columns.Add(Column("status", "Статус", "8rem"));
        }
        else if (kind == ActivityReportSectionKind.PendingStages)
        {
            columns.Add(Column("new_value", "Статус", "8rem"));
        }
        else if (kind is ActivityReportSectionKind.Funding or ActivityReportSectionKind.Payments)
        {
            columns.Add(Column("operation", "Операция", "12rem"));
        }
        columns.Add(Column(
            "when",
            GetEventTimeHeader(kind),
            "9rem"));
        columns.Add(Column("who", "Ответственный", "10rem"));
        if (kind == ActivityReportSectionKind.Comments)
        {
            columns.Add(Column("new_value", "Содержание", "18rem"));
        }
        return columns;
    }

    private static string GetEventTimeHeader(ActivityReportSectionKind kind) => kind switch
    {
        ActivityReportSectionKind.StatusChanges => "Изменён",
        ActivityReportSectionKind.PendingStages => "Передан",
        ActivityReportSectionKind.AddedContracts => "Добавлен",
        ActivityReportSectionKind.DeadlineChanges => "Изменён",
        ActivityReportSectionKind.Comments => "Добавлен",
        ActivityReportSectionKind.Funding => "Когда",
        ActivityReportSectionKind.Payments => "Внесена",
        _ => throw new InvalidOperationException($"Неизвестный раздел отчета: {kind}.")
    };

    private static CbsTableColumnDefinition DateColumn(string field, string header, string width) => new()
    {
        FieldKey = field,
        Header = header,
        DefaultWidth = width,
        IsSortable = false,
        IsFilterable = false,
        Filter = new CbsTableColumnFilterDefinition
        {
            IsEnabled = false,
            Mode = DataFilterMode.Date
        }
    };

    private static CbsTableColumnDefinition Column(
        string field,
        string header,
        string width,
        CbsTableColumnAlignment alignment = CbsTableColumnAlignment.Left,
        CbsTableBodyMode bodyMode = CbsTableBodyMode.Text,
        string? bodyTemplateKey = null) => new()
    {
        FieldKey = field,
        Header = header,
        DefaultWidth = width,
        Alignment = alignment,
        BodyMode = bodyMode,
        BodyTemplateKey = bodyTemplateKey,
        IsSortable = false,
        IsFilterable = false
    };

}
