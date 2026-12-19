using System;
using System.Collections.Generic;

namespace DuApiCodexZh
{
    internal enum LogSeverity
    {
        Info,
        Success,
        Warning,
        Error
    }

    internal enum InstallKind
    {
        None,
        MicrosoftStore,
        Portable
    }

    internal sealed class CodexInstallation
    {
        public InstallKind Kind { get; set; }
        public string Version { get; set; }
        public string PackageFamilyName { get; set; }
        public string ApplicationId { get; set; }
        public string AppUserModelId { get; set; }
        public string InstallRoot { get; set; }
        public string ExecutablePath { get; set; }

        public bool IsValid
        {
            get
            {
                if (Kind == InstallKind.MicrosoftStore)
                {
                    return !string.IsNullOrWhiteSpace(AppUserModelId) && !string.IsNullOrWhiteSpace(InstallRoot);
                }
                if (Kind == InstallKind.Portable)
                {
                    return !string.IsNullOrWhiteSpace(ExecutablePath);
                }
                return false;
            }
        }

        public bool IsStorePackage
        {
            get { return Kind == InstallKind.MicrosoftStore; }
        }

        public string Describe()
        {
            if (Kind == InstallKind.MicrosoftStore)
            {
                if (!string.IsNullOrWhiteSpace(Version))
                {
                    return string.Format("Codex Desktop (Microsoft Store)，包版本 {0}", Version);
                }
                return "Codex Desktop (Microsoft Store)";
            }
            if (Kind == InstallKind.Portable)
            {
                return string.Format("Codex Desktop (便携版) — {0}", ExecutablePath);
            }
            return "未检测到 Codex Desktop";
        }
    }

    internal sealed class CodexProcessSnapshot
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public string ExecutablePath { get; set; }
        public DateTime StartTimeUtc { get; set; }
    }

    internal sealed class ProcessScanResult
    {
        public List<CodexProcessSnapshot> Verified { get; set; }
        public int SkippedSystemServices { get; set; }
        public int InaccessibleCount { get; set; }

        public ProcessScanResult()
        {
            Verified = new List<CodexProcessSnapshot>();
        }

        public int RunningCount
        {
            get { return Verified.Count; }
        }
    }

    internal sealed class ShutdownReport
    {
        public bool Success { get; set; }
        public int ClosedCount { get; set; }
        public List<string> Warnings { get; set; }
        public string ErrorMessage { get; set; }

        public ShutdownReport()
        {
            Warnings = new List<string>();
        }
    }

    internal sealed class CdpTarget
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Title { get; set; }
        public string Url { get; set; }
        public string WebSocketDebuggerUrl { get; set; }
    }

    internal sealed class LaunchOutcome
    {
        public bool Launched { get; set; }
        public bool LocaleApplied { get; set; }
        public bool VerifiedChinese { get; set; }
        public bool MenuApplied { get; set; }
        public uint ProcessId { get; set; }
        public int RendererPort { get; set; }
        public int InspectorPort { get; set; }
        public string Summary { get; set; }
        public string ErrorMessage { get; set; }
    }
}
