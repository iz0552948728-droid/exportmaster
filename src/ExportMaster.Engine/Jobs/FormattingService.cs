using ExportMaster.Core;
using ExportMaster.Engine.Data;
using ExportMaster.Engine.Output;
using ExportMaster.Engine.Rendering;
using ExportMaster.Formats;
using ExportMaster.Template.Diagnostics;
using ExportMaster.Template.Parsing;
using ExportMaster.Template.Parsing.Ast;

namespace ExportMaster.Engine.Jobs;

/// <summary>
/// Выполняет задание модуля форматирования.
/// </summary>
/// <remarks>
/// Ошибки не выбрасываются наружу: неудача даёт строку отчёта с кодом 1, а не падение
/// всего задания (ТЗ п. 4.7 — отказы не допускаются).
/// </remarks>
public sealed class FormattingService
{
    /// <summary>Выполняет задание и возвращает строки отчёта.</summary>
    public FormatJobResult Execute(FormatRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var diagnostics = new List<Diagnostic>();

        string template;
        try
        {
            template = File.ReadAllText(request.TemplatePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(request, diagnostics, $"Не удалось прочитать шаблон: {exception.Message}");
        }

        var parsed = TemplateParser.Parse(template);
        diagnostics.AddRange(parsed.Diagnostics);

        if (parsed.HasErrors)
        {
            return Failed(request, diagnostics, "Шаблон содержит ошибки; см. журнал.");
        }

        var header = HeaderSettings.Parse(parsed.Document.Header, diagnostics);
        SemanticValidator.Validate(parsed.Document, header.GroupBy, header.GroupSheet, diagnostics);

        if (HasErrors(diagnostics))
        {
            return Failed(request, diagnostics, "Шаблон содержит ошибки; см. журнал.");
        }

        if (string.IsNullOrEmpty(request.SourcePath))
        {
            // Файл данных не задан: формируется один файл с заглушками.
            var stub = new StubValueResolver(request.StubStyle);
            return Render(request, header, parsed.Document, stub, [], diagnostics);
        }

        MatrixFile matrix;
        try
        {
            matrix = MatrixReader.Read(request.SourcePath);
        }
        catch (MatrixFormatException exception)
        {
            return Failed(request, diagnostics, exception.Message);
        }

        if (!ValidateAgainstMatrix(matrix, header, diagnostics))
        {
            return Failed(request, diagnostics, "Шаблон не соответствует файлу данных; см. журнал.");
        }

        var resolver = new MatrixValueResolver(matrix);
        var lines = new List<ResultLine>();

        // Оси книг идут первыми, оси листов — следом: последняя ось списка меняется
        // чаще всего, поэтому подряд идущие вырезки складываются в одну книгу.
        var axes = header.GroupBy.Concat(header.GroupSheet).ToArray();
        var sheetsPerBook = header.GroupSheet
            .Select(axis => matrix.Axes[matrix.IndexOfAxis(axis)].Length)
            .Aggregate(1, (total, length) => total * length);

        foreach (var book in GroupIterator.Enumerate(matrix, axes).Chunk(sheetsPerBook))
        {
            var result = Render(request, header, parsed.Document, resolver, book, diagnostics);
            lines.AddRange(result.Lines);
        }

        return new FormatJobResult(lines, diagnostics, completed: true);
    }

    /// <summary>
    /// Формирует один выходной файл: книгу с листами по числу вырезок либо
    /// текстовый файл по единственной вырезке. Пустой список вырезок — заглушки.
    /// </summary>
    private static FormatJobResult Render(
        FormatRequest request,
        HeaderSettings header,
        TemplateDocument document,
        IValueResolver resolver,
        IReadOnlyList<GroupSlice> book,
        List<Diagnostic> diagnostics)
    {
        var renderer = new TemplateRenderer(resolver);
        var first = book.Count > 0 ? book[0] : null;
        var context = new RenderContext(header.Output) { Slice = first };

        // Ключ разбирает программа заказчика, поэтому в нём, как и в имени файла,
        // дробные числа всегда с точкой. Листы в ключ не входят: вырезку файла
        // определяют оси книг.
        var names = new AxisValueFormatter(header.Output.ForNames());
        var key = first?.Key(names, header.GroupBy)
            ?? string.Join(';', header.GroupBy.Select(axis => $"{axis}=*"));

        // Замечания источника значений относятся именно к этому файлу: по ним
        // решается, записывать его или сообщить об ошибке.
        var reportedBefore = resolver.Diagnostics.Count;

        var local = new List<Diagnostic>();
        var fileName = header.BuildFileName(renderer, context, local);

        if (string.IsNullOrWhiteSpace(fileName))
        {
            diagnostics.AddRange(local);
            return Single(ResultLine.Failure(request.Id, key, string.Empty, "Поле FILENAME дало пустое имя файла."), diagnostics);
        }

        var workbook = IsWorkbook(fileName);

        if (header.GroupSheet.Count > 0 && !workbook)
        {
            diagnostics.AddRange(local);
            return Single(
                ResultLine.Failure(
                    request.Id,
                    key,
                    fileName,
                    "GROUPSHEET разбивает книгу на листы, а имя файла не оканчивается на .xlsx: "
                        + "в текстовом файле листов не бывает."),
                diagnostics);
        }

        var sheets = new List<SheetGrid>();
        var content = string.Empty;

        var sheetSlices = book.Count > 0 ? book.Cast<GroupSlice?>().ToArray() : [null];

        foreach (var slice in sheetSlices)
        {
            var sheetContext = new RenderContext(header.Output) { Slice = slice };

            if (workbook)
            {
                var sink = new GridSink();
                renderer.RenderTo(sink, document.Body, sheetContext, local);
                sheets.Add(new SheetGrid(SheetName(slice, header, names), sink.Rows()));
            }
            else
            {
                // Разделение на столбцы — свойство csv: в нём пара значений занимает
                // два столбца, как в книге, а в сплошном тексте писать их некуда,
                // и составляющие разделяет косая черта.
                var sink = new TextSink(sheetContext.Settings.NewLine, columns: IsColumnText(fileName));
                renderer.RenderTo(sink, document.Body, sheetContext, local);
                content = sink.ToString();
            }
        }

        local.AddRange(resolver.Diagnostics.Skip(reportedBefore));
        diagnostics.AddRange(local);

        if (HasErrors(local))
        {
            return Single(
                ResultLine.Failure(request.Id, key, fileName, "При формировании файла возникли ошибки; см. журнал."),
                diagnostics);
        }

        var path = Path.Combine(request.TargetDirectory, fileName);

        if (File.Exists(path) && !request.Overwrite)
        {
            return Single(
                ResultLine.Failure(request.Id, key, fileName, "Файл уже существует, перезапись запрещена ключом /overwrite."),
                diagnostics);
        }

        try
        {
            Directory.CreateDirectory(request.TargetDirectory);

            if (workbook)
            {
                WorkbookWriter.Write(path, sheets);
            }
            else
            {
                File.WriteAllText(path, content, header.Output.Encoding);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Single(
                ResultLine.Failure(request.Id, key, fileName, $"Не удалось записать файл: {exception.Message}"),
                diagnostics);
        }

        return Single(ResultLine.Success(request.Id, key, fileName), diagnostics);
    }

    /// <summary>Форма выходного файла выбирается по расширению из поля FILENAME.</summary>
    private static bool IsWorkbook(string fileName) =>
        fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase);

    /// <summary>Текстовый файл, разделённый на столбцы, — это csv.</summary>
    private static bool IsColumnText(string fileName) =>
        fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Имя листа: значения осей разбиения листов через пробел. Книга из одного листа
    /// имени не получает — там нечего различать.
    /// </summary>
    private static string SheetName(GroupSlice? slice, HeaderSettings header, AxisValueFormatter names)
    {
        if (slice is null || header.GroupSheet.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(' ', slice.Values(names, header.GroupSheet));
    }

    /// <summary>
    /// Сверяет оси шаблона с описателями файла: то, что нельзя проверить без данных.
    /// </summary>
    private static bool ValidateAgainstMatrix(
        MatrixFile matrix,
        HeaderSettings header,
        List<Diagnostic> diagnostics)
    {
        var before = diagnostics.Count;
        var groupBy = header.GroupBy.Concat(header.GroupSheet).ToArray();

        foreach (var axis in groupBy)
        {
            if (matrix.IndexOfAxis(axis) < 0)
            {
                diagnostics.Add(Diagnostic.Error(
                    DiagnosticCode.ExpectedArgument,
                    $"Ось разбиения {axis} в файле данных отсутствует. В нём есть: "
                        + $"{string.Join(", ", matrix.Axes.Select(a => a.Type))}.",
                    default));
            }
        }

        // Разбиение обязано оставить ровно два измерения — они и становятся
        // строками и колонками таблицы.
        var expected = matrix.Axes.Count - 2;

        if (groupBy.Length != expected)
        {
            var lists = header.GroupSheet.Count > 0 ? "GROUPBY и GROUPSHEET вместе должны содержать" : "GROUPBY должен содержать";

            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Матрица имеет {matrix.Axes.Count} измерений, поэтому {lists} "
                    + $"{expected} осей, а содержит {groupBy.Length}.",
                default));
        }

        return diagnostics.Count == before;
    }

    private static bool HasErrors(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    private static FormatJobResult Single(ResultLine line, List<Diagnostic> diagnostics) =>
        new([line], diagnostics, completed: true);

    private static FormatJobResult Failed(FormatRequest request, List<Diagnostic> diagnostics, string message) =>
        new(
            [ResultLine.Failure(request.Id, string.Empty, string.Empty, message)],
            diagnostics,
            completed: false);
}
