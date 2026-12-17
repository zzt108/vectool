using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Brings the main window of another Studio process to the front (restoring it if minimized).</summary>
public sealed class Win32RunningInstanceActivator : IRunningInstanceActivator
{
    private const int SwRestore = 9;

    public void ActivateExisting()
    {
        try
        {
            using var current = Process.GetCurrentProcess();
            foreach (var other in Process.GetProcessesByName(current.ProcessName))
            {
                using (other)
                {
                    if (other.Id == current.Id)
                    {
                        continue;
                    }

                    var handle = other.MainWindowHandle;
                    if (handle == IntPtr.Zero)
                    {
                        continue; // first instance still starting: the user already sees it
                    }

                    if (IsIconic(handle))
                    {
                        ShowWindow(handle, SwRestore);
                    }

                    SetForegroundWindow(handle);
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ActivateExisting failed: {ex}");
        }
    }

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
