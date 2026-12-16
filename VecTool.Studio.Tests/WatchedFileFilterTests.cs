using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels.RecentFiles;

namespace VecTool.Studio.Tests;

[TestFixture]
public class WatchedFileFilterTests
{
    // ---- Watch.Filter

    [TestCase(null, "x.md", true)]
    [TestCase(null, "X.MD", true)]
    [TestCase("", "a.xml", true)]
    [TestCase(null, "a.txt", false)]
    [TestCase(null, "~$x.md", false)]
    [TestCase(null, "a.md.tmp", false)]
    [TestCase(null, ".~lock.md", false)]
    [TestCase("*.txt", "a.txt", true)]
    [TestCase("*.txt", "a.md", false)]
    [TestCase(" *.md ; *.txt ", "a.txt", true)]
    public void Matches(string? patterns, string name, bool expected)
    {
        new WatchedFileFilter(patterns).Matches(@"C:\w\" + name).ShouldBe(expected);
    }
}
