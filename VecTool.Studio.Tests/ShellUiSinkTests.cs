using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Handlers;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class ShellUiSinkTests
{
    private ShellState _state = null!;
    private ShellUiSink _sink = null!;
    private string _tmp = null!;

    [SetUp]
    public void SetUp()
    {
        _state = new ShellState();
        _sink = new ShellUiSink(_state, Substitute.For<IDialogService>(), NullLogger<ShellUiSink>.Instance);
        _tmp = Path.Combine(Path.GetTempPath(), "ShellUiSinkTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_tmp, "a"));
        Directory.CreateDirectory(Path.Combine(_tmp, "b"));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_tmp, true);

    [Test]
    public void ProgressAndStatus_WorkStart_SetsMaximumFromFolderCountAndBusy()
    {
        _sink.WorkStart("x", new[] { _tmp });

        _state.ProgressMaximum.ShouldBe(3); // the folder + 2 subfolders, as WinFormsUserInterface.GetTotalFolders
        _state.ProgressValue.ShouldBe(0);
        _state.StatusText.ShouldBe("x");
        _sink.TotalWork.ShouldBe(3);
    }

    [Test]
    public void ProgressAndStatus_UpdateProgress_SetsValue()
    {
        _sink.UpdateProgress(1);

        _state.ProgressValue.ShouldBe(1);
    }

    [Test]
    public void ProgressAndStatus_UpdateStatus_SetsText()
    {
        _sink.UpdateStatus("y");

        _state.StatusText.ShouldBe("y");
    }

    [Test]
    public void ProgressAndStatus_WorkFinish_ResetsValue()
    {
        _sink.WorkStart("x", new[] { _tmp });
        _sink.UpdateProgress(2);

        _sink.WorkFinish();

        _state.ProgressValue.ShouldBe(0);
    }

    [Test]
    public void Sink_WorkStartFinish_DoNotTouchIsBusy()
    {
        _sink.WorkStart("x", new[] { _tmp });
        _state.IsBusy.ShouldBeFalse();

        _state.IsBusy = true;
        _sink.WorkFinish();
        _state.IsBusy.ShouldBeTrue();
    }

    [Test]
    public void ProgressAndStatus_WorkStartWithoutFolders_MaximumIsOne()
    {
        _sink.WorkStart("x", Array.Empty<string>());

        _state.ProgressMaximum.ShouldBe(1);
    }

    [Test]
    public void ProgressAndStatus_WorkStartWithMissingFolder_MaximumIsOne()
    {
        _sink.WorkStart("x", new[] { Path.Combine(_tmp, "does-not-exist") });

        _state.ProgressMaximum.ShouldBe(1);
    }

    [Test]
    public void ProgressAndStatus_WorkFinish_SetsFinishedStatus()
    {
        _sink.WorkStart("x", new[] { _tmp });

        _sink.WorkFinish();

        _state.StatusText.ShouldBe("Finished");
    }

    [Test]
    public void ShowMessage_DialogThrows_DoesNotThrowAndLogsError()
    {
        var dialogs = Substitute.For<IDialogService>();
        dialogs.ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<MessageType>())
            .Returns(Task.FromException(new InvalidOperationException("no window")));
        var logger = Substitute.For<ILogger<ShellUiSink>>();
        var sink = new ShellUiSink(_state, dialogs, logger);

        Should.NotThrow(() => sink.ShowMessage("m", "t"));

        logger.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)c.GetArguments()[0]! == LogLevel.Error)
            .ShouldBe(1);
    }
}
