using System.Diagnostics;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels.Startup;

/// <summary>Decides whether this process may start the app or must hand over to a running instance.</summary>
public sealed class InstanceGate
{
    private readonly IInstanceLock _instanceLock;
    private readonly IRunningInstanceActivator _activator;

    public InstanceGate(IInstanceLock instanceLock, IRunningInstanceActivator activator)
    {
        _instanceLock = instanceLock;
        _activator = activator;
    }

    /// <summary>True: this is the only instance, start the app. False: another runs, it was activated, exit.</summary>
    public bool ShouldRun()
    {
        bool acquired;
        try
        {
            acquired = _instanceLock.TryAcquire();
        }
        catch (Exception ex)
        {
            // A broken lock must not lock the user out: run as before the guard existed.
            Debug.WriteLine($"Instance lock failed, starting anyway: {ex}");
            return true;
        }

        if (acquired)
        {
            return true;
        }

        try
        {
            _activator.ActivateExisting();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Activating the running instance failed: {ex}");
        }

        return false;
    }
}
