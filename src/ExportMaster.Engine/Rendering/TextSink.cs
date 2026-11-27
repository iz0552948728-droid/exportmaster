using System.Text;

namespace ExportMaster.Engine.Rendering;

/// <summary>
/// Складывает вывод в текст: csv, txt и прочее, где столбцы разделяются символом.
/// </summary>
public sealed class TextSink : IOutputSink
{
    /// <summary>
    /// Чем изображается отступ в текстовом файле.
    /// </summary>
    /// <remarks>
    /// Отдельной директивы для этого не заводили: у табличной подстановки разделитель
    /// свой, пятым аргументом, а шапке хватает точки с запятой. Если однажды понадобится
    /// другой символ — появится директива заголовка, и значение придёт оттуда.
    /// </remarks>
    public const string IndentSeparator = ";";

    private readonly StringBuilder _builder = new();
    private readonly string _newLine;

    private string? _delimiter;
    private bool _rowStarted;

    public TextSink(string newLine)
    {
        _newLine = newLine ?? throw new ArgumentNullException(nameof(newLine));
    }

    /// <summary>Собранный текст.</summary>
    public override string ToString() => _builder.ToString();

    public void Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        AppendNormalized(text);
    }

    public void Indent(int columns)
    {
        for (var column = 0; column < columns; column++)
        {
            _builder.Append(IndentSeparator);
        }
    }

    public void EndRow()
    {
        _builder.Append(_newLine);
        _rowStarted = false;
    }

    public void BeginTable(string delimiter)
    {
        _delimiter = delimiter;
        _rowStarted = false;
    }

    public void Cell(string text, double? number, string? format)
    {
        _ = number;
        _ = format;

        if (_rowStarted)
        {
            _builder.Append(_delimiter);
        }

        _rowStarted = true;
        AppendNormalized(text ?? string.Empty);
    }

    public void EndTable()
    {
        _delimiter = null;
        _rowStarted = false;
    }

    /// <summary>
    /// Приводит переводы строк к выбранному виду. Шаблон мог быть сохранён в редакторе
    /// с любым соглашением, а результат должен быть предсказуем.
    /// </summary>
    private void AppendNormalized(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            var symbol = text[index];

            if (symbol == '\r')
            {
                _builder.Append(_newLine);

                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                continue;
            }

            if (symbol == '\n')
            {
                _builder.Append(_newLine);
                continue;
            }

            _builder.Append(symbol);
        }
    }
}
