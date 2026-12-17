namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Runs work off the UI thread (fire and forget). The work must catch its own exceptions.</summary>
public interface IBackgroundRunner
{
    void Run(Action work);
}
