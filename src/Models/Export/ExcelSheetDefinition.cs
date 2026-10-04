using CbsContractsDesktopClient.Models.Table;

namespace CbsContractsDesktopClient.Models.Export;

public sealed record ExcelSheetDefinition(string Name, IReadOnlyList<CbsTableColumnDefinition> Columns,
    CbsTableRowStyleKey RowStyleKey, IReadOnlyList<double> ColumnWidths);

public sealed record LoadedExcelSheet(ExcelSheetDefinition Definition, IReadOnlyList<TableDataRow> Rows);
