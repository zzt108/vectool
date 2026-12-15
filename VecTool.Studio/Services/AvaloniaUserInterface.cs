using Avalonia.Threading;
using VecTool.Handlers;
using VecTool.Studio.ViewModels;

namespace VecTool.Studio.Services
{
    /// <summary>
    /// Decorator for handler → UI calls: marshals each call to the UI thread once, then forwards it
    /// to <see cref="ShellUiSink"/>, which updates the observable shell state.
    /// </summary>
    public sealed class AvaloniaUserInterface : IUserInterface
    {
        private readonly ShellUiSink _sink;

        public AvaloniaUserInterface(ShellUiSink sink) => _sink = sink;

        public int TotalWork
        {
            get => _sink.TotalWork;
            set => _sink.TotalWork = value;
        }

        public void WorkStart(string workText, IEnumerable<string> selectedFolders)
        {
            var folders = selectedFolders.ToList();
            Dispatcher.UIThread.Post(() => _sink.WorkStart(workText, folders));
        }

        public void WorkFinish() => Dispatcher.UIThread.Post(_sink.WorkFinish);

        public void UpdateStatus(string statusText) => Dispatcher.UIThread.Post(() => _sink.UpdateStatus(statusText));

        public void UpdateProgress(int current) => Dispatcher.UIThread.Post(() => _sink.UpdateProgress(current));

        public void ShowMessage(string message, string title = "Information", MessageType type = MessageType.Information) =>
            Dispatcher.UIThread.Post(() => _sink.ShowMessage(message, title, type));
    }
}
