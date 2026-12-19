using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace DuApiCodexZh
{
    internal enum ActivateOptions
    {
        None = 0x00000000,
        DesignMode = 0x00000001,
        NoErrorUI = 0x00000002,
        NoSplashScreen = 0x00000004
    }

    [ComImport]
    [Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication(
            [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
            [In, MarshalAs(UnmanagedType.LPWStr)] string arguments,
            [In] ActivateOptions options,
            [Out] out uint processId);
    }

    [ComImport]
    [Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
    internal class ApplicationActivationManager
    {
    }

    internal static class StoreLauncher
    {
        public static int ReserveLoopbackPort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            try
            {
                listener.Start();
                IPEndPoint ep = (IPEndPoint)listener.LocalEndpoint;
                return ep.Port;
            }
            finally
            {
                try { listener.Stop(); } catch { }
            }
        }

        public static string BuildLaunchArguments(string locale, int rendererPort, int inspectorPort)
        {
            string targetLocale = string.IsNullOrWhiteSpace(locale) ? "zh-CN" : locale.Trim();
            return string.Format(
                "--remote-debugging-address=127.0.0.1 --remote-debugging-port={0} --inspect=127.0.0.1:{1} --lang={2}",
                rendererPort,
                inspectorPort,
                targetLocale);
        }

        public static uint Launch(CodexInstallation install, string arguments)
        {
            if (install == null || !install.IsValid)
            {
                throw new InvalidOperationException("未检测到有效的 Codex Desktop 安装。");
            }

            AppLogger.Write(string.Format("launch.invoke kind={0} args={1}", install.Kind, arguments));

            if (install.IsStorePackage)
            {
                IApplicationActivationManager manager = (IApplicationActivationManager)new ApplicationActivationManager();
                uint pid;
                int hr = manager.ActivateApplication(install.AppUserModelId, arguments, ActivateOptions.None, out pid);
                if (hr < 0)
                {
                    Marshal.ThrowExceptionForHR(hr);
                }
                return pid;
            }

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = install.ExecutablePath,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(install.ExecutablePath),
                UseShellExecute = false
            };

            Process proc = Process.Start(psi);
            if (proc == null)
            {
                throw new InvalidOperationException("无法启动便携版 Codex 进程。");
            }
            return (uint)proc.Id;
        }
    }
}
