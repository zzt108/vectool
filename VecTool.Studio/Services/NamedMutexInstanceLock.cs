using System.Threading;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>
/// Single-instance lock over a session-local named <see cref="Mutex"/>. The OS frees it when the process
/// ends (also after a crash), so there is no stale lock to clean up.
/// </summary>
public sealed class NamedMutexInstanceLock : IInstanceLock
{
    private const string MutexName = @"Local\VecTool.Studio.SingleInstance";

    // Kept for the life of the process: a collected Mutex would release the name.
    private static Mutex? _mutex;

    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        return createdNew;
    }
}
