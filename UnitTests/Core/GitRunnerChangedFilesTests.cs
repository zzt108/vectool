using NUnit.Framework;
using Shouldly;
using VecTool.Core;

namespace UnitTests.Core
{
    [TestFixture]
    public class GitRunnerChangedFilesTests
    {
        private const string Id = "-c user.email=t@t.t -c user.name=t";
        private string root = null!;
        private GitRunner git = null!;

        [SetUp]
        public async Task SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "vt-git-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            git = new GitRunner(root);
            await git.RunGitCommandAsync("init -q -b master");
            Write("a.cs", "class A {}");
            await CommitAllAsync("init");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal); // git objects are read-only
            Directory.Delete(root, recursive: true);
        }

        private void Write(string rel, string text)
        {
            var full = Path.Combine(root, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }

        private async Task CommitAllAsync(string message)
        {
            await git.RunGitCommandAsync("add -A");
            await git.RunGitCommandAsync($"{Id} commit -q -m \"{message}\"");
        }

        private Task<IReadOnlyList<string>> ChangedAsync() => git.GetChangedFilesAsync(root, "master");

        [Test]
        public async Task CommittedOnBranch_IsListed()
        {
            await git.RunGitCommandAsync("checkout -q -b feat");
            Write("src/b.cs", "class B {}");
            await CommitAllAsync("b");

            (await ChangedAsync()).ShouldBe(new[] { "src/b.cs" });
        }

        [Test]
        public async Task UncommittedModification_IsListed()
        {
            Write("a.cs", "class A { int x; }");

            (await ChangedAsync()).ShouldBe(new[] { "a.cs" });
        }

        [Test]
        public async Task UntrackedFile_IsListed()
        {
            Write("new.cs", "class N {}");

            (await ChangedAsync()).ShouldBe(new[] { "new.cs" });
        }

        [Test]
        public async Task DeletedFile_IsNotListed()
        {
            await git.RunGitCommandAsync("checkout -q -b feat");
            File.Delete(Path.Combine(root, "a.cs"));
            await CommitAllAsync("rm a");
            Write("b.cs", "class B {}");
            await CommitAllAsync("b");
            File.Delete(Path.Combine(root, "b.cs"));

            (await ChangedAsync()).ShouldBeEmpty();
        }

        [Test]
        public async Task FileChangedCommittedAndUncommitted_AppearsOnce()
        {
            await git.RunGitCommandAsync("checkout -q -b feat");
            Write("b.cs", "class B {}");
            await CommitAllAsync("b");
            Write("b.cs", "class B { int y; }");

            (await ChangedAsync()).ShouldBe(new[] { "b.cs" });
        }

        [Test]
        public async Task AccentedFileName_IsReturnedUnquoted()
        {
            await git.RunGitCommandAsync("checkout -q -b feat");
            Write("é.cs", "class E {}");
            await CommitAllAsync("e");

            (await ChangedAsync()).ShouldBe(new[] { "é.cs" });
        }

        [Test]
        public async Task OnBaseBranchItself_OnlyUncommittedFilesAppear()
        {
            Write("b.cs", "class B {}");
            await CommitAllAsync("b");
            Write("c.cs", "class C {}");

            (await ChangedAsync()).ShouldBe(new[] { "c.cs" });
        }
    }
}
