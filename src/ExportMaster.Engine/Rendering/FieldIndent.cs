using ExportMaster.Core;
using ExportMaster.Template.Parsing.Ast;

namespace ExportMaster.Engine.Rendering;

/// <summary>
/// Необязательный последний аргумент поля — отступ на столько столбцов.
/// </summary>
/// <remarks>
/// Нужен шапке отчёта: значения надо расставить по столбцам, а не сваливать
/// в первый. В книге Excel это пустые ячейки перед значением, в текстовом файле —
/// столько же разделителей, то есть ровно то, что автор шаблона написал бы руками
/// как <c>;;;</c>.
/// </remarks>
public static class FieldIndent
{
    /// <summary>Поля, у которых отступ предусмотрен, и их собственное число аргументов.</summary>
    private static readonly Dictionary<string, int> Arity = new(StringComparer.Ordinal)
    {
        ["FIELD"] = 1,
        ["VALUE"] = 8,
        ["GROUPVALUE"] = 1,
        ["FORMAT"] = 2,
    };

    /// <summary>Отступ, заданный полем; ноль, если его нет.</summary>
    public static int Of(CallNode call)
    {
        ArgumentNullException.ThrowIfNull(call);

        return Present(call) ? (int)((NumberArgument)call.Arguments[^1]).Value : 0;
    }

    /// <summary>Аргументы поля без отступа — то, что поле ожидает от автора шаблона.</summary>
    public static IReadOnlyList<Argument> Without(CallNode call)
    {
        ArgumentNullException.ThrowIfNull(call);

        return Present(call) ? call.Arguments.Take(call.Arguments.Count - 1).ToArray() : call.Arguments;
    }

    /// <summary>Отступ у поля задан.</summary>
    public static bool IsPresent(CallNode call)
    {
        ArgumentNullException.ThrowIfNull(call);

        return Present(call);
    }

    /// <summary>Поле вообще умеет отступ.</summary>
    public static bool Allows(string field) => Arity.ContainsKey(field);

    /// <summary>Описание допустимой записи — для сообщений об ошибках.</summary>
    public static string Hint(string field) =>
        Arity.ContainsKey(field) ? " Последним аргументом можно добавить отступ в столбцах." : string.Empty;

    private static bool Present(CallNode call) =>
        Arity.TryGetValue(call.Name, out var arity)
            && call.Arguments.Count == arity + 1
            && call.Arguments[^1] is NumberArgument;

    /// <summary>Число осей: столько индексов ожидает поле <c>VALUE</c>.</summary>
    static FieldIndent()
    {
        Arity["VALUE"] = Enum.GetValues<Dimensions>().Length;
    }
}
