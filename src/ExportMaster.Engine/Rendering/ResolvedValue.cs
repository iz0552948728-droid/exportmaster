namespace ExportMaster.Engine.Rendering;

/// <summary>
/// Значение, подставляемое вместо специального поля.
/// </summary>
/// <param name="Text">Текст для вставки в выходной файл.</param>
/// <param name="Number">
/// Числовое значение, если оно известно. Нужно полю <c>FORMAT</c>: форматировать
/// можно только число, а заглушка-описание числом не является.
/// </param>
/// <param name="IsUnset">
/// Значения нет: в файле на его месте <c>NaN</c>, <c>255</c> или <c>−1</c>. Такое
/// значение не форматируется, а выводится словами (ТЗ п. 4.4.7), поэтому отличать
/// его от «не числа» приходится явно.
/// </param>
/// <param name="Second">
/// Вторая составляющая значения, если функция даёт пару, — мнимая часть у
/// <c>REIM</c>. У обычных функций её нет.
/// </param>
public readonly record struct ResolvedValue(
    string Text,
    double? Number = null,
    bool IsUnset = false,
    ValuePart? Second = null)
{
    /// <summary>Значение без числа — только текст.</summary>
    public static ResolvedValue FromText(string text) => new(text);

    /// <summary>Числовое значение с уже подготовленным представлением.</summary>
    public static ResolvedValue FromNumber(double number, string text) => new(text, number);

    /// <summary>Значения нет; текст задаётся настройками выходного файла.</summary>
    public static ResolvedValue Unset(string text) => new(text, null, true);

    /// <summary>
    /// Пара значений: первое остаётся самим значением, второе прикладывается к нему.
    /// </summary>
    /// <remarks>
    /// Пара — свойство значения, а не вывода: как её записать (через косую черту
    /// или в соседний столбец), решает приёмник.
    /// </remarks>
    public static ResolvedValue Pair(ResolvedValue first, ResolvedValue second) =>
        new(first.Text, first.Number, first.IsUnset, new ValuePart(second.Text, second.Number, second.IsUnset));
}

/// <summary>
/// Вторая составляющая значения.
/// </summary>
/// <remarks>
/// Отдельный тип, а не второе <see cref="ResolvedValue"/>: структура не может
/// содержать саму себя, а третьей составляющей у величин не бывает.
/// </remarks>
/// <param name="Text">Текст для вставки в выходной файл.</param>
/// <param name="Number">Числовое значение, если оно известно.</param>
/// <param name="IsUnset">Значения нет.</param>
public readonly record struct ValuePart(string Text, double? Number = null, bool IsUnset = false);
