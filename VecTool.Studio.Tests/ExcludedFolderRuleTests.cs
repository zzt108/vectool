using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels.RecentFiles;

namespace VecTool.Studio.Tests;

[TestFixture]
public class ExcludedFolderRuleTests
{
    private static readonly string[] Names = { "bin" };

    [Test]
    public void IsExcludedName_CaseIgnored() => ExcludedFolderRule.IsExcludedName("BIN", Names).ShouldBeTrue();

    [TestCase(@"C:\w\Bin\a.md", true)]
    [TestCase(@"C:\w\sub\bin\a.md", true)]
    [TestCase(@"C:\w\a.md", false)]
    [TestCase(@"C:\w\sub\bin", false)]
    public void IsUnderExcludedFolder_FolderSegmentsBelowRoot(string path, bool expected) =>
        ExcludedFolderRule.IsUnderExcludedFolder(@"C:\w", path, Names).ShouldBe(expected);

    [Test]
    public void IsUnderExcludedFolder_ExcludedSegmentAboveRoot_Ignored() =>
        ExcludedFolderRule.IsUnderExcludedFolder(@"C:\bin\w", @"C:\bin\w\a.md", Names).ShouldBeFalse();
}
