using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels.RecentFiles.IO;

namespace VecTool.Studio.Tests;

[TestFixture]
public class WatchedFileSystemNetworkPathTests
{
    private readonly WatchedFileSystem _fs = new(NullLogger<WatchedFileSystem>.Instance);

    [TestCase(@"\\server\share\a.md")]
    [TestCase(@"\\?\UNC\server\share\a.md")]
    [TestCase("//server/share/a.md")]
    [TestCase(@"\\server/share\a.md")]
    [TestCase("//?/UNC/server/share/a.md")]
    public void IsNetworkPath_Unc_True(string path) => _fs.IsNetworkPath(path).ShouldBeTrue();

    [TestCase(@"C:\a.md")]
    [TestCase(@"\\?\C:\a.md")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(@"rel\a.md")]
    [TestCase("a\0b")]
    [TestCase("\0:\\a.md")]
    public void IsNetworkPath_LocalOrInvalid_False(string path) => _fs.IsNetworkPath(path).ShouldBeFalse();
}
