using ExportMaster.Core;
using ExportMaster.Engine.Rendering;
using ExportMaster.Formats;
using ExportMaster.Template.Diagnostics;
using ExportMaster.Template.Parsing.Ast;

namespace ExportMaster.Engine.Jobs;

/// <summary>
/// Проверяет смысл шаблона по осям: то, что нельзя проверить разбором синтаксиса,
/// но можно — до чтения файлов данных.
/// </summary>
/// <remarks>
/// <para>
/// Матрица разбивается ключом <c>GROUPBY</c> так, чтобы в вырезке осталось ровно
/// два измерения, и они же становятся строками и колонками табличной подстановки.
/// Отсюда два правила, проверяемые без данных: ось таблицы не может быть осью
/// разбиения, а <c>GROUPVALUE</c> может ссылаться только на ось разбиения.
/// </para>
/// <para>
/// Третье правило — число осей <c>GROUPBY</c> равно размерности матрицы минус два —
/// проверяется только по описателю из файла данных и появится вместе с его чтением.
/// </para>
/// </remarks>
public static class SemanticValidator
{
    private const string GroupValueField = "GROUPVALUE";
    private const string TableField = "TABLE";
    private const string HeaderFieldName = "FIELD";
    private const string FileNameField = "FILENAME";

    public static void Validate(
        TemplateDocument document,
        IReadOnlyList<Dimensions> groupBy,
        List<Diagnostic> diagnostics)
        => Validate(document, groupBy, [], diagnostics);

    /// <summary>
    /// Проверяет смысл шаблона по осям разбиения книг и листов.
    /// </summary>
    /// <remarks>
    /// Оси книг и листов вместе фиксируют всё, кроме двух измерений таблицы, поэтому
    /// для <c>GROUPVALUE</c> и для осей таблицы они равноправны. Исключение — имя
    /// файла: книга одна на все свои листы, и значения осей листов в её имени нет.
    /// </remarks>
    public static void Validate(
        TemplateDocument document,
        IReadOnlyList<Dimensions> groupBy,
        IReadOnlyList<Dimensions> groupSheet,
        List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(groupBy);
        ArgumentNullException.ThrowIfNull(groupSheet);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var fixedAxes = groupBy.Concat(groupSheet).ToArray();

        foreach (var field in document.Header)
        {
            // В имени файла доступны только оси книг: листов в книге много,
            // а имя у неё одно.
            var available = string.Equals(field.Name, FileNameField, StringComparison.Ordinal)
                ? groupBy
                : fixedAxes;

            foreach (var call in Descend(field))
            {
                Check(call, available, fixedAxes, diagnostics);
            }
        }

        foreach (var node in document.Body.OfType<CallNode>())
        {
            foreach (var call in Descend(node))
            {
                Check(call, fixedAxes, fixedAxes, diagnostics);
            }
        }
    }

    private static void Check(
        CallNode call,
        IReadOnlyList<Dimensions> available,
        IReadOnlyList<Dimensions> fixedAxes,
        List<Diagnostic> diagnostics)
    {
        switch (call.Name)
        {
            case GroupValueField:
                ValidateGroupValue(call, available, fixedAxes, diagnostics);
                break;

            case TableField:
                ValidateTable(call, fixedAxes, diagnostics);
                break;

            case HeaderFieldName:
                ValidateHeaderField(call, diagnostics);
                break;
        }
    }

