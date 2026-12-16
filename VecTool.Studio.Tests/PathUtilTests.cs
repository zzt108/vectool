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
}
