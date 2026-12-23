using ExportMaster.Core;
using ExportMaster.Template.Diagnostics;
using ExportMaster.Template.Parsing.Ast;

namespace ExportMaster.Engine.Rendering;

/// <summary>
/// Собирает содержимое выходного файла по разобранному шаблону.
/// </summary>
/// <remarks>
/// Текст тела переносится в результат без изменений; заменяются только специальные
/// поля. Структурно рендерер знает лишь два поля — <c>FORMAT</c> и <c>TABLE</c>, —
/// остальные передаёт источнику значений. Так добавление функции не требует правки
/// рендерера, а ТЗ прямо предупреждает, что список будет расширяться.
/// </remarks>
public sealed class TemplateRenderer
{
    private const string FormatField = "FORMAT";
    private const string TableField = "TABLE";
    private const string IndentField = "INDENT";

    private readonly IValueResolver _resolver;

    public TemplateRenderer(IValueResolver resolver)
    {
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    }

    /// <summary>Собирает тело выходного файла в текст.</summary>
    public string Render(
        IReadOnlyList<TemplateNode> body,
        RenderContext context,
        List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(context);

        var sink = new TextSink(context.Settings.NewLine);
        RenderTo(sink, body, context, diagnostics);

        return sink.ToString();
    }

    /// <summary>
    /// Собирает тело шаблона в заданный приёмник.
    /// </summary>
    /// <remarks>
    /// Текст тела переносится как есть, заменяются только специальные поля. Переводы
    /// строк разбиваются здесь, а не в приёмнике: для книги Excel это переход
    /// на следующую строку листа, а не символ в ячейке.
    /// </remarks>
    public void RenderTo(
        IOutputSink sink,
        IReadOnlyList<TemplateNode> body,
        RenderContext context,
        List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(diagnostics);

        foreach (var node in body)
        {
            switch (node)
            {
                case TextNode text:
                    WriteLines(sink, text.Text);
                    break;

                case CallNode call:
                    WriteCall(sink, call, context, diagnostics);
                    break;
            }
        }
    }

    /// <summary>Вычисляет одно поле в текст — для имени файла и имени листа.</summary>
    public string RenderCall(CallNode call, RenderContext context, List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(context);

        var sink = new TextSink(context.Settings.NewLine);
        WriteCall(sink, call, context, diagnostics);

        return sink.ToString();
    }

    /// <summary>Пишет одно специальное поле в приёмник.</summary>
    private void WriteCall(IOutputSink sink, CallNode call, RenderContext context, List<Diagnostic> diagnostics)
    {
        if (string.Equals(call.Name, TableField, StringComparison.Ordinal))
        {
            WriteTable(sink, call, context, diagnostics);
            return;
        }

        // Отступ сам по себе: годится там, где у поля своего отступа нет, —
        // перед обычным текстом, перед встроенной функцией, в пустой ячейке.
        if (string.Equals(call.Name, IndentField, StringComparison.Ordinal))
        {
            if (ReadIndent(call, diagnostics) is { } columns)
            {
                sink.Indent(columns);
            }

            return;
        }

        // Отступ относится к выводу, а не к значению, поэтому его расставляет
        // рендерер, а не источник значений.
        var indent = FieldIndent.Of(call);

        if (indent > 0)
        {
            sink.Indent(indent);
        }

        Write(sink, Evaluate(call, context, diagnostics), format: null);
    }

    /// <summary>
    /// Пишет вычисленное значение: пару — приёмнику как пару, остальное — текстом.
    /// </summary>
    private static void Write(IOutputSink sink, ResolvedValue value, string? format)
    {
        if (value.Second is not { } second)
        {
            sink.Text(value.Text);
            return;
        }

        sink.Pair(value.Text, value.Number, second.Text, second.Number, format);
    }

    /// <summary><c>INDENT(число)</c> — число столбцов; при ошибке возвращает null.</summary>
    private static int? ReadIndent(CallNode call, List<Diagnostic> diagnostics)
    {
        if (call.Arguments.Count == 1
            && call.Arguments[0] is NumberArgument number
            && number.Value >= 0
            && number.Value == Math.Floor(number.Value))
        {
            return (int)number.Value;
        }

        diagnostics.Add(Diagnostic.Error(
            DiagnosticCode.ExpectedArgument,
            $"Поле {IndentField} принимает одно целое число — отступ в столбцах.",
            call.Span));

        return null;
    }

