using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Owns every native process launched by one Rap Or Die game session.
/// On Windows each root process receives a private Job Object, so helpers it
/// launches (for example Ollama's llama-server.exe) cannot outlive the game.
/// </summary>
public sealed class AiRuntimeProcessRegistry : IDisposable
{
    private sealed class OwnedProcess
    {
        public readonly object sync = new object();
        public Process process;
        public string component;
        public int processId;
        public IntPtr windowsJob;
        public bool completed;
    }

    private readonly object sync = new object();
    private readonly List<OwnedProcess> processes = new List<OwnedProcess>();
    private bool acceptingStarts = true;

    public int ActiveProcessCount
    {
        get
        {
            lock (sync) return processes.Count;
        }
    }

    public Process Start(ProcessStartInfo startInfo, string component)
    {
        if (startInfo == null) throw new ArgumentNullException(nameof(startInfo));
        if (string.IsNullOrWhiteSpace(component)) component = "Helper";

        lock (sync)
        {
            if (!acceptingStarts)
            {
                Debug.LogWarning($"[AI Runtime] Refusing to start {component} during shutdown");
                return null;
            }

            var process = Process.Start(startInfo);
            if (process == null) return null;

            var owned = new OwnedProcess
            {
                process = process,
                component = component,
                processId = SafeProcessId(process)
            };
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            try
            {
                owned.windowsJob = CreateKillOnCloseJob(process, component,
                    owned.processId);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[AI Runtime] Could not establish Windows process-tree ownership for {component} PID {owned.processId}: {exception.Message}");
            }
#endif
            processes.Add(owned);
            Debug.Log($"[AI Runtime] Starting {component} PID: {owned.processId}");
            return process;
        }
    }

    public void Release(Process process)
    {
        if (process == null) return;
        var owned = Find(process);
        if (owned == null)
        {
            try { process.Dispose(); }
            catch { }
            return;
        }

        Complete(owned, false, 0, 0);
    }

    public void TerminateInBackground(Process process)
    {
        if (process == null) return;
        var owned = Find(process);
        if (owned == null)
        {
            ThreadPool.QueueUserWorkItem(_ => TerminateUntracked(process));
            return;
        }

        ThreadPool.QueueUserWorkItem(_ => Complete(owned, true, 0, 1000));
    }

    public bool ShutdownAll(int gracefulWaitMilliseconds = 300,
        int forcedWaitMilliseconds = 1200)
    {
        OwnedProcess[] snapshot;
        lock (sync)
        {
            acceptingStarts = false;
            snapshot = processes.ToArray();
        }

        var allExited = true;
        foreach (var owned in snapshot)
            allExited &= Complete(owned, true, gracefulWaitMilliseconds,
                forcedWaitMilliseconds);
        return allExited;
    }

    public void Dispose()
    {
        ShutdownAll();
    }

    private OwnedProcess Find(Process process)
    {
        lock (sync)
        {
            foreach (var owned in processes)
                if (ReferenceEquals(owned.process, process))
                    return owned;
        }
        return null;
    }

    private bool Complete(OwnedProcess owned, bool terminate,
        int gracefulWaitMilliseconds, int forcedWaitMilliseconds)
    {
        lock (owned.sync)
        {
            if (owned.completed) return true;

            var process = owned.process;
            var exited = HasExited(process);
            if (terminate && !exited)
            {
                Debug.Log($"[Shutdown] Terminating {owned.component} PID: {owned.processId}");

                // Requests and owner tokens are cancelled before this method is
                // called. Give a helper that is already returning a brief chance
                // to finish, then terminate its entire owned process tree.
                if (gracefulWaitMilliseconds > 0)
                {
                    try { process.CloseMainWindow(); }
                    catch { }
                    exited = WaitForExit(process, gracefulWaitMilliseconds);
                }

                if (!exited)
                {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                    if (owned.windowsJob != IntPtr.Zero)
                    {
                        try { TerminateJobObject(owned.windowsJob, 1); }
                        catch { }
                    }
                    else
#endif
                    {
                        try { process.Kill(); }
                        catch { }
                    }
                    exited = WaitForExit(process, forcedWaitMilliseconds);
                }
            }

            // Closing a kill-on-close job also catches a descendant that
            // survived after its root process ended naturally.
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            if (owned.windowsJob != IntPtr.Zero)
            {
                try { CloseHandle(owned.windowsJob); }
                catch { }
                owned.windowsJob = IntPtr.Zero;
            }
#endif

            exited = exited || HasExited(process);
            try { process.Dispose(); }
            catch { }
            owned.process = null;
            owned.completed = true;

            lock (sync) processes.Remove(owned);

            if (terminate)
            {
                if (exited)
                    Debug.Log($"[Shutdown] {owned.component} exited");
                else
                    Debug.LogError($"[Shutdown] Could not confirm {owned.component} PID {owned.processId} exited");
            }
            return exited;
        }
    }

