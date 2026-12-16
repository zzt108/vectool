using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Core.Configuration;
using VecTool.RecentFiles;

namespace UnitTests.RecentFiles
{
    [TestFixture]
    public class RecentFilesManagerConcurrencyTests
    {
        private static RecentFilesConfig Config(int maxCount) => new(maxCount, 30, "unused");

        // ---- Manager.Concurrency

        [Test]
        public void Concurrency_TwoThreadsRegistering_SavedJsonHoldsAll()
        {
            var store = new InMemoryRecentFilesStore();
            var manager = new RecentFilesManager(Config(200), store);

            void Register(string prefix)
            {
                for (var i = 0; i < 50; i++)
                {
                    manager.RegisterGeneratedFile($@"C:\{prefix}\{i}.md", RecentFileType.Codebase_Md, null);
                }
            }

            var first = new Thread(() => Register("a"));
            var second = new Thread(() => Register("b"));
            first.Start();
            second.Start();
            first.Join();
            second.Join();

            RecentFilesJson.FromJson(store.Read()!).Count.ShouldBe(100);
        }

        [Test]
        public void Concurrency_Batch_OneWriteAndPoliciesEnforced()
        {
            var store = Substitute.For<IRecentFilesStore>();
            var manager = new RecentFilesManager(Config(2), store);
            var now = DateTime.UtcNow;

            manager.RegisterGeneratedFiles(new[]
            {
                Registration(@"C:\1.md", now.AddMinutes(-3)),
                Registration(@"C:\2.md", now.AddMinutes(-2)),
                Registration(@"C:\3.md", now.AddMinutes(-1)),
            });

            store.Received(1).Write(Arg.Any<string>());
            manager.GetRecentFiles().Select(f => f.FilePath).ShouldBe(new[] { @"C:\3.md", @"C:\2.md" });
        }

        [Test]
        public void Concurrency_Batch_ExistingPathReplacedNotDuplicated()
        {
            var manager = new RecentFilesManager(Config(10), new InMemoryRecentFilesStore());
            manager.RegisterGeneratedFile(@"C:\x.md", RecentFileType.Codebase_Md, null);

            manager.RegisterGeneratedFiles(new[] { Registration(@"c:\X.MD", DateTime.UtcNow) });

            manager.GetRecentFiles().Count.ShouldBe(1);
        }

        private static RecentFileRegistration Registration(string path, DateTime utc) =>
            new(path, RecentFileType.Unknown, Array.Empty<string>(), 1, utc);
    }
}
