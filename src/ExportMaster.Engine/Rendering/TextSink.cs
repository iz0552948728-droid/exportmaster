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

    /// <summary>
    /// Чем разделяются составляющие пары там, где столбцов нет.
    /// </summary>
    /// <remarks>
    /// В сплошном тексте соседней ячейки не существует, поэтому действительная
    /// и мнимая части пишутся подряд через косую черту — как их принято писать
    /// в отчётах от руки.
    /// </remarks>
    public const string PairSeparator = "/";

    private readonly StringBuilder _builder = new();
    private readonly string _newLine;
    private readonly bool _columns;

    private string? _delimiter;
    private bool _rowStarted;

    /// <param name="newLine">Перевод строки выходного файла.</param>
    /// <param name="columns">
    /// Файл делится на столбцы разделителем — csv. Тогда пара значений занимает
    /// два столбца, как в книге Excel; в сплошном тексте (txt) — одно место,
    /// а составляющие разделяет косая черта.
    /// </param>
    public TextSink(string newLine, bool columns = false)
    {
        _newLine = newLine ?? throw new ArgumentNullException(nameof(newLine));
        _columns = columns;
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

    public void Pair(string first, double? firstNumber, string second, double? secondNumber, string? format)
    {
        // Внутри таблицы столбцы уже разделены пятым аргументом TABLE, вне её —
        // тем же символом, что и отступ, но только если файл вообще про столбцы.
        if (_delimiter is not null)
        {
            Cell(first, firstNumber, format);
            Cell(second, secondNumber, format);
            return;
        }

        AppendNormalized(first ?? string.Empty);
        _builder.Append(_columns ? IndentSeparator : PairSeparator);
        AppendNormalized(second ?? string.Empty);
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
