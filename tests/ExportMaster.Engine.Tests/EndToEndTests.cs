using System.Globalization;
using ExportMaster.Engine.Jobs;
using ExportMaster.Template.Diagnostics;

namespace ExportMaster.Engine.Tests;

/// <summary>
/// Сквозной путь: шаблон и файл измерений на входе, готовые файлы на выходе.
/// </summary>
/// <remarks>
/// Значения сверены с независимым расчётом по байтам образца, а не с выводом
/// самой программы: иначе тест подтверждал бы лишь то, что она согласована сама
/// с собой.
/// </remarks>
public class EndToEndTests : IDisposable
{
    private const string Template = """
        [MDHEADER]
        {FILENAME("m_", {GROUPVALUE("BEAM")}, ".txt")}
        {GROUPBY("BEAM", "POL1")}
        {NEWLINE("LF")}
        [/MDHEADER]
        {TABLE("FREQ", "DATA", "AMP", "0.00", ";")}
        """;

    private readonly string _directory = Directory.CreateTempSubdirectory("exportmaster-e2e").FullName;
    private readonly string _target;

    public EndToEndTests()
    {
        _target = Path.Combine(_directory, "out");
        Directory.CreateDirectory(_target);
    }

    [Fact]
    public void OneFilePerGroupAxisValue()
    {
        var result = Run();

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(2, result.Lines.Count);
        Assert.All(result.Lines, line => Assert.Equal(0, line.Code));

        // Имена лучей приходят из блока строк описателя, а не из номеров точек.
        Assert.Equal(
            new[] { "m_Луч 0.txt", "m_Луч 1.txt" },
            result.Lines.Select(line => line.File));
    }

    [Fact]
    public void KeyNamesTheCurrentValueOfTheGroupAxis()
    {
        Assert.Equal("BEAM=Луч 0;POL1=V", Run().Lines[0].Key);
    }

    [Fact]
    public void TableHasOneColumnPerColumnAxisPointAndOneRowPerRowAxisPoint()
    {
        Run();
        var lines = File.ReadAllLines(Path.Combine(_target, "m_Луч 0.txt"));

        // FREQ даёт 3 колонки, DATA — 1801 строку; плюс строка и колонка заголовков.
        Assert.Equal(1802, lines.Length);
        Assert.Equal(4, lines[0].Split(';').Length);
    }

    [Fact]
    public void HeadersCarryAxisValuesFromTheFile()
    {
        Run();
        var lines = File.ReadAllLines(Path.Combine(_target, "m_Луч 0.txt"));

        var columns = lines[0].Split(';');

        // Угловая ячейка: слева единица колонок, справа строк. В самих заголовках
        // подписи нет — она стоит один раз, в углу.
        Assert.Equal("ГГц/град", columns[0]);
        Assert.Equal("20.000", columns[1]);
        Assert.Equal("30.000", columns[2]);

        Assert.Equal("-90", lines[1].Split(';')[0]);
        Assert.Equal("-89.9", lines[2].Split(';')[0]);
    }

    [Theory]
    // Значения посчитаны из байтов образца независимо: 20*log10(|z|).
    [InlineData("m_Луч 0.txt", 1, 1, -86.35)]
    [InlineData("m_Луч 0.txt", 1, 2, -105.38)]
    [InlineData("m_Луч 0.txt", 1, 3, -92.74)]
    [InlineData("m_Луч 0.txt", 2, 1, -83.82)]
    [InlineData("m_Луч 1.txt", 1, 1, -88.77)]
    [InlineData("m_Луч 1.txt", 1801, 3, -99.96)]
    public void CellsMatchIndependentlyComputedAmplitudes(string file, int row, int column, double expected)
    {
        Run();
        var lines = File.ReadAllLines(Path.Combine(_target, file));
        var cell = lines[row].Split(';')[column];

        Assert.Equal(expected, double.Parse(cell, CultureInfo.InvariantCulture), 2);
    }

