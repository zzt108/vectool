using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels.RecentFiles;

namespace VecTool.Studio.Tests;

[TestFixture]
public class ColumnWidthStateTests
{
    private static readonly string[] Headers = { "Type", "File", "Size", "Project" };

    [Test]
    public void ToApply_OnlyKnownNonFillWideEnoughColumns()
    {
        var saved = new Dictionary<string, int> { ["Type"] = 200, ["File"] = 500, ["Foo"] = 50, ["Size"] = 5, ["Project"] = 0 };

        var result = ColumnWidthState.ToApply(saved, Headers);

        result.ShouldBe(new Dictionary<string, int> { ["Type"] = 200 });
    }

    [Test]
    public void ToSave_SkipsFillColumnAndUnusableWidths_RoundsToWholePixels()
    {
        var columns = new (string, double)[]
        {
            ("Type", 120.6), ("File", 480), ("Size", 0), ("Project", double.NaN), ("Date", 19.9), ("Extra", double.PositiveInfinity), ("Name", 20),
        };

        var result = ColumnWidthState.ToSave(columns);

        result.ShouldBe(new Dictionary<string, int> { ["Type"] = 121, ["Name"] = 20 });
    }
}
