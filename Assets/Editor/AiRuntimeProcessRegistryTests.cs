using System;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class AiRuntimeProcessRegistryTests
{
    [Test]
    public void ShutdownAll_TerminatesOnlyRegisteredProcess()
    {
        using (var registry = new AiRuntimeProcessRegistry())
        {
            var process = registry.Start(LongRunningProcess(), "Whisper");
            Assert.That(process, Is.Not.Null);
            var processId = process.Id;
            Assert.That(registry.ActiveProcessCount, Is.EqualTo(1));

            Assert.That(registry.ShutdownAll(25, 1500), Is.True);
            Assert.That(registry.ActiveProcessCount, Is.Zero);
            Assert.That(ProcessStillExists(processId), Is.False);
        }
    }

    [Test]
    public void ShutdownAll_RefusesSubsequentStarts()
    {
        using (var registry = new AiRuntimeProcessRegistry())
        {
            Assert.That(registry.ShutdownAll(), Is.True);
            LogAssert.Expect(LogType.Warning,
                "[AI Runtime] Refusing to start Ollama during shutdown");
            Assert.That(registry.Start(LongRunningProcess(), "Ollama"),
                Is.Null);
            Assert.That(registry.ActiveProcessCount, Is.Zero);
        }
    }

    private static ProcessStartInfo LongRunningProcess()
    {
        if (Application.platform == RuntimePlatform.WindowsEditor)
        {
            return new ProcessStartInfo
            {
                FileName = Environment.GetEnvironmentVariable("COMSPEC") ??
                           "cmd.exe",
                Arguments = "/d /s /c \"ping -t 127.0.0.1 > nul\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
        }

        return new ProcessStartInfo
        {
            FileName = "/bin/sleep",
            Arguments = "30",
            UseShellExecute = false,
            CreateNoWindow = true
        };
    }

    private static bool ProcessStillExists(int processId)
    {
        try
        {
            using (var process = Process.GetProcessById(processId))
                return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
