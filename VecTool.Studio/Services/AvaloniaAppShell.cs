using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using VecTool.Studio.Versioning;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

public sealed class AvaloniaAppShell : IAppShell
{
    private readonly IVersionProvider _version;

    public AvaloniaAppShell(IVersionProvider version) => _version = version;

    public string VersionText => _version.FileVersion;

    public void Exit()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }
}
