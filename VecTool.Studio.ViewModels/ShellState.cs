using CommunityToolkit.Mvvm.ComponentModel;

namespace VecTool.Studio.ViewModels;

/// <summary>Observable status bar / progress state. Written on the UI thread only.</summary>
public sealed partial class ShellState : ObservableObject
{
    [ObservableProperty]
    private string _statusText = "Ready";

    [ObservableProperty]
    private int _progressValue;

    [ObservableProperty]
    private int _progressMaximum = 1;

    [ObservableProperty]
    private bool _isBusy;
}