    [Fact]
    public void GroupByThatDoesNotLeaveTwoDimensionsIsRejected()
    {
        // В образце четыре измерения, значит осей разбиения должно быть ровно две.
        var result = Run("""
            [MDHEADER]
            {FILENAME("a.txt")}
            {GROUPBY("FREQ")}
            [/MDHEADER]
            текст
            """);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(Directory.GetFiles(_target));
    }

    [Fact]
    public void GroupAxisAbsentFromTheFileIsRejected()
    {
        var result = Run("""
            [MDHEADER]
            {FILENAME("a.txt")}
            {GROUPBY("POS", "POL1")}
            [/MDHEADER]
            текст
            """);

        Assert.Equal(2, result.ExitCode);
    }

    [Theory]
    // Поля блока заголовка образца; значения сверены с байтами файла.
    [InlineData("{FIELD(\"MeasurementType\")}", "Сечение")]
    [InlineData("{FIELD(\"CoordinateSystem\")}", "ЭлАз")]
    [InlineData("{FIELD(\"ChamberType\")}", "ДЗ")]
    [InlineData("{FIELD(\"SyncModeType\")}", "не задано")]
    [InlineData("{FIELD(\"SyncMode\")}", "не задано")]
    [InlineData("{FIELD(\"DataAxis\")}", "Az")]
    [InlineData("{FIELD(\"AuxType\")}", "1")]
    [InlineData("{FIELD(\"AuxIdentifier\")}", "1")]
    [InlineData("{FIELD(\"IFBW\")}", "не задано")]
    [InlineData("{FIELD(\"P\")}", "не задано")]
    [InlineData("{FIELD(\"DateStart\")}", "08.10.2026 12:33:13")]
    [InlineData("{FIELD(\"MeasurementDistance\")}", "0 град")]
    [InlineData("{FIELD(\"AuxPolarization\")}", "не задано")]
    [InlineData("{FIELD(\"SW1\")}", "не задано")]
    [InlineData("{FIELD(\"ZeroAz\")}", "не задано")]
    public void HeaderFieldIsSubstitutedFromTheFile(string field, string expected)
    {
        var result = Run(Header(field));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(expected, File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void HeaderFieldCanBeFormatted()
    {
        // FORMAT работает по числу, поэтому единица измерения уступает место формату.
        var result = Run(Header("{FORMAT(\"0.000\", {FIELD(\"MeasurementDistance\")})}"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("0.000", File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void TableCornerShowsOnlyTheUnitsThatAreKnown()
    {
        // У лучей единицы нет, у частоты есть; правая сторона черты пустует.
        var result = Run("""
            [MDHEADER]
            {FILENAME("a.txt")}
            {GROUPBY("DATA", "POL1")}
            {NEWLINE("LF")}
            [/MDHEADER]
            {TABLE("FREQ", "BEAM", "AMP", "0.00", ";")}
            """);

        Assert.Equal(0, result.ExitCode);
        var lines = File.ReadAllLines(Path.Combine(_target, "a.txt"));

        Assert.Equal("ГГц/", lines[0].Split(';')[0]);
    }

    [Fact]
    public void UnsetFieldInsideFormatIsPrintedInWords()
    {
        // ТЗ п. 4.4.7: значение NaN выводится как «не задано». Строка формата при
        // этом ни при чём — форматировать нечего, и это не ошибка шаблона.
        var result = Run(Header("{FORMAT(\"0.0 Гц\", {FIELD(\"IFBW\")})}"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("не задано", File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void DateFormatIsSetByADirective()
    {
        var result = Run("""
            [MDHEADER]
            {FILENAME("a.txt")}
            {GROUPBY("BEAM", "POL1")}
            {NEWLINE("LF")}
            {DATEFORMAT("yyyy-MM-dd")}
            [/MDHEADER]
            {FIELD("DateStart")}
            """);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("2026-10-08", File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void UnknownHeaderFieldNameIsAnError()
    {
        var result = Run(Header("{FIELD(\"POW\")}"));

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(Directory.GetFiles(_target));
    }

    [Fact]
    public void FieldNameIsCaseInsensitive()
    {
        var result = Run(Header("{FIELD(\"ifbw\")}"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("не задано", File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void IndexOutsideAnAxisFailsTheFileInsteadOfWritingAStub()
    {
        // Файл с молчаливо пропущенным значением опаснее отсутствующего: он выглядит
        // рабочим. Поэтому ошибка подстановки обязана дойти до строки отчёта.
        var result = Run(Header("{FORMAT(\"0.0\", AMP({VALUE(0, 0, 0, 0, 9999, 0, 0, 0)}))}"));

        Assert.Equal(1, result.ExitCode);
        Assert.All(result.Lines, line => Assert.Equal(1, line.Code));
        Assert.Empty(Directory.GetFiles(_target));
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("9999", StringComparison.Ordinal));
    }

    [Fact]
    public void DecimalSeparatorChangesTheReportButNotTheNameOrTheKey()
    {
        // Запятую выбирают под Excel заказчика — это свойство содержимого отчёта.
        // Имя файла и ключ разбирают сценарии и программа заказчика, и запятая
        // в них только мешает.
        var result = Run("""
            [MDHEADER]
            {FILENAME("m_", {GROUPVALUE("FREQ")}, ".csv")}
            {GROUPBY("FREQ", "POL1")}
            {NEWLINE("LF")}
            {DECIMAL(",")}
            [/MDHEADER]
            {TABLE("BEAM", "DATA", "AMP", "0.00", ";")}
            """);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("m_20.000GHz.csv", result.Lines[0].File);
        Assert.Equal("FREQ=20.000GHz;POL1=V", result.Lines[0].Key);

        // А в самом отчёте разделитель тот, что просили.
        var lines = File.ReadAllLines(Path.Combine(_target, "m_20.000GHz.csv"));
        Assert.Contains("-86,35", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void IndentShiftsTheValueByColumns()
    {
        // Второй аргумент — отступ: в тексте это столько же разделителей,
        // сколько автор шаблона написал бы руками как «;;;».
        var result = Run(Header("Вид измерения: {FIELD(\"MeasurementType\", 3)}"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "Вид измерения: ;;;Сечение",
            File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void FieldWithoutIndentIsUnchanged()
    {
        var result = Run(Header("Вид измерения: {FIELD(\"MeasurementType\")}"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "Вид измерения: Сечение",
            File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void IndentOnValueIsAllowedToo()
    {
        var result = Run(Header("{FORMAT(\"0.00\", AMP({VALUE(0, 0, 0, 0, 0, 0, 0, 0)}))}|{VALUE(0, 0, 0, 0, 0, 0, 0, 0, 2)}"));

        Assert.Equal(1, result.ExitCode);

        // VALUE на комплексных данных сам по себе не выводится — важно, что отступ
        // не сбил разбор аргументов: ошибка именно про величину, а не про их число.
        Assert.Contains(
            result.Diagnostics,
            d => d.Message.Contains("AMP", StringComparison.Ordinal));
    }

    [Fact]
    public void IndentFieldShiftsWhateverFollows()
    {
        // INDENT годится там, где собственного отступа у поля нет, — даже перед текстом.
        var result = Run(Header("Вид измерения:{INDENT(3)}конец"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "Вид измерения:;;;конец",
            File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void IndentOnFormatShiftsTheFormattedValue()
    {
        var result = Run(Header("Начало: {FORMAT(\"0.00\", 3.14159, 2)}"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "Начало: ;;3.14",
            File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void IndentOnGroupValueShiftsTheAxisValue()
    {
        var result = Run(Header("Луч: {GROUPVALUE(\"BEAM\", 2)}"));

        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith(
            "Луч: ;;",
            File.ReadAllText(Path.Combine(_target, "a.txt")),
            StringComparison.Ordinal);
    }

    /// <summary>Шаблон из одного поля: выводится только оно.</summary>
    private static string Header(string field) => $$"""
        [MDHEADER]
        {FILENAME("a.txt")}
        {GROUPBY("BEAM", "POL1")}
        {NEWLINE("LF")}
        [/MDHEADER]
        {{field}}
        """;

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

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
        GC.SuppressFinalize(this);
    }
}
