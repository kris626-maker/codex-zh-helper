using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace DuApiCodexZh
{
    internal static class ProcessController
    {
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private static readonly string[] CandidateProcessNames = new string[]
        {
            "ChatGPT",
            "Codex",
            "codex",
            "codex-code-mode-host",
            "codex-command-runner",
            "node_repl"
        };

        private static readonly string[] IgnoredServiceNames = new string[]
        {
            "codex-windows-sandbox-service"
        };

        public static ProcessScanResult Scan(CodexInstallation install)
        {
            ProcessScanResult result = new ProcessScanResult();
            if (install == null || !install.IsValid || string.IsNullOrWhiteSpace(install.InstallRoot))
            {
                return result;
            }

            string normalizedRoot = NormalizeDir(install.InstallRoot);
            HashSet<int> seenPids = new HashSet<int>();
            int selfPid = Process.GetCurrentProcess().Id;

            for (int i = 0; i < CandidateProcessNames.Length; i++)
            {
                Process[] procs = null;
                try
                {
                    procs = Process.GetProcessesByName(CandidateProcessNames[i]);
                }
                catch
                {
                    continue;
                }

                for (int j = 0; j < procs.Length; j++)
                {
                    Process p = procs[j];
                    try
                    {
                        int pid = p.Id;
                        if (pid == selfPid || !seenPids.Add(pid))
                        {
                            continue;
                        }

                        if (IsIgnoredService(p.ProcessName))
                        {
                            result.SkippedSystemServices++;
                            continue;
                        }

                        string exePath = TryGetProcessPath(pid);
                        if (string.IsNullOrWhiteSpace(exePath))
                        {
                            result.InaccessibleCount++;
                            continue;
                        }

                        if (IsPathWithinRoot(exePath, normalizedRoot))
                        {
                            DateTime startUtc = DateTime.MinValue;
                            try { startUtc = p.StartTime.ToUniversalTime(); } catch { }

                            result.Verified.Add(new CodexProcessSnapshot
                            {
                                Pid = pid,
                                Name = p.ProcessName,
                                ExecutablePath = exePath,
                                StartTimeUtc = startUtc
                            });
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }

            return result;
        }

        public static async Task<ShutdownReport> ShutdownAsync(CodexInstallation install, Action<string, LogSeverity> reportLog)
        {
            ShutdownReport report = new ShutdownReport();
            ProcessScanResult initial = Scan(install);
            if (initial.RunningCount == 0)
            {
                report.Success = true;
                return report;
            }

            Log(reportLog, string.Format("正在关闭当前运行中的 Codex 进程（共 {0} 个）...", initial.RunningCount), LogSeverity.Info);

            // Step 1: Request graceful close on main UI windows
            for (int i = 0; i < initial.Verified.Count; i++)
            {
                CodexProcessSnapshot snap = initial.Verified[i];
                if (!string.Equals(snap.Name, "ChatGPT", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(snap.Name, "Codex", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                try
                {
                    using (Process proc = Process.GetProcessById(snap.Pid))
                    {
                        if (proc.MainWindowHandle != IntPtr.Zero)
                        {
                            proc.CloseMainWindow();
                        }
                    }
                }
                catch
                {
                }
            }

            // Wait briefly for graceful shutdown
            if (await WaitUntilExitedAsync(install, 1800).ConfigureAwait(false))
            {
                report.Success = true;
                report.ClosedCount = initial.RunningCount;
                Log(reportLog, "原有 Codex 进程已全部关闭。", LogSeverity.Success);
                return report;
            }

            // Step 2: Terminate remaining Codex processes belonging to this install
            ProcessScanResult remaining = Scan(install);
            for (int i = 0; i < remaining.Verified.Count; i++)
            {
                CodexProcessSnapshot snap = remaining.Verified[i];
                try
                {
                    using (Process proc = Process.GetProcessById(snap.Pid))
                    {
                        // Re-verify image path before terminating
                        string currentPath = TryGetProcessPath(snap.Pid);
                        if (!string.IsNullOrWhiteSpace(currentPath) &&
                            string.Equals(currentPath, snap.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                        {
                            proc.Kill();
                        }
                    }
                }
                catch (ArgumentException)
                {
                    // Already exited
                }
                catch (Exception ex)
                {
                    report.Warnings.Add(string.Format("PID {0} ({1}): {2}", snap.Pid, snap.Name, ex.Message));
                }
            }

            if (await WaitUntilExitedAsync(install, 6000).ConfigureAwait(false))
            {
                report.Success = true;
                report.ClosedCount = initial.RunningCount;
                Log(reportLog, "原有 Codex 进程已完全退出。", LogSeverity.Success);
                return report;
            }

            ProcessScanResult finalScan = Scan(install);
            if (finalScan.RunningCount == 0)
            {
                report.Success = true;
                report.ClosedCount = initial.RunningCount;
                return report;
            }

            report.Success = false;
            report.ErrorMessage = string.Format("仍有 {0} 个 Codex 进程未能退出，请手动关闭后重试。", finalScan.RunningCount);
            AppLogger.Write("shutdown.incomplete remaining=" + finalScan.RunningCount);
            return report;
        }

        private static async Task<bool> WaitUntilExitedAsync(CodexInstallation install, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                ProcessScanResult scan = Scan(install);
                if (scan.RunningCount == 0)
                {
                    return true;
                }
                await Task.Delay(220).ConfigureAwait(false);
            }
            return Scan(install).RunningCount == 0;
        }

        private static bool IsIgnoredService(string name)
        {
            for (int i = 0; i < IgnoredServiceNames.Length; i++)
            {
                if (string.Equals(name, IgnoredServiceNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string TryGetProcessPath(int pid)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (handle == IntPtr.Zero)
                {
                    return null;
                }
                int capacity = 1024;
                StringBuilder sb = new StringBuilder(capacity);
                if (QueryFullProcessImageName(handle, 0, sb, ref capacity))
                {
                    return sb.ToString(0, capacity);
                }
                return null;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (handle != IntPtr.Zero)
                {
                    CloseHandle(handle);
                }
            }
        }

        private static string NormalizeDir(string dir)
        {
            string full = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full + Path.DirectorySeparatorChar;
        }

        private static bool IsPathWithinRoot(string filePath, string normalizedRoot)
        {
            try
            {
                string full = Path.GetFullPath(filePath);
                return full.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void Log(Action<string, LogSeverity> cb, string msg, LogSeverity sev)
        {
            AppLogger.Write(msg);
            if (cb != null)
            {
                cb(msg, sev);
            }
        }
    }
}
