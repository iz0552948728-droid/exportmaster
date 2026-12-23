using System.Numerics;

namespace ExportMaster.Engine.Data;

/// <summary>
/// Величины, извлекаемые из комплексного значения.
/// </summary>
/// <remarks>
/// Состав будет задан перечислением на стороне заказчика разработки. Пока здесь
/// только то, что встречается в примерах ТЗ, плюс очевидные соседи.
/// </remarks>
public static class QuantityFunctions
{
    /// <summary>Известно ли имя величины.</summary>
    public static bool IsKnown(string name) =>
        name is "AMP" or "MAG" or "PHASE" or "RE" or "IM" or "REIM";

    /// <summary>
    /// Даёт ли величина обе составляющие комплексного числа сразу.
    /// </summary>
    /// <remarks>
    /// Такая величина занимает два столбца, поэтому её приходится знать и выводу:
    /// заголовок колонки должен стоять над первым из них.
    /// </remarks>
    public static bool IsPair(string name) => name is "REIM";

    /// <summary>
    /// Обе составляющие комплексного числа; для непарной величины — <c>null</c>.
    /// </summary>
    public static (double First, double Second)? EvaluatePair(string name, Complex value) =>
        IsPair(name) ? (value.Real, value.Imaginary) : null;

    /// <summary>Вычисляет величину; для неизвестного имени возвращает <c>null</c>.</summary>
    public static double? Evaluate(string name, Complex value) => name switch
    {
        // В примере ТЗ п. 4.4.3.3 результат AMP подписан «дБ», поэтому логарифм
        // входит в саму функцию. Линейный модуль доступен отдельно как MAG.
        "AMP" => 20 * Math.Log10(value.Magnitude),
        "MAG" => value.Magnitude,
        "PHASE" => value.Phase * 180 / Math.PI,
        "RE" => value.Real,
        "IM" => value.Imaginary,
        _ => null,
    };
}