    /// <summary>Разбивает текст шаблона на строки: перевод строки — это конец строки.</summary>
    private static void WriteLines(IOutputSink sink, string text)
    {
        var start = 0;

        for (var index = 0; index < text.Length; index++)
        {
            var symbol = text[index];

            if (symbol != '\r' && symbol != '\n')
            {
                continue;
            }

            sink.Text(text[start..index]);
            sink.EndRow();

            if (symbol == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
            {
                index++;
            }

            start = index + 1;
        }

        sink.Text(text[start..]);
    }

    private ResolvedValue Evaluate(CallNode call, RenderContext context, List<Diagnostic> diagnostics)
    {
        if (string.Equals(call.Name, FormatField, StringComparison.Ordinal))
        {
            return EvaluateFormat(call, context, diagnostics);
        }

        return _resolver.Resolve(call, context);
    }

    /// <summary>
    /// <c>FORMAT(строка формата, значение)</c>. Форматировать можно только число:
    /// если значение им не является — как заглушка-описание, — поле описывает само себя.
    /// </summary>
    private ResolvedValue EvaluateFormat(CallNode call, RenderContext context, List<Diagnostic> diagnostics)
    {
        var arguments = FieldIndent.Without(call);

        if (arguments.Count != 2)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Поле {FormatField} принимает два аргумента: строку формата и значение."
                    + FieldIndent.Hint(FormatField),
                call.Span));

