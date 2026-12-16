namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Queues work onto the UI thread.</summary>
public interface IUiDispatcher
{
    void Post(Action action);
}
