using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels.RecentFiles.IO;

namespace VecTool.Studio.Tests;

[TestFixture]
public class FileSystemFolderWatcherTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(600);

    private string _root = null!;
    private BlockingCollection<IReadOnlyList<string>> _batches = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("vt-watch-").FullName;
        _batches = new BlockingCollection<IReadOnlyList<string>>();
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_root, recursive: true);
        _batches.Dispose();
    }

    private FileSystemFolderWatcher Create(int debounceMs = 200, int maxWaitMs = 2000)
    {
        var watcher = new FileSystemFolderWatcher(
            NullLogger<FileSystemFolderWatcher>.Instance,
            TimeSpan.FromMilliseconds(debounceMs),
            TimeSpan.FromMilliseconds(maxWaitMs));
        watcher.FilesChanged += (_, batch) => _batches.Add(batch);
        return watcher;
    }

    private IReadOnlyList<string> NextBatch()
    {
        _batches.TryTake(out var batch, Timeout).ShouldBeTrue("no batch arrived");
        return batch!;
    }

    private static string Write(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, "x");
        return path;
    }

    // ---- Watcher.Debounce

    [Test]
    public void Debounce_ThreeQuickWrites_OneBatchWithDistinctPaths()
    {
        using var watcher = Create(debounceMs: 400);
        watcher.Watch(new[] { _root });

        var written = new[] { Write(_root, "a.md"), Write(_root, "b.md"), Write(_root, "c.md") };

        NextBatch().ShouldBe(written, ignoreOrder: true);
        _batches.TryTake(out _, Quiet).ShouldBeFalse();
    }

    [Test]
    public void Debounce_Rename_NewPathInTheBatch()
    {
        var old = Write(_root, "old.md");
        using var watcher = Create();
        watcher.Watch(new[] { _root });
        var renamed = Path.Combine(_root, "new.md");

        File.Move(old, renamed);

        NextBatch().ShouldContain(renamed);
    }

    [Test]
    public void Debounce_ContinuousWrites_FlushedByMaxWait()
    {
        using var watcher = Create(debounceMs: 500, maxWaitMs: 1000);
        watcher.Watch(new[] { _root });
        var path = Path.Combine(_root, "log.md");
        using var stop = new CancellationTokenSource(Timeout);
        var writer = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                File.AppendAllText(path, "x");
                await Task.Delay(50);
            }
        });

        var arrived = _batches.TryTake(out _, TimeSpan.FromSeconds(5));
        stop.Cancel();
        writer.Wait();

        arrived.ShouldBeTrue("the max wait did not flush");
    }

    [Test]
    public void Debounce_WatchNewSet_NoEventsFromTheOldFolder()
    {
        var old = Directory.CreateDirectory(Path.Combine(_root, "old")).FullName;
        var next = Directory.CreateDirectory(Path.Combine(_root, "new")).FullName;
        using var watcher = Create();
        watcher.Watch(new[] { old });

        watcher.Watch(new[] { next });
        Write(old, "a.md");
        var expected = Write(next, "b.md");

        NextBatch().ShouldBe(new[] { expected });
    }

    [Test]
    public void Debounce_Disposed_NoMoreEvents()
    {
        var watcher = Create();
        watcher.Watch(new[] { _root });

        watcher.Dispose();
        Write(_root, "a.md");

        _batches.TryTake(out _, Quiet).ShouldBeFalse();
    }
}
