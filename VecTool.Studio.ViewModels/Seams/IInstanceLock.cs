namespace VecTool.Studio.ViewModels.Seams;

/// <summary>An OS-wide lock that lets only one Studio process run per user.</summary>
public interface IInstanceLock
{
    /// <summary>True if this process now owns the lock; false if another process holds it.</summary>
    bool TryAcquire();
}
