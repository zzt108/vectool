using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;
using Shouldly;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class RecentFileRegistrationsTests
{
    private const string FilePath = @"C:\out\notes.md";

    private static readonly DateTimeOffset Time = new(2026, 12, 16, 9, 5, 0, TimeSpan.FromHours(2));

    private IWatchedFileSystem _files = null!;

    [SetUp]
    public void SetUp()
    {
        _files = Substitute.For<IWatchedFileSystem>();
        _files.GetLength(FilePath).Returns(42);
    }

    private RecentFileRegistration Create(RecentFileType? type = null) =>
        RecentFileRegistrations.Create(_files, FilePath, new[] { @"C:\src" }, Time, type);

    [Test]
    public void Create_NoType_TypeMappedFromName() =>
        Create().FileType.ShouldBe(RecentFileType.Unknown.MapExtensionToType(".md", "notes.md"));

    [Test]
    public void Create_GivenType_Kept() => Create(RecentFileType.Unknown).FileType.ShouldBe(RecentFileType.Unknown);

    [Test]
    public void Create_ReadsLength() => Create().FileSizeBytes.ShouldBe(42);

    [Test]
    public void Create_UnreadableLength_Zero()
    {
        _files.GetLength(FilePath).Throws(new IOException("locked"));

        Create().FileSizeBytes.ShouldBe(0);
    }

    [Test]
    public void Create_TimeStoredAsUtc()
    {
        var registration = Create();

        registration.GeneratedAtUtc.ShouldBe(new DateTime(2026, 12, 16, 7, 5, 0, DateTimeKind.Utc));
        registration.GeneratedAtUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }
}
