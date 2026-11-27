namespace ExportMaster.Engine.Rendering;

/// <summary>
/// Приёмник того, что насчитал рендерер.
/// </summary>
/// <remarks>
/// Шаблон один, а выходных форм две: текстовый файл и книга Excel. Разница между
/// ними — только в том, как записать ячейку и переход к следующей; само вычисление
/// полей и построение таблицы от формы не зависят. Поэтому рендерер пишет не в строку,
/// а сюда, а склейкой занимаются <see cref="TextSink"/> и <see cref="GridSink"/>.
/// </remarks>
public interface IOutputSink
{
    /// <summary>Свободный текст тела шаблона — продолжение текущей ячейки.</summary>
    void Text(string text);

    /// <summary>Отступ на заданное число столбцов перед следующим значением.</summary>
    void Indent(int columns);

    /// <summary>Конец строки.</summary>
    void EndRow();

    /// <summary>
    /// Начало табличной подстановки: дальше значения идут ячейками, разделёнными
    /// заданным символом.
    /// </summary>
    void BeginTable(string delimiter);

    /// <summary>
    /// Ячейка таблицы.
    /// </summary>
    /// <param name="text">Готовое представление значения.</param>
    /// <param name="number">Само число, если значение числовое.</param>
    /// <param name="format">Строка формата из шаблона, если она задана.</param>
    void Cell(string text, double? number, string? format);

    /// <summary>Конец табличной подстановки.</summary>
    void EndTable();
}