            return _resolver.Resolve(call, context);
        }

        if (arguments[0] is not StringArgument format)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Первым аргументом {FormatField} должна быть строка формата.",
                arguments[0].Span));

            return _resolver.Resolve(call, context);
        }

        var value = EvaluateArgument(arguments[1], context, diagnostics);

        // У пары чисел два, а строка формата одна и применяется к значению целиком:
        // молча отформатировать первое и потерять второе — худший из исходов.
        if (value.Second is not null)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Значение внутри {FormatField} даёт две составляющие; "
                    + "формат задают каждой из них отдельно либо четвёртым аргументом TABLE.",
                arguments[1].Span));

            return ResolvedValue.Unset(context.Settings.UnsetText);
        }

        // Незаданное значение форматированию не подлежит: оно выводится словами
        // (ТЗ п. 4.4.7). Строка формата тут ни при чём — форматировать нечего.
        if (value.IsUnset || value.Number is { } missing && double.IsNaN(missing))
        {
            return ResolvedValue.Unset(context.Settings.UnsetText);
        }

        return value.Number is { } number
            ? ResolvedValue.FromNumber(number, number.ToString(format.Value, context.Settings.NumberFormat))
            : _resolver.Resolve(call, context);
    }

    private ResolvedValue EvaluateArgument(Argument argument, RenderContext context, List<Diagnostic> diagnostics) =>
        argument switch
        {
            CallArgument call => Evaluate(call.Call, context, diagnostics),
            StringArgument text => ResolvedValue.FromText(text.Value),
            NumberArgument number => ResolvedValue.FromNumber(
                number.Value,
                number.Value.ToString(context.Settings.NumberFormat)),
            IdentifierArgument identifier => ResolvedValue.FromText(identifier.Name),
            _ => ResolvedValue.FromText(string.Empty),
        };

    /// <summary>
    /// <c>TABLE(колонки, строки, функция, формат, разделитель)</c> — единственное поле,
    /// порождающее сетку, а не одно значение.
    /// </summary>
    private void WriteTable(IOutputSink sink, CallNode call, RenderContext context, List<Diagnostic> diagnostics)
    {
        if (call.Arguments.Count != 5)
        {
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCode.ExpectedArgument,
                $"Поле {TableField} принимает пять аргументов: заголовки колонок, "
                    + "заголовки строк, функцию данных, формат и разделитель ячеек.",
                call.Span));

            sink.Text(_resolver.Resolve(call, context).Text);
            return;
        }

        var columnAxis = ReadAxis(call.Arguments[0]);
        var rowAxis = ReadAxis(call.Arguments[1]);

        if (columnAxis is null || rowAxis is null)
        {
            // Имена осей проверяет SemanticValidator; здесь просто нечего рисовать.
            sink.Text(_resolver.Resolve(call, context).Text);
            return;
        }

        // Разделитель ячеек задаётся пятым аргументом: у разных таблиц одного
        // файла он может различаться, поэтому в заголовок шаблона его не выносят.
        var delimiter = ArgumentText(call.Arguments[4]);
        var function = ArgumentText(call.Arguments[2]);
        var format = call.Arguments[3] as StringArgument;

        var columns = _resolver.AxisLength(columnAxis.Value, context);
        var rows = _resolver.AxisLength(rowAxis.Value, context);

        // Парная функция занимает по два столбца на колонку оси, поэтому строка
        // заголовков разрежается пустыми ячейками: подпись обязана стоять над той
        // половиной, где записана действительная часть.
        var paired = _resolver.IsPairFunction(function);

        sink.BeginTable(delimiter);

        // Строка заголовков: значения оси колонок приходят из данных, вписать их
        // в шаблон вручную нельзя, поэтому их печатает сама таблица. В ячейке на
        // пересечении заголовков стоят единицы измерения колонок и строк.
        sink.Cell(_resolver.TableCorner(columnAxis.Value, rowAxis.Value, context), null, null);

        for (var column = 0; column < columns; column++)
        {
            sink.Cell(_resolver.AxisHeader(columnAxis.Value, column, context), null, null);

            if (paired)
            {
                sink.Cell(string.Empty, null, null);
            }
        }

        for (var row = 0; row < rows; row++)
        {
            // Конец строки ставится перед строкой, а не после: после последней
            // строки таблицы его быть не должно — его поставит сам шаблон.
            sink.EndRow();
            sink.Cell(_resolver.AxisHeader(rowAxis.Value, row, context), null, null);

            for (var column = 0; column < columns; column++)
            {
                var value = _resolver.Cell(function, columnAxis.Value, column, rowAxis.Value, row, context);

                WriteCell(sink, value, format, context);
            }
        }

        sink.EndTable();
    }

    /// <summary>
    /// Пишет ячейку таблицы, применяя формат четвёртого аргумента <c>TABLE</c>.
    /// </summary>
    /// <remarks>
    /// Формат применяется к каждой составляющей пары: у действительной и мнимой
    /// частей он один и тот же — это одна и та же величина.
    /// </remarks>
    private static void WriteCell(
        IOutputSink sink,
        ResolvedValue value,
        StringArgument? format,
        RenderContext context)
    {
        if (value.Second is { } second)
        {
            sink.Pair(
                Formatted(value.Text, value.Number, value.IsUnset, format, context),
                Number(value.Number, value.IsUnset, format),
                Formatted(second.Text, second.Number, second.IsUnset, format, context),
                Number(second.Number, second.IsUnset, format),
                format?.Value);

            return;
        }

        if (!value.IsUnset && value.Number is { } number && format is not null)
        {
            sink.Cell(number.ToString(format.Value, context.Settings.NumberFormat), number, format.Value);
            return;
        }

        sink.Cell(value.Text, null, null);
    }

    /// <summary>Представление значения ячейки: по формату, если он применим.</summary>
    private static string Formatted(
        string text,
        double? number,
        bool isUnset,
        StringArgument? format,
        RenderContext context) =>
        !isUnset && number is { } value && format is not null
            ? value.ToString(format.Value, context.Settings.NumberFormat)
            : text;

    /// <summary>Число ячейки — только там, где оно и выводится числом.</summary>
    private static double? Number(double? number, bool isUnset, StringArgument? format) =>
        !isUnset && format is not null ? number : null;

    private static Dimensions? ReadAxis(Argument argument)
    {
        var name = argument switch
        {
            StringArgument text => text.Value,
            IdentifierArgument identifier => identifier.Name,
            _ => null,
        };

        return name is not null && Enum.TryParse<Dimensions>(name, ignoreCase: false, out var axis)
            ? axis
            : null;
    }

    private static string ArgumentText(Argument argument) => argument switch
    {
        StringArgument text => text.Value,
        IdentifierArgument identifier => identifier.Name,
        NumberArgument number => number.Text,
        CallArgument call => CallText.Format(call.Call),
        _ => string.Empty,
    };

}
