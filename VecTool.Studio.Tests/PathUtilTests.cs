using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels.RecentFiles;

namespace VecTool.Studio.Tests;

[TestFixture]
public class PathUtilTests
{
    // ---- Path.Util

    [Test]
    public void PathUtil_CaseAndTrailingSeparator_NormalizeEqual()
    {
        PathUtil.TryNormalize(@"C:\a\b\")!.ShouldBe(PathUtil.TryNormalize(@"c:\A\B"), StringCompareShould.IgnoreCase);
    }

    [TestCase(@"C:\a\b", @"C:\a\b", true)]
    [TestCase(@"C:\a\b\x.md", @"c:\A\B\", true)]
    [TestCase(@"C:\a\bc", @"C:\a\b", false)]
    [TestCase(@"C:\a", @"C:\", true)]
    [TestCase(@"\\server\share\x", @"\\server\share", true)]
    [TestCase(@"a\b", @"C:\a", false)]
    [TestCase("", @"C:\a", false)]
    [TestCase(@"C:\a", "", false)]
    public void PathUtil_IsUnderOrEqual(string path, string root, bool expected)
    {
        PathUtil.IsUnderOrEqual(path, root).ShouldBe(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    [TestCase(@"relative\x")]
    [TestCase("C:\\a\0b")]
    public void PathUtil_EmptyRelativeOrInvalid_Null(string? path)
    {
        PathUtil.TryNormalize(path).ShouldBeNull();
    }

    [Test]
    public void PathUtil_EnvironmentVariable_ExpandedOnNormalize()
    {
        var appData = Environment.GetEnvironmentVariable("APPDATA")!;

        PathUtil.TryNormalize(@"%APPDATA%\x\").ShouldBe(Path.Combine(appData, "x"));
        PathUtil.IsUnderOrEqual(Path.Combine(appData, "x", "a.md"), @"%APPDATA%\x").ShouldBeTrue();
    }

    private static readonly (string Name, string? Value)[] Vars =
    {
        ("LOCALAPPDATA", @"C:\Users\zzt\AppData\Local"),
        ("APPDATA", @"C:\Users\zzt\AppData\Roaming"),
        ("USERPROFILE", @"C:\Users\zzt"),
        ("EMPTY", null),
    };

    [TestCase(@"C:\Users\zzt\AppData\Roaming\VecTool\Watched", @"%APPDATA%\VecTool\Watched")]
    [TestCase(@"c:\users\ZZT\appdata\roaming\VecTool\", @"%APPDATA%\VecTool")]
    [TestCase(@"C:\Users\zzt\AppData\Local\Temp", @"%LOCALAPPDATA%\Temp")]
    [TestCase(@"C:\Users\zzt\source\repo", @"%USERPROFILE%\source\repo")]
    [TestCase(@"C:\Users\zzt\AppData\Roaming", @"%APPDATA%")]
    [TestCase(@"C:\Users\zztx\docs", @"C:\Users\zztx\docs")]
    [TestCase(@"D:\work", @"D:\work")]
    [TestCase(@"relative\x", @"relative\x")]
    public void PathUtil_ContractKnownFolders(string path, string expected)
    {
        PathUtil.ContractKnownFolders(path, Vars).ShouldBe(expected);
    }
}
