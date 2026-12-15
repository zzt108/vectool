using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Shouldly;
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
        _state.IsBusy.ShouldBeTrue();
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
    public void ProgressAndStatus_WorkFinish_ResetsValueAndBusy()
    {
        _sink.WorkStart("x", new[] { _tmp });
        _sink.UpdateProgress(2);

        _sink.WorkFinish();

        _state.IsBusy.ShouldBeFalse();
        _state.ProgressValue.ShouldBe(0);
    }
}
