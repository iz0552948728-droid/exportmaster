using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ExportMaster.Engine.Jobs;

namespace ExportMaster.Engine.Tests;

/// <summary>
/// Вывод в книгу Excel: разбиение на листы, отступы и числовые ячейки.
/// </summary>
/// <remarks>
/// Образец от автора формата: BEAM(2) × POL1(1) × FREQ(3) × DATA(1801).
/// Разбиение по лучам даёт две книги, по частоте — три листа в каждой.
/// </remarks>
public class WorkbookTests : IDisposable
{
    private const string Template = """
        [MDHEADER]
        {FILENAME("m_", {GROUPVALUE("BEAM")}, ".xlsx")}
        {GROUPBY("BEAM")}
        {GROUPSHEET("FREQ")}
        [/MDHEADER]
        Вид измерения:{FIELD("MeasurementType", 1)}
        Частота:{GROUPVALUE("FREQ")}

        {TABLE("POL1", "DATA", "AMP", "0.000", ";")}
        """;

    private readonly string _directory = Directory.CreateTempSubdirectory("exportmaster-xlsx").FullName;
    private readonly string _target;

    public WorkbookTests()
    {
        _target = Path.Combine(_directory, "out");
        Directory.CreateDirectory(_target);
    }

    [Fact]
    public void OneWorkbookPerBookAxisValue()
    {
        var result = Run();

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new[] { "m_Луч 0.xlsx", "m_Луч 1.xlsx" }, result.Lines.Select(line => line.File));

        // Оси листов в ключ не входят: вырезку файла определяют оси книг.
        Assert.Equal("BEAM=Луч 0", result.Lines[0].Key);
    }

    [Fact]
    public void SheetsAreNamedAfterTheSheetAxis()
    {
        Run();
        var names = SheetNames("m_Луч 0.xlsx");

        Assert.Equal(3, names.Count);
        Assert.Equal("20.000GHz", names[0]);
        Assert.Equal("40.000GHz", names[^1]);
    }

    [Fact]
    public void IndentLeavesEmptyCellsBeforeTheValue()
    {
        Run();
        var row = Row("m_Луч 0.xlsx", sheet: 0, row: 0);

        // Отступ 1 — одна пустая ячейка между текстом и значением.
        Assert.Equal("Вид измерения:", row["A1"]);
        Assert.Equal(string.Empty, row["B1"]);
        Assert.Equal("Сечение", row["C1"]);
    }

    [Fact]
    public void TableCellsAreNumbersWithTheFormatFromTheTemplate()
    {
        Run();

        using var document = SpreadsheetDocument.Open(Path.Combine(_target, "m_Луч 0.xlsx"), false);
        var part = document.WorkbookPart!;

        // Значение из первой строки таблицы: число, а не текст, иначе по столбцу
        // нельзя построить график.
        var cell = part.WorksheetParts.First()
            .Worksheet.Descendants<Cell>()
            .First(c => c.StyleIndex is not null);

        Assert.Equal(CellValues.Number, cell.DataType!.Value);
        Assert.True(double.TryParse(cell.CellValue!.Text, System.Globalization.CultureInfo.InvariantCulture, out _));

        var formats = part.WorkbookStylesPart!.Stylesheet.NumberingFormats!
            .Cast<NumberingFormat>()
            .Select(format => format.FormatCode!.Value)
            .ToArray();

        Assert.Equal(["0.000"], formats);
    }

    [Fact]
    public void PairFunctionTakesTwoCellsAndKeepsHeadersAligned()
    {
        // REIM даёт две составляющие, и в книге они занимают соседние ячейки.
        // Подпись колонки обязана стоять над действительной частью.
        var result = Run(Template.Replace("\"AMP\", \"0.000\"", "\"REIM\", \"0.000000000000\"", StringComparison.Ordinal));

        Assert.Equal(0, result.ExitCode);

        var header = Row("m_Луч 0.xlsx", sheet: 0, row: 3);
        var first = Row("m_Луч 0.xlsx", sheet: 0, row: 4);

        // Ось колонок — поляризация, у неё одно значение: заголовок в B, пусто в C.
        Assert.Equal("V", header["B4"]);
        Assert.Equal(string.Empty, header["C4"]);

        // Под ними — действительная и мнимая части точки [луч 0, V, 20 ГГц, −90°],
        // сверенные с байтами образца независимо.
        Assert.Equal(2.36844E-05, double.Parse(first["B5"], System.Globalization.CultureInfo.InvariantCulture), 10);
        Assert.Equal(4.19301E-05, double.Parse(first["C5"], System.Globalization.CultureInfo.InvariantCulture), 10);
    }

    [Fact]
    public void SheetsAreRefusedForATextFile()
    {
        // В текстовом файле листов не бывает — молча склеивать их нельзя.
        var result = Run(Template.Replace(".xlsx", ".csv", StringComparison.Ordinal));

        Assert.Equal(1, result.ExitCode);
        Assert.All(result.Lines, line => Assert.Equal(1, line.Code));
        Assert.Empty(Directory.GetFiles(_target));
    }

    [Fact]
    public void SheetAxisIsNotAvailableInTheFileName()
    {
        // Книга одна на все свои листы, значения оси листов в её имени нет.
        var result = Run("""
            [MDHEADER]
            {FILENAME("m_", {GROUPVALUE("FREQ")}, ".xlsx")}
            {GROUPBY("BEAM")}
            {GROUPSHEET("FREQ")}
            [/MDHEADER]
            {TABLE("POL1", "DATA", "AMP", "0.000", ";")}
            """);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(Directory.GetFiles(_target));
    }

    [Fact]
    public void AxisCannotDivideBooksAndSheetsAtOnce()
    {
        var result = Run(Template.Replace("{GROUPSHEET(\"FREQ\")}", "{GROUPSHEET(\"BEAM\")}", StringComparison.Ordinal));

        Assert.Equal(2, result.ExitCode);
    }

    private FormatJobResult Run(string? template = null)
    {
        var path = Path.Combine(_directory, "template.md");
        File.WriteAllText(path, template ?? Template);

        return new FormattingService().Execute(new FormatRequest
        {
            TemplatePath = path,
            TargetDirectory = _target,
            Id = "1",
            SourcePath = Path.Combine(AppContext.BaseDirectory, "samples", "aaa.mtx"),
        });
    }

    private IReadOnlyList<string> SheetNames(string file)
    {
        using var document = SpreadsheetDocument.Open(Path.Combine(_target, file), false);

        return document.WorkbookPart!.Workbook.Sheets!
            .Cast<Sheet>()
            .Select(sheet => sheet.Name!.Value!)
            .ToArray();
    }

    private Dictionary<string, string> Row(string file, int sheet, int row)
    {
        using var document = SpreadsheetDocument.Open(Path.Combine(_target, file), false);
        var part = document.WorkbookPart!.WorksheetParts.ElementAt(sheet);

        return part.Worksheet.Descendants<Row>().ElementAt(row)
            .Elements<Cell>()
            .ToDictionary(cell => cell.CellReference!.Value!, cell => cell.CellValue?.Text ?? string.Empty);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
        GC.SuppressFinalize(this);
    }
}