    private static void TerminateUntracked(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill();
            process.WaitForExit(1000);
        }
        catch { }
        finally
        {
            try { process.Dispose(); }
            catch { }
        }
    }

    private static int SafeProcessId(Process process)
    {
        try { return process.Id; }
        catch { return -1; }
    }

    private static bool HasExited(Process process)
    {
        if (process == null) return true;
        try { return process.HasExited; }
        catch { return false; }
    }

    private static bool WaitForExit(Process process, int milliseconds)
    {
        if (process == null) return true;
        try
        {
            if (process.HasExited) return true;
            return milliseconds > 0 && process.WaitForExit(milliseconds);
        }
        catch
        {
            return HasExited(process);
        }
    }

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    private const uint JobObjectLimitKillOnJobClose = 0x00002000;
    private const int JobObjectExtendedLimitInformation = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong readOperationCount;
        public ulong writeOperationCount;
        public ulong otherOperationCount;
        public ulong readTransferCount;
        public ulong writeTransferCount;
        public ulong otherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long perProcessUserTimeLimit;
        public long perJobUserTimeLimit;
        public uint limitFlags;
        public UIntPtr minimumWorkingSetSize;
        public UIntPtr maximumWorkingSetSize;
        public uint activeProcessLimit;
        public UIntPtr affinity;
        public uint priorityClass;
        public uint schedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformationData
    {
        public JobObjectBasicLimitInformation basicLimitInformation;
        public IoCounters ioInfo;
        public UIntPtr processMemoryLimit;
        public UIntPtr jobMemoryLimit;
        public UIntPtr peakProcessMemoryUsed;
        public UIntPtr peakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode,
        SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr jobAttributes,
        string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job,
        int informationClass,
        ref JobObjectExtendedLimitInformationData information,
        uint informationLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job,
        IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateJobObject(IntPtr job, uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    private static IntPtr CreateKillOnCloseJob(Process process,
        string component, int processId)
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero)
        {
            Debug.LogError($"[AI Runtime] Could not create Windows Job Object for {component} PID {processId}: {Marshal.GetLastWin32Error()}");
            return IntPtr.Zero;
        }

        var information = new JobObjectExtendedLimitInformationData();
        information.basicLimitInformation.limitFlags =
            JobObjectLimitKillOnJobClose;
        try
        {
            if (!SetInformationJobObject(job,
                    JobObjectExtendedLimitInformation,
                    ref information,
                    (uint)Marshal.SizeOf(typeof(
                        JobObjectExtendedLimitInformationData))) ||
                !AssignProcessToJobObject(job, process.Handle))
            {
                var error = Marshal.GetLastWin32Error();
                CloseHandle(job);
                Debug.LogError($"[AI Runtime] Could not assign {component} PID {processId} to its Windows Job Object: {error}");
                return IntPtr.Zero;
            }
        }
        catch
        {
            CloseHandle(job);
            throw;
        }

        Debug.Log($"[AI Runtime] {component} PID {processId} is owned by this session's Windows Job Object");
        return job;
    }
#endif
}
