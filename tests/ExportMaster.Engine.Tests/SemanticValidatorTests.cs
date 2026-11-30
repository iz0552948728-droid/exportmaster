using ExportMaster.Engine.Jobs;
using ExportMaster.Template.Diagnostics;
using ExportMaster.Template.Parsing;

namespace ExportMaster.Engine.Tests;

/// <summary>Проверки, выполнимые до чтения файлов данных.</summary>
public class SemanticValidatorTests
{
    [Fact]
    public void AxisFromGroupByIsAccepted()
    {
        var diagnostics = Validate(
            "{FILENAME(\"m_\", {GROUPVALUE(\"POL1\")}, \".txt\")}\n{GROUPBY(\"POL1\",\"SLIDER\")}",
            "текст");

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void AxisOutsideGroupByIsRejected()
    {
        // Ось осталась внутри двумерной вырезки — текущего значения у неё нет.
        var diagnostics = Validate(
            "{FILENAME(\"a.txt\")}\n{GROUPBY(\"POL1\")}",
            "Луч: {GROUPVALUE(\"BEAM\")}");

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void UnknownAxisIsRejected()
    {
        var diagnostics = Validate("{FILENAME(\"a.txt\")}\n{GROUPBY(\"POL1\")}", "{GROUPVALUE(\"P1\")}");

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void SeveralAxisNamesAreRejected()
    {
        var diagnostics = Validate(
            "{FILENAME(\"a.txt\")}\n{GROUPBY(\"POL1\",\"BEAM\")}",
            "{GROUPVALUE(\"POL1\",\"BEAM\")}");

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void FieldIsFoundInsideNestedArguments()
    {
        // Поле может стоять глубоко внутри FILENAME или FORMAT — обход это учитывает.
        var diagnostics = Validate(
            "{FILENAME(\"a.txt\")}\n{GROUPBY(\"POL1\")}",
            "{FORMAT(\"0.00\", AMP({GROUPVALUE(\"BEAM\")}))}");

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>Оси таблицы против осей разбиения.</summary>
    public class TableAxes
    {
        [Fact]
        public void AxesLeftInSliceAreAccepted()
        {
            // Шесть измерений, четыре ушли в GROUPBY, в вырезке остались FREQ и DATA.
            var diagnostics = Validate(
                "{FILENAME(\"a.txt\")}\n{GROUPBY(\"POL1\",\"SLIDER\",\"CHANNEL\",\"BEAM\")}",
                "{TABLE(\"FREQ\",\"DATA\",\"AMP\",\"0.00\",\";\")}");

            Assert.Empty(diagnostics);
        }

        [Fact]
        public void GroupedAxisCannotBeTableAxis()
        {
            // Ось разбиения в вырезке зафиксирована — колонок по ней быть не может.
            var diagnostics = Validate(
                "{FILENAME(\"a.txt\")}\n{GROUPBY(\"FREQ\",\"POL1\")}",
                "{TABLE(\"FREQ\",\"DATA\",\"AMP\",\"0.00\",\";\")}");

            Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        }

        [Fact]
        public void RowsAndColumnsMustDiffer()
        {
            var diagnostics = Validate(
                "{FILENAME(\"a.txt\")}\n{GROUPBY(\"POL1\")}",
                "{TABLE(\"FREQ\",\"FREQ\",\"AMP\",\"0.00\",\";\")}");

            Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        }

        [Fact]
        public void UnknownTableAxisIsRejected()
        {
            var diagnostics = Validate(
                "{FILENAME(\"a.txt\")}\n{GROUPBY(\"POL1\")}",
                "{TABLE(\"FREQENCY\",\"DATA\",\"AMP\",\"0.00\",\";\")}");

            Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        }
    }

    [Fact]
    public void SheetAxisInFileNameIsRejectedWithItsOwnReason()
    {
        // Ось указана, но делит книгу на листы: у книги одно имя на все листы.
        var diagnostics = ValidateWithSheets(
            "{FILENAME(\"m_\", {GROUPVALUE(\"FREQ\")}, \".xlsx\")}\n{GROUPBY(\"POL1\")}\n{GROUPSHEET(\"FREQ\")}",
            "текст");

        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("GROUPSHEET", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SheetAxisIsAcceptedInTheBody()
    {
        var diagnostics = ValidateWithSheets(
            "{FILENAME(\"m.xlsx\")}\n{GROUPBY(\"POL1\")}\n{GROUPSHEET(\"FREQ\")}",
            "Частота: {GROUPVALUE(\"FREQ\")}");

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void IndentInsideAnotherFieldIsRejected()
    {
        // Молча пропущенный отступ — худший случай: в файле не то, что просили,
        // и причины не видно.
        var diagnostics = Validate(
            "{FILENAME(\"a.csv\")}\n{GROUPBY(\"POL1\")}",
            "{FORMAT(\"0.0\", {FIELD(\"IFBW\", 4)})}");

        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("FORMAT", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void IndentOnTheOutermostFieldIsAccepted()
    {
        var diagnostics = Validate(
            "{FILENAME(\"a.csv\")}\n{GROUPBY(\"POL1\")}",
            "{FORMAT(\"0.0\", {FIELD(\"IFBW\")}, 4)} и {GROUPVALUE(\"POL1\", 2)}");

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void IndentInTheHeaderIsRejected()
    {
        var diagnostics = Validate(
            "{FILENAME(\"a_\", {FIELD(\"AuxIdentifier\", 2)}, \".csv\")}\n{GROUPBY(\"POL1\")}",
            "текст");

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void IndentFieldTakesAWholeNumber()
    {
        var diagnostics = Validate(
            "{FILENAME(\"a.csv\")}\n{GROUPBY(\"POL1\")}",
            "{INDENT(\"много\")}");

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void IndentFieldInsideAnotherFieldIsRejected()
    {
        var diagnostics = Validate(
            "{FILENAME(\"a.csv\")}\n{GROUPBY(\"POL1\")}",
            "{FORMAT(\"0.0\", {INDENT(2)})}");

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    private static List<Diagnostic> ValidateWithSheets(string header, string body)
    {
        var parsed = TemplateParser.Parse($"[MDHEADER]\n{header}\n[/MDHEADER]\n{body}");
        Assert.False(parsed.HasErrors);

        var diagnostics = new List<Diagnostic>();
        var settings = HeaderSettings.Parse(parsed.Document.Header, diagnostics);
        Assert.Empty(diagnostics);

        SemanticValidator.Validate(parsed.Document, settings.GroupBy, settings.GroupSheet, diagnostics);
        return diagnostics;
    }

    private static List<Diagnostic> Validate(string header, string body)
    {
        var parsed = TemplateParser.Parse($"[MDHEADER]\n{header}\n[/MDHEADER]\n{body}");
        Assert.False(parsed.HasErrors);

        var diagnostics = new List<Diagnostic>();
        var settings = HeaderSettings.Parse(parsed.Document.Header, diagnostics);
        Assert.Empty(diagnostics);

        SemanticValidator.Validate(parsed.Document, settings.GroupBy, diagnostics);
        return diagnostics;
    }
}
