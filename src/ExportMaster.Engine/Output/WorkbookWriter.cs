using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ExportMaster.Engine.Rendering;

namespace ExportMaster.Engine.Output;

/// <summary>
/// Записывает книгу Excel (<c>.xlsx</c>).
/// </summary>
/// <remarks>
/// Числа из табличной подстановки записываются числами, а не текстом: иначе в книге
/// нельзя ни просуммировать столбец, ни построить по нему график. Формат из шаблона
/// переносится в формат ячейки, если он записан так, как понимает Excel; иначе ячейка
/// остаётся текстовой — подставить приблизительный формат хуже, чем оставить то,
/// что видно в текстовом выводе.
/// </remarks>
public static class WorkbookWriter
{
    /// <summary>Первый свободный номер пользовательского формата: до 163 они заняты Excel.</summary>
    private const uint FirstCustomFormat = 164;

    public static void Write(string path, IReadOnlyList<SheetGrid> sheets)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(sheets);

        var formats = CollectFormats(sheets);

        using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();

        var stylesPart = workbookPart.AddNewPart<WorkbookStylesPart>();
        stylesPart.Stylesheet = BuildStylesheet(formats);

        var list = workbookPart.Workbook.AppendChild(new Sheets());
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var number = 1u;

        foreach (var sheet in sheets)
        {
            var part = workbookPart.AddNewPart<WorksheetPart>();
            part.Worksheet = new Worksheet(BuildSheetData(sheet, formats));

            list.AppendChild(new Sheet
            {
                Id = workbookPart.GetIdOfPart(part),
                SheetId = number,
                Name = UniqueName(sheet.Name, number, used),
            });

            number++;
        }
    }

    /// <summary>
    /// Имя листа по правилам Excel: не длиннее 31 символа, без <c>: \ / ? * [ ]</c>,
    /// не пустое и не повторяющееся.
    /// </summary>
    public static string UniqueName(string name, uint number, HashSet<string> used)
    {
        ArgumentNullException.ThrowIfNull(used);

        var cleaned = new StringBuilder();

        foreach (var symbol in name ?? string.Empty)
        {
            cleaned.Append(symbol switch
            {
                ':' or '\\' or '/' or '?' or '*' or '[' or ']' => ' ',
                _ => symbol,
            });
        }

        var result = cleaned.ToString().Trim();

        if (result.Length == 0)
        {
            result = $"Лист {number}";
        }

        if (result.Length > 31)
        {
            result = result[..31].TrimEnd();
        }

        // Совпадение имён книга не допускает; различаем номером.
        var candidate = result;
        var copy = 2;

        while (!used.Add(candidate))
        {
            var suffix = $" ({copy++})";
            candidate = result.Length + suffix.Length > 31
                ? result[..(31 - suffix.Length)] + suffix
                : result + suffix;
        }

        return candidate;
    }

    /// <summary>Форматы чисел, встретившиеся в книге, в порядке появления.</summary>
    private static Dictionary<string, uint> CollectFormats(IReadOnlyList<SheetGrid> sheets)
    {
        var formats = new Dictionary<string, uint>(StringComparer.Ordinal);

        foreach (var cell in sheets.SelectMany(sheet => sheet.Rows).SelectMany(row => row))
        {
            if (cell.Number is not null && cell.Format is { } format && IsExcelFormat(format))
            {
                formats.TryAdd(format, (uint)formats.Count + 1);
            }
        }

        return formats;
    }

    /// <summary>
    /// Годится ли строка формата как формат ячейки Excel.
    /// </summary>
    /// <remarks>
    /// Проверка нарочно узкая: «0.000» в .NET и в Excel означают одно и то же,
    /// а «G6» или «0.00 дБм» — нет. Что не опознано, выводится текстом, как в csv.
    /// </remarks>
    private static bool IsExcelFormat(string format) =>
        format.Length > 0 && format.All(symbol => symbol is '0' or '#' or '.' or ',' or '%' or ' ' or '_');

    private static Stylesheet BuildStylesheet(Dictionary<string, uint> formats)
    {
        var numbering = new NumberingFormats { Count = (uint)formats.Count };

        foreach (var (format, index) in formats)
        {
            numbering.AppendChild(new NumberingFormat
            {
                NumberFormatId = FirstCustomFormat + index - 1,
                FormatCode = format,
            });
        }

        // Нулевой формат — обычная ячейка; дальше по одному на каждый формат числа.
        var cellFormats = new CellFormats();
        cellFormats.AppendChild(new CellFormat());

        foreach (var index in formats.Values.OrderBy(value => value))
        {
            cellFormats.AppendChild(new CellFormat
            {
                NumberFormatId = FirstCustomFormat + index - 1,
                ApplyNumberFormat = true,
            });
        }

        cellFormats.Count = (uint)cellFormats.ChildElements.Count;

        return new Stylesheet(
            numbering,
            new Fonts(new Font()) { Count = 1 },
            new Fills(new Fill { PatternFill = new PatternFill { PatternType = PatternValues.None } }) { Count = 1 },
            new Borders(new Border()) { Count = 1 },
            new CellStyleFormats(new CellFormat()) { Count = 1 },
            cellFormats);
    }

    private static SheetData BuildSheetData(SheetGrid sheet, Dictionary<string, uint> formats)
    {
        var data = new SheetData();
        var rowNumber = 1u;

        foreach (var cells in sheet.Rows)
        {
            var row = new Row { RowIndex = rowNumber };
            var columnNumber = 0;

            foreach (var cell in cells)
            {
                row.AppendChild(BuildCell(cell, Reference(columnNumber, rowNumber), formats));
                columnNumber++;
            }

            data.AppendChild(row);
            rowNumber++;
        }

        return data;
    }

    private static Cell BuildCell(GridCell source, string reference, Dictionary<string, uint> formats)
    {
        if (source.Number is { } number && source.Format is { } format && formats.TryGetValue(format, out var style))
        {
            return new Cell
            {
                CellReference = reference,
                StyleIndex = style,
                DataType = CellValues.Number,
                CellValue = new CellValue(number.ToString("R", CultureInfo.InvariantCulture)),
            };
        }

        if (source.Text.Length == 0)
        {
            return new Cell { CellReference = reference };
        }

        return new Cell
        {
            CellReference = reference,
            DataType = CellValues.String,
            CellValue = new CellValue(source.Text),
        };
    }

    /// <summary>Адрес ячейки: A1, B1, … AA1.</summary>
    private static string Reference(int column, uint row)
    {
        var letters = new StringBuilder();
        var rest = column;

        do
        {
            letters.Insert(0, (char)('A' + rest % 26));
            rest = rest / 26 - 1;
        }
        while (rest >= 0);

        return letters.Append(row.ToString(CultureInfo.InvariantCulture)).ToString();
    }
}
