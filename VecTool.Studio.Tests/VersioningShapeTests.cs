using System.Reflection;
using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels;

namespace VecTool.Studio.Tests;

[TestFixture]
public class VersioningShapeTests
{
    // Same Directory.Build.props scheme as the VecTool.Studio app assembly.
    private static readonly Assembly Target = typeof(ShellUiSink).Assembly;

    [Test]
    public void FileVersion_FollowsMajorPlanBuildTimeShape()
    {
        var fileVersion = Target.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
        fileVersion.ShouldNotBeNull();

        var parts = fileVersion.Split('.');
        parts.Length.ShouldBe(4);

        var numbers = new int[4];
        for (var i = 0; i < parts.Length; i++)
        {
            int.TryParse(parts[i], out numbers[i]).ShouldBeTrue($"'{parts[i]}' in {fileVersion} is not numeric");
        }

        var dayOfYear = numbers[2] % 1000;
        dayOfYear.ShouldBeInRange(1, 366);

        var hour = numbers[3] / 100;
        var minute = numbers[3] % 100;
        hour.ShouldBeInRange(0, 23);
        minute.ShouldBeInRange(0, 59);
    }

    [Test]
    public void AssemblyVersion_IsMajorOnly_AndMatchesFileVersion()
    {
        var assemblyVersion = Target.GetName().Version;
        var fileVersion = Target.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
        assemblyVersion.ShouldNotBeNull();
        fileVersion.ShouldNotBeNull();

        assemblyVersion.ShouldBe(new Version(Version.Parse(fileVersion).Major, 0, 0, 0));
    }
}
