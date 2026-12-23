using System.Text;

namespace ExportMaster.Engine.Rendering;

/// <summary>
/// Складывает вывод в сетку ячеек — для книги Excel.
/// </summary>
public sealed class GridSink : IOutputSink
{
    private readonly List<IReadOnlyList<GridCell>> _rows = [];
    private readonly List<GridCell> _row = [];
    private readonly StringBuilder _cell = new();

    /// <summary>Собранные строки; последняя строка закрывается этим вызовом.</summary>
    public IReadOnlyList<IReadOnlyList<GridCell>> Rows()
    {
        Flush();

        if (_row.Count > 0)
        {
            _rows.Add(_row.ToArray());
            _row.Clear();
        }

        return _rows;
    }

    public void Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _cell.Append(text);
    }

    /// <summary>
    /// Отступ: текущая ячейка закрывается, и перед следующей встают пустые.
    /// </summary>
    public void Indent(int columns)
    {
        Flush();

        for (var column = 0; column < columns; column++)
        {
            _row.Add(new GridCell(string.Empty));
        }
    }

    public void EndRow()
    {
        Flush();
        _rows.Add(_row.ToArray());
        _row.Clear();
    }

    public void BeginTable(string delimiter)
    {
        // Разделитель — свойство текстового файла; в книге столбцы разделены сами собой.
        _ = delimiter;
        Flush();
    }

    public void Cell(string text, double? number, string? format)
    {
        Flush();
        _row.Add(new GridCell(text ?? string.Empty, number, format));
    }

    /// <summary>Пара значений: в книге это две соседние ячейки.</summary>
    public void Pair(string first, double? firstNumber, string second, double? secondNumber, string? format)
    {
        Cell(first, firstNumber, format);
        Cell(second, secondNumber, format);
    }

    public void EndTable()
    {
    }

    /// <summary>Закрывает накопленный текст как ячейку.</summary>
    private void Flush()
    {
        if (_cell.Length == 0)
        {
            return;
        }

        _row.Add(new GridCell(_cell.ToString()));
        _cell.Clear();
    }
}
