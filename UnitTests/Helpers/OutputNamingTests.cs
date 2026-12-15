using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Core.Helpers;

namespace UnitTests.Helpers
{
    [TestFixture]
    public class OutputNamingTests
    {
        [TestCase("my/profile", "my_profile")]
        [TestCase("a__b", "a_b")]
        [TestCase("  .x. ", "x")]
        [TestCase("feature/avalonia-parity-s1", "feature_avalonia-parity-s1")]
        public void SanitizeFileName_ReplacesAndTrims(string input, string expected)
        {
            OutputNaming.SanitizeFileName(input).ShouldBe(expected);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        [TestCase("___")]
        public void SanitizeFileName_BlankOrNothingLeft_ReturnsNull(string? input)
        {
            OutputNaming.SanitizeFileName(input).ShouldBeNull();
        }

        [Test]
        public void BuildBaseName_BlankParts_UseFallbacks()
        {
            OutputNaming.BuildBaseName(null, "  ").ShouldBe("default_unknown");
            OutputNaming.BuildBaseName("my/profile", "main").ShouldBe("my_profile_main");
        }

        [Test]
        public async Task GetCurrentBranchNameAsync_LookupReturnsBranch_ReturnsIt()
        {
            using var dir = new TempDir();
            var config = new VectorStoreConfig { FolderPaths = new List<string> { dir.Path } };

            var branch = await OutputNaming.GetCurrentBranchNameAsync(config, Substitute.For<ILogger>(), _ => Task.FromResult<string?>("main"));

            branch.ShouldBe("main");
        }

        [Test]
        public async Task GetCurrentBranchNameAsync_LookupReturnsBlank_ReturnsUnknown()
        {
            using var dir = new TempDir();
            var config = new VectorStoreConfig { FolderPaths = new List<string> { dir.Path } };

            var branch = await OutputNaming.GetCurrentBranchNameAsync(config, Substitute.For<ILogger>(), _ => Task.FromResult<string?>(" "));

            branch.ShouldBe("unknown");
        }

        [Test]
        public async Task GetCurrentBranchNameAsync_ProfileFoldersMissing_ReturnsUnknownWithoutAskingGit()
        {
            var config = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\does-not-exist-" + Guid.NewGuid().ToString("N") } };
            var asked = false;

            var branch = await OutputNaming.GetCurrentBranchNameAsync(config, Substitute.For<ILogger>(), _ =>
            {
                asked = true;
                return Task.FromResult<string?>("feature/vectool-own-branch");
            });

            branch.ShouldBe("unknown");
            asked.ShouldBeFalse();
        }

        [Test]
        public async Task GetCurrentBranchNameAsync_LookupThrows_ReturnsUnknownAndLogsWarning()
        {
            using var dir = new TempDir();
            var config = new VectorStoreConfig { FolderPaths = new List<string> { dir.Path } };
            var logger = Substitute.For<ILogger>();

            var branch = await OutputNaming.GetCurrentBranchNameAsync(config, logger, _ => throw new InvalidOperationException("git gone"));

            branch.ShouldBe("unknown");
            logger.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)c.GetArguments()[0]! == LogLevel.Warning)
                .ShouldBe(1);
        }

        private sealed class TempDir : IDisposable
        {
            public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "outnaming-" + Guid.NewGuid().ToString("N"));
            public TempDir() => Directory.CreateDirectory(Path);
            public void Dispose() => Directory.Delete(Path, true);
        }
    }
}
