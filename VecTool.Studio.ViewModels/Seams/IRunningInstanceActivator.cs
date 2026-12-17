namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Shows the window of an already running Studio instance.</summary>
public interface IRunningInstanceActivator
{
    /// <summary>Brings the other Studio's main window to the front; never throws.</summary>
    void ActivateExisting();
}
