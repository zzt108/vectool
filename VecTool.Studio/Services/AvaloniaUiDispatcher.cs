using Avalonia.Threading;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