    /// <summary>
    /// Имя поля заголовка известно до чтения данных: состав полей задан ТЗ
    /// п. 4.2.1.6. Поэтому опечатка в имени ловится здесь — до того, как будет
    /// записан хотя бы один файл.
    /// </summary>
    private static void ValidateHeaderField(CallNode call, List<Diagnostic> diagnostics)
    {
        var arguments = FieldIndent.Without(call);

        if (arguments.Count != 1)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Поле {HeaderFieldName} принимает ровно одно имя поля заголовка."
                    + FieldIndent.Hint(HeaderFieldName),
                call.Span));

            return;
        }

        var argument = arguments[0];

        var name = argument switch
        {
            StringArgument text => text.Value,
            IdentifierArgument identifier => identifier.Name,
            _ => null,
        };

        if (HeaderFields.TryParse(name, out _))
        {
            return;
        }

        diagnostics.Add(Diagnostic.Error(
            DiagnosticCode.ExpectedArgument,
            $"'{name}' не является полем заголовка; имена перечислены в ТЗ п. 4.2.1.6.",
            argument.Span));
    }

    /// <summary>
    /// Оси таблицы — это те измерения, что остались в вырезке. Ось, по которой шло
    /// разбиение, в вырезке уже зафиксирована и осью таблицы быть не может.
    /// </summary>
    private static void ValidateTable(
        CallNode call,
        IReadOnlyList<Dimensions> groupBy,
        List<Diagnostic> diagnostics)
    {
        if (call.Arguments.Count < 2)
        {
            return;
        }

        var columns = ReadAxis(call.Arguments[0], diagnostics);
        var rows = ReadAxis(call.Arguments[1], diagnostics);

        if (columns is null || rows is null)
        {
            return;
        }

        if (columns == rows)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Колонки и строки таблицы не могут идти по одной оси {columns}.",
                call.Arguments[1].Span));
        }

        CheckNotGrouped(columns.Value, call.Arguments[0], groupBy, diagnostics);
        CheckNotGrouped(rows.Value, call.Arguments[1], groupBy, diagnostics);
    }

    private static void CheckNotGrouped(
        Dimensions axis,
        Argument argument,
        IReadOnlyList<Dimensions> groupBy,
        List<Diagnostic> diagnostics)
    {
        if (groupBy.Contains(axis))
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Ось {axis} указана в GROUPBY или GROUPSHEET, поэтому в вырезке она "
                    + "зафиксирована и осью таблицы быть не может.",
                argument.Span));
        }
    }

    /// <summary>Читает имя оси из аргумента, сообщая о непригодных значениях.</summary>
    private static Dimensions? ReadAxis(Argument argument, List<Diagnostic> diagnostics)
    {
        var name = argument switch
        {
            StringArgument text => text.Value,
            IdentifierArgument identifier => identifier.Name,
            _ => null,
        };

        if (name is null)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                "Здесь ожидается имя оси.",
                argument.Span));

            return null;
        }

        if (!Enum.TryParse<Dimensions>(name, ignoreCase: false, out var axis))
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"'{name}' не является осью. Допустимы: {string.Join(", ", Enum.GetNames<Dimensions>())}.",
                argument.Span));

            return null;
        }

        return axis;
    }

    private static void ValidateGroupValue(
        CallNode call,
        IReadOnlyList<Dimensions> available,
        IReadOnlyList<Dimensions> fixedAxes,
        List<Diagnostic> diagnostics)
    {
        if (call.Arguments.Count != 1)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Поле {GroupValueField} принимает ровно одно имя оси.",
                call.Span));

            return;
        }

        var argument = call.Arguments[0];
        var axis = ReadAxis(argument, diagnostics);

        if (axis is not { } dimension || available.Contains(dimension))
        {
            return;
        }

        // Ось листов в имени файла — отдельный случай: она указана, но имя у книги
        // одно на все листы, а значение этой оси у каждого листа своё.
        var message = fixedAxes.Contains(dimension)
            ? $"Ось {dimension} указана в GROUPSHEET, то есть делит книгу на листы. "
                + "В имени файла её значения нет: имя у книги одно на все листы. "
                + "Перенесите ось в GROUPBY, если файлы должны делиться по ней."
            : $"Ось {dimension} не указана ни в GROUPBY, ни в GROUPSHEET, "
                + "поэтому текущего значения у неё нет.";

        diagnostics.Add(Diagnostic.Error(DiagnosticCode.ExpectedArgument, message, argument.Span));
    }

    private static IEnumerable<CallNode> Descend(CallNode call)
    {
        yield return call;

        foreach (var nested in call.Arguments.OfType<CallArgument>())
        {
            foreach (var inner in Descend(nested.Call))
            {
                yield return inner;
            }
        }
    }
}
