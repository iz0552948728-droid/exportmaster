namespace ExportMaster.Engine.Rendering;

/// <summary>
/// Одна ячейка листа.
/// </summary>
/// <param name="Text">Готовое представление значения.</param>
/// <param name="Number">
/// Само число, если значение числовое и его формат пригоден для Excel. Такие ячейки
/// записываются числами, а не текстом: иначе в книге нельзя ни просуммировать столбец,
/// ни построить по нему график.
/// </param>
/// <param name="Format">Формат числа в записи Excel.</param>
public readonly record struct GridCell(string Text, double? Number = null, string? Format = null);

/// <summary>Лист книги: имя и строки ячеек.</summary>
public sealed class SheetGrid
{
    public SheetGrid(string name, IReadOnlyList<IReadOnlyList<GridCell>> rows)
    {
        Name = name;
        Rows = rows;
    }

    /// <summary>Имя листа. Пусто, если лист в книге один.</summary>
    public string Name { get; }

    public IReadOnlyList<IReadOnlyList<GridCell>> Rows { get; }
}
