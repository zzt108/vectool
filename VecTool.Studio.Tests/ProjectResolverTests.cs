using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.RecentFiles;

namespace VecTool.Studio.Tests;

[TestFixture]
public class ProjectResolverTests
{
    private readonly Dictionary<string, VectorStoreConfig> _profiles = new()
    {
        // Declared out of name order on purpose.
        ["Z"] = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\z", @"C:\shared" } },
        ["A"] = new VectorStoreConfig
        {
            FolderPaths = new List<string> { @"C:\a", @"C:\shared" },
            WatchedFolders = new List<string> { @"C:\watched" },
        },
    };

    private string? Resolve(string filePath, params string[] sources) =>
        ProjectResolver.Resolve(
            new RecentFileInfo(filePath, DateTimeOffset.Now, RecentFileType.Unknown, sources.ToList(), 0),
            _profiles);

    // ---- Project.Resolve

    [TestCase(@"C:\out\x.md", @"C:\z", "Z")]           // source = FolderPaths
    [TestCase(@"C:\out\x.md", @"C:\watched\sub", "A")] // source under a watched folder
    [TestCase(@"C:\out\x.md", @"C:\shared", "A")]      // two match -> first by name
    [TestCase(@"C:\watched\x.md", @"C:\z", "Z")]       // export by Z into A's watched folder
    public void Resolve_BySourceFolder(string filePath, string source, string expected)
    {
        Resolve(filePath, source).ShouldBe(expected);
    }

    [Test]
    public void Resolve_ExportFolderWinsOverWatchedRootOfAnotherProfile()
    {
        // "A" (first by name) watches C:\watched; the file was exported from Z's folder into it.
        Resolve(@"C:\watched\x.md", @"C:\z", @"C:\watched").ShouldBe("Z");
    }

    [Test]
    public void Create_InvalidRoot_IsIgnored()
    {
        var profiles = new Dictionary<string, VectorStoreConfig>
        {
            ["A"] = new VectorStoreConfig { FolderPaths = new List<string> { "", @"relative\dir", @"C:\a" } },
        };
        var file = new RecentFileInfo(@"C:\out\x.md", DateTimeOffset.Now, RecentFileType.Unknown, new List<string> { @"C:\a\sub", "bad" }, 0);

        ProjectResolver.Create(profiles).Resolve(file).ShouldBe("A");
        ProjectResolver.Create(profiles).Resolve(
            new RecentFileInfo(@"C:\out\x.md", DateTimeOffset.Now, RecentFileType.Unknown, new List<string> { @"relative\dir" }, 0))
            .ShouldBeNull();
    }

    [TestCase(@"C:\out\x.md", @"C:\z")]
    [TestCase(@"C:\out\x.md", @"C:\watched\sub")]
    [TestCase(@"C:\out\x.md", @"C:\shared")]
    [TestCase(@"C:\watched\x.md", @"C:\z")]
    [TestCase(@"C:\watched\x.md", null)]
    [TestCase(@"C:\other\x.md", null)]
    public void InstanceResolve_EqualsStaticResolve(string filePath, string? source)
    {
        var file = new RecentFileInfo(filePath, DateTimeOffset.Now, RecentFileType.Unknown, source is null ? new List<string>() : new List<string> { source }, 0);

        ProjectResolver.Create(_profiles).Resolve(file).ShouldBe(ProjectResolver.Resolve(file, _profiles));
    }

    [TestCase(@"C:\watched\x.md", "A")] // no sources, file under a watched folder
    [TestCase(@"C:\a\x.md", null)]      // file under an exported folder only
    [TestCase(@"C:\other\x.md", null)]  // no match
    public void Resolve_WithoutSourceFolders(string filePath, string? expected)
    {
        Resolve(filePath).ShouldBe(expected);
    }
}
