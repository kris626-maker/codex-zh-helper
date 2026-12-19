using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DuApiCodexZh
{
    internal static class Program
    {
        private const int ATTACH_PARENT_PROCESS = -1;
        private const int SW_RESTORE = 9;

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0)
            {
                string cmd = args[0].Trim().ToLowerInvariant();
                if (cmd == "--status" || cmd == "--diagnose" || cmd == "--launch-zh" || cmd == "--launch-en" || cmd == "--help")
                {
                    AttachConsole(ATTACH_PARENT_PROCESS);
                    return RunCliMode(cmd);
                }
            }

            bool createdNew;
            using (Mutex singleInstance = new Mutex(true, "Local\\DuApiCodexZhLauncherSingleton", out createdNew))
            {
                if (!createdNew)
                {
                    IntPtr existing = FindWindow(null, BrandConfig.WindowTitle);
                    if (existing != IntPtr.Zero)
                    {
                        ShowWindow(existing, SW_RESTORE);
                        SetForegroundWindow(existing);
                    }
                    return 0;
                }

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                MainWindow window = new MainWindow();
                app.MainWindow = window;
                return app.Run(window);
            }
        }

        private static int RunCliMode(string cmd)
        {
            if (cmd == "--help")
            {
                Console.WriteLine(BrandConfig.HeaderTitle + " " + BrandConfig.VersionLabel + " (" + BrandConfig.SponsorUrl + ")");
                Console.WriteLine("用法:");
                Console.WriteLine("  DuApiCodexZh.exe              启动图形界面");
                Console.WriteLine("  DuApiCodexZh.exe --status     检测 Codex 安装与运行进程状态");
                Console.WriteLine("  DuApiCodexZh.exe --launch-zh  直接关闭并汉化重启 Codex Desktop");
                Console.WriteLine("  DuApiCodexZh.exe --launch-en  直接切换回英文模式并重启 Codex Desktop");
                return 0;
            }

            CodexInstallation inst = CodexLocator.DetectAsync().GetAwaiter().GetResult();
            if (inst == null || !inst.IsValid)
            {
                Console.WriteLine("codex=not-found");
                return 2;
            }

            ProcessScanResult scan = ProcessController.Scan(inst);
            Console.WriteLine("codex=found");
            Console.WriteLine("kind=" + inst.Kind);
            Console.WriteLine("version=" + (inst.Version ?? ""));
            Console.WriteLine("install_root=" + (inst.InstallRoot ?? ""));
            Console.WriteLine("aumid=" + (inst.AppUserModelId ?? ""));
            Console.WriteLine("running_processes=" + scan.RunningCount);

            if (cmd == "--status" || cmd == "--diagnose")
            {
                return 0;
            }

            string targetLocale = cmd == "--launch-en" ? "en-US" : "zh-CN";
            Action<string, LogSeverity> printer = delegate(string msg, LogSeverity sev)
            {
                Console.WriteLine("[" + sev + "] " + msg);
            };

            if (scan.RunningCount > 0)
            {
                ShutdownReport sr = ProcessController.ShutdownAsync(inst, printer).GetAwaiter().GetResult();
                if (!sr.Success)
                {
                    Console.WriteLine("error=" + sr.ErrorMessage);
                    return 3;
                }
                Task.Delay(400).GetAwaiter().GetResult();
            }

            LaunchOutcome outcome = LocalizationEngine.LaunchLocalizedAsync(inst, targetLocale, printer).GetAwaiter().GetResult();
            Console.WriteLine(string.Format("launched={0}; locale={1}; verified={2}; menu={3}; pid={4}",
                outcome.Launched, outcome.LocaleApplied, outcome.VerifiedChinese, outcome.MenuApplied, outcome.ProcessId));
            return outcome.Launched ? 0 : 4;
        }
    }
}
