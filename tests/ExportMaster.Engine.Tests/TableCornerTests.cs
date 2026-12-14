using ExportMaster.Core;
using ExportMaster.Engine.Data;
using ExportMaster.Engine.Jobs;
using ExportMaster.Engine.Rendering;
using ExportMaster.Formats;

namespace ExportMaster.Engine.Tests;

/// <summary>
/// Угловая ячейка таблицы: единицы колонок и строк через косую черту.
/// </summary>
/// <remarks>
/// Образец от автора формата: сечение по двум лучам. Единицы объявлены
/// в описателях — безразмерные лучи и поляризация, герцы у частоты, градусы
/// у оси сбора данных.
/// </remarks>
public class TableCornerTests
{
    private static readonly string SamplePath = Path.Combine(AppContext.BaseDirectory, "samples", "aaa.mtx");

    private static RenderContext Context => new(new OutputSettings());

    private static MatrixValueResolver Resolver => new(MatrixReader.Read(SamplePath));

    [Fact]
    public void UnitsOfBothAxesAreSeparatedBySlash()
    {
        // Частота в герцах — приведённых к гигагерцам, — сбор данных по углу в градусах.
        Assert.Equal("ГГц/град", Resolver.TableCorner(Dimensions.FREQ, Dimensions.DATA, Context));
        Assert.Equal("град/ГГц", Resolver.TableCorner(Dimensions.DATA, Dimensions.FREQ, Context));
    }

    [Fact]
    public void AxisWithoutAUnitLeavesItsSideEmpty()
    {
        // У поляризации и у лучей единица объявлена безразмерной.
        Assert.Equal("/град", Resolver.TableCorner(Dimensions.POL1, Dimensions.DATA, Context));
        Assert.Equal("град/", Resolver.TableCorner(Dimensions.DATA, Dimensions.BEAM, Context));
    }

    [Fact]
    public void FrequencyIsLabelledByItsPrefixAndNotByTheDeclaredHertz()
    {
        // В описателе объявлены герцы, а значения приведены к гигагерцам —
        // подпись должна совпадать с тем, что написано в заголовках.
        Assert.Equal("ГГц/град", Resolver.TableCorner(Dimensions.FREQ, Dimensions.DATA, Context));
    }

    [Fact]
    public void CornerIsEmptyWhenNeitherAxisHasAUnit()
    {
        // Одинокая черта ничего не сообщает.
        Assert.Equal(string.Empty, Resolver.TableCorner(Dimensions.POL1, Dimensions.POL1, Context));
    }
}
