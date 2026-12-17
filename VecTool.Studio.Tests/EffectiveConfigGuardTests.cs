using NUnit.Framework;
using Shouldly;

namespace VecTool.Studio.Tests;

/// <summary>
/// Exports must use the effective config (global + presets + extras). The raw <c>CurrentConfig</c> holds the profile's
/// extras only, so using it in the export path would silently drop the global and preset exclusions.
/// </summary>
[TestFixture]
public class EffectiveConfigGuardTests
{
    [TestCase("ActionsViewModel.cs")]
    [TestCase("ActionRunner.cs")]
    public void ExportPath_DoesNotUseTheRawProfileConfig(string fileName)
    {
        var source = File.ReadAllText(Path.Combine(ViewModelsFolder(), fileName));

        source.ShouldNotContain("CurrentConfig");
    }

    private static string ViewModelsFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VecTool.sln")))
            {
                return Path.Combine(dir.FullName, "VecTool.Studio.ViewModels");
            }
        }

        throw new DirectoryNotFoundException("VecTool.sln not found above " + AppContext.BaseDirectory);
    }
}
