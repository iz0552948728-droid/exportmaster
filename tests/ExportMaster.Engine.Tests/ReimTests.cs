using System.Globalization;
using ExportMaster.Engine.Jobs;

namespace ExportMaster.Engine.Tests;

/// <summary>
/// <c>REIM</c> — обе составляющие комплексного числа.
/// </summary>
/// <remarks>
/// Значения сверены с байтами образца независимо: точка [луч 0, V, 20 ГГц, −90°]
/// записана парой float 2.36844e-05 и 4.19301e-05.
/// </remarks>
public class ReimTests : IDisposable
{
    [Fact]
    public void PairIsSeparatedBySlashInPlainText()
    {
        // В сплошном тексте соседней ячейки нет, поэтому части пишутся через черту.
        var result = Run(Header("Значение: {REIM({VALUE(0, 0, 0, 0, 0, 0, 0, 0)})}"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "Значение: 2.36844E-05/4.19301E-05",
            File.ReadAllText(Path.Combine(_target, "a.txt")).TrimEnd('\n'));
    }

    [Fact]
    public void PairGoesToTheNextColumnInCsv()
    {
        // csv разделён на столбцы, и вторая часть занимает следующий.
        var result = Run(Header("Значение: {REIM({VALUE(0, 0, 0, 0, 0, 0, 0, 0)})}", "a.csv"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "Значение: 2.36844E-05;4.19301E-05",
            File.ReadAllText(Path.Combine(_target, "a.csv")).TrimEnd('\n'));
    }

    [Fact]
    public void ColumnHeaderStandsOverTheRealPart()
    {
        Run(ReimTable);
        var lines = File.ReadAllLines(Path.Combine(_target, "m_Луч 0.csv"));
        var columns = lines[0].Split(';');

        // На каждую точку оси колонок приходится два столбца, поэтому подпись
        // идёт через один: иначе заголовок разъехался бы с мнимой частью.
        Assert.Equal(["ГГц/град", "20.000", "", "30.000", "", "40.000", ""], columns);
    }

    [Theory]
    // Пары из первой строки таблицы: три частоты по два столбца.
    [InlineData(1, 2.36844E-05, 4.19301E-05)]
    [InlineData(3, 4.09899E-06, -3.48774E-06)]
    [InlineData(5, -2.29714E-05, 2.18809E-06)]
    public void BothPartsGoToAdjacentColumns(int column, double real, double imaginary)
    {
        Run(ReimTable);
        var cells = File.ReadAllLines(Path.Combine(_target, "m_Луч 0.csv"))[1].Split(';');

        Assert.Equal(real, double.Parse(cells[column], CultureInfo.InvariantCulture), 10);
        Assert.Equal(imaginary, double.Parse(cells[column + 1], CultureInfo.InvariantCulture), 10);
    }

    [Fact]
    public void TableRowIsTwiceAsWideAsTheColumnAxis()
    {
        Run(ReimTable);
        var lines = File.ReadAllLines(Path.Combine(_target, "m_Луч 0.csv"));

        // Три частоты по два столбца плюс колонка заголовков строк.
        Assert.All(lines, line => Assert.Equal(7, line.Split(';').Length));
    }

    [Fact]
    public void PairInsideFormatIsRejected()
    {
        // Строка формата одна, а чисел два: отформатировать первое и потерять
        // второе — худший исход, поэтому задание не выполняется.
        var result = Run(Header("{FORMAT(\"0.000\", REIM({VALUE(0, 0, 0, 0, 0, 0, 0, 0)}))}"));

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(Directory.GetFiles(_target));
        Assert.Contains(
            result.Diagnostics,
            d => d.Message.Contains("две составляющие", StringComparison.Ordinal));
    }

    [Fact]
    public void PairInTheFileNameIsRejected()
    {
        var result = Run("""
            [MDHEADER]
            {FILENAME("m_", REIM({VALUE(0, 0, 0, 0, 0, 0, 0, 0)}), ".txt")}
            {GROUPBY("BEAM", "POL1")}
            [/MDHEADER]
            текст
            """);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(Directory.GetFiles(_target));
    }

    [Fact]
    public void StubsKeepThePairShape()
    {
        // Заглушки нужны, чтобы увидеть форму будущего файла: пара и в них остаётся
        // парой, иначе столбцов оказалось бы вдвое меньше, чем на настоящих данных.
        var path = Path.Combine(_directory, "stub.md");
        File.WriteAllText(path, Header("Значение: {REIM({VALUE(0, 0, 0, 0, 0, 0, 0, 0)})}", "s.csv"));

        var result = new FormattingService().Execute(new FormatRequest
        {
            TemplatePath = path,
            TargetDirectory = _target,
            Id = "1",
        });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "Значение: ‹RE(VALUE(0, 0, 0, 0, 0, 0, 0, 0))›;‹IM(VALUE(0, 0, 0, 0, 0, 0, 0, 0))›",
            File.ReadAllText(Path.Combine(_target, "s.csv")).TrimEnd('\n'));
    }

    /// <summary>Таблица той же формы, что и основная, но с парной величиной.</summary>
    private const string ReimTable = """
        [MDHEADER]
        {FILENAME("m_", {GROUPVALUE("BEAM")}, ".csv")}
        {GROUPBY("BEAM", "POL1")}
        {NEWLINE("LF")}
        [/MDHEADER]
        {TABLE("FREQ", "DATA", "REIM", "0.000000000000", ";")}
        """;

    /// <summary>Шаблон из одного поля: выводится только оно.</summary>
    private static string Header(string field, string file = "a.txt") => $$"""
        [MDHEADER]
        {FILENAME("{{file}}")}
        {GROUPBY("BEAM", "POL1")}
        {NEWLINE("LF")}
        [/MDHEADER]
        {{field}}
        """;

    private readonly string _directory = Directory.CreateTempSubdirectory("exportmaster-reim").FullName;
    private readonly string _target;

    public ReimTests()
    {
        _target = Path.Combine(_directory, "out");
        Directory.CreateDirectory(_target);
    }

    private FormatJobResult Run(string? template = null)
    {
        var path = Path.Combine(_directory, "template.md");
        File.WriteAllText(path, template ?? ReimTable);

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
