using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml.Linq;

namespace DuApiCodexZh
{
    internal static class CodexLocator
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

        public static string PortableOverridePathFile
        {
            get { return Path.Combine(BrandConfig.GetDataDirectory(), "portable-path.txt"); }
        }

        public static async Task<CodexInstallation> DetectAsync()
        {
            // 1. Check user-selected portable override first (if still valid)
            string overrideExe = LoadPortableOverride();
            if (!string.IsNullOrWhiteSpace(overrideExe) && File.Exists(overrideExe))
            {
                CodexInstallation custom = BuildPortableInstallation(overrideExe);
                if (custom != null && custom.IsValid)
                {
                    return custom;
                }
            }

            // 2. Check Microsoft Store OpenAI.Codex package
            CodexInstallation store = await DetectStorePackageAsync().ConfigureAwait(false);
            if (store != null && store.IsValid)
            {
                return store;
            }

            // 3. Fallback: search common portable install locations
            CodexInstallation portable = DetectCommonPortableInstall();
            if (portable != null && portable.IsValid)
            {
                return portable;
            }

            return new CodexInstallation { Kind = InstallKind.None };
        }

        public static CodexInstallation SelectPortableExecutable(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                throw new FileNotFoundException("找不到指定的程序文件。", exePath);
            }

            string fileName = Path.GetFileName(exePath);
            if (!string.Equals(fileName, "Codex.exe", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(fileName, "ChatGPT.exe", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("请选择 Codex.exe 或 ChatGPT.exe 主程序文件。");
            }

            CodexInstallation install = BuildPortableInstallation(exePath);
            if (install == null || !install.IsValid)
            {
                throw new InvalidOperationException("所选目录似乎不是有效的 Codex Desktop 安装目录（缺少 resources\\app.asar）。");
            }

            File.WriteAllText(PortableOverridePathFile, install.ExecutablePath, Encoding.UTF8);
            AppLogger.Write("portable.override.saved " + install.ExecutablePath);
            return install;
        }

        public static void ClearPortableOverride()
        {
            try
            {
                if (File.Exists(PortableOverridePathFile))
                {
                    File.Delete(PortableOverridePathFile);
                    AppLogger.Write("portable.override.cleared");
                }
            }
            catch (Exception ex)
            {
                AppLogger.Write("portable.override.clear.failed " + ex.Message);
            }
        }

        public static bool HasPortableOverride()
        {
            string p = LoadPortableOverride();
            return !string.IsNullOrWhiteSpace(p) && File.Exists(p);
        }

        private static string LoadPortableOverride()
        {
            try
            {
                if (!File.Exists(PortableOverridePathFile))
                {
                    return null;
                }
                string content = File.ReadAllText(PortableOverridePathFile, Encoding.UTF8).Trim();
                return string.IsNullOrWhiteSpace(content) ? null : content;
            }
            catch
            {
                return null;
            }
        }

        private static async Task<CodexInstallation> DetectStorePackageAsync()
        {
            const string psScript =
                "$ErrorActionPreference='SilentlyContinue';" +
                "$p = Get-AppxPackage -Name 'OpenAI.Codex' | Sort-Object { [version]$_.Version } -Descending | Select-Object -First 1;" +
                "if ($null -ne $p) { " +
                "  [pscustomobject]@{ Version=$p.Version.ToString(); PackageFamilyName=$p.PackageFamilyName; InstallLocation=$p.InstallLocation } | ConvertTo-Json -Compress " +
                "}";

            string stdout = await RunPowerShellAsync(psScript, 10000).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(stdout))
            {
                return null;
            }

            try
            {
                Dictionary<string, object> obj = Serializer.Deserialize<Dictionary<string, object>>(stdout.Trim());
                if (obj == null)
                {
                    return null;
                }

                string version = ReadDictString(obj, "Version");
                string family = ReadDictString(obj, "PackageFamilyName");
                string location = ReadDictString(obj, "InstallLocation");

                if (string.IsNullOrWhiteSpace(family) || string.IsNullOrWhiteSpace(location))
                {
                    return null;
                }

                string appId = ReadPrimaryApplicationId(location);
                string aumid = family + "!" + appId;
                string exePath = FindPackagedExecutable(location);

                return new CodexInstallation
                {
                    Kind = InstallKind.MicrosoftStore,
                    Version = version,
                    PackageFamilyName = family,
                    ApplicationId = appId,
                    AppUserModelId = aumid,
                    InstallRoot = location,
                    ExecutablePath = exePath
                };
            }
            catch (Exception ex)
            {
                AppLogger.Write("store.detect.parse.failed " + ex.Message + " raw=" + stdout);
                return null;
            }
        }

        private static string ReadPrimaryApplicationId(string installLocation)
        {
            try
            {
                string manifestPath = Path.Combine(installLocation, "AppxManifest.xml");
                if (!File.Exists(manifestPath))
                {
                    return "App";
                }
                XDocument doc = XDocument.Load(manifestPath);
                if (doc.Root == null)
                {
                    return "App";
                }
                string fallbackId = null;
                foreach (XElement elem in doc.Descendants())
                {
                    if (!string.Equals(elem.Name.LocalName, "Application", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    XAttribute idAttr = elem.Attribute("Id");
                    if (idAttr == null || string.IsNullOrWhiteSpace(idAttr.Value))
                    {
                        continue;
                    }
                    if (fallbackId == null)
                    {
                        fallbackId = idAttr.Value;
                    }

                    // Prefer visible primary desktop application (AppListEntry != none)
                    bool hidden = false;
                    foreach (XElement child in elem.Elements())
                    {
                        if (string.Equals(child.Name.LocalName, "VisualElements", StringComparison.OrdinalIgnoreCase))
                        {
                            XAttribute listAttr = child.Attribute("AppListEntry");
                            if (listAttr != null && string.Equals(listAttr.Value, "none", StringComparison.OrdinalIgnoreCase))
                            {
                                hidden = true;
                            }
                        }
                    }
                    if (!hidden)
                    {
                        return idAttr.Value;
                    }
                }
                return string.IsNullOrWhiteSpace(fallbackId) ? "App" : fallbackId;
            }
            catch (Exception ex)
            {
                AppLogger.Write("manifest.read.failed " + ex.Message);
                return "App";
            }
        }

        private static string FindPackagedExecutable(string installLocation)
        {
            string[] candidates = new string[]
            {
                Path.Combine(installLocation, "app", "ChatGPT.exe"),
                Path.Combine(installLocation, "app", "Codex.exe"),
                Path.Combine(installLocation, "ChatGPT.exe"),
                Path.Combine(installLocation, "Codex.exe")
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return string.Empty;
        }

        private static CodexInstallation DetectCommonPortableInstall()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidates = new string[]
            {
                Path.Combine(localApp, "Programs", "Codex", "Codex.exe"),
                Path.Combine(localApp, "Programs", "Codex", "ChatGPT.exe"),
                Path.Combine(localApp, "Programs", "OpenAI Codex", "Codex.exe"),
                Path.Combine(localApp, "Programs", "ChatGPT", "ChatGPT.exe"),
                Path.Combine(progFiles, "Codex", "Codex.exe"),
                Path.Combine(progFiles, "Codex", "ChatGPT.exe")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    CodexInstallation inst = BuildPortableInstallation(candidates[i]);
                    if (inst != null && inst.IsValid)
                    {
                        return inst;
                    }
                }
            }
            return null;
        }

        private static CodexInstallation BuildPortableInstallation(string exePath)
        {
            try
            {
                string fullExe = Path.GetFullPath(exePath);
                string dir = Path.GetDirectoryName(fullExe);
                if (string.IsNullOrWhiteSpace(dir))
                {
                    return null;
                }

                string asar = Path.Combine(dir, "resources", "app.asar");
                if (!File.Exists(asar))
                {
                    // Allow parent/app structure as well
                    string altAsar = Path.Combine(dir, "app", "resources", "app.asar");
                    if (!File.Exists(altAsar))
                    {
                        return null;
                    }
                }

                string ver = string.Empty;
                try
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(fullExe);
                    if (!string.IsNullOrWhiteSpace(fvi.ProductVersion))
                    {
                        ver = fvi.ProductVersion;
                    }
                    else if (!string.IsNullOrWhiteSpace(fvi.FileVersion))
                    {
                        ver = fvi.FileVersion;
                    }
                }
                catch
                {
                }

                return new CodexInstallation
                {
                    Kind = InstallKind.Portable,
                    Version = ver,
                    InstallRoot = dir,
                    ExecutablePath = fullExe
                };
            }
            catch
            {
                return null;
            }
        }

        private static string ReadDictString(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null)
            {
                return Convert.ToString(val);
            }
            return string.Empty;
        }

        private static Task<string> RunPowerShellAsync(string command, int timeoutMs)
        {
            return Task.Run(delegate
            {
                try
                {
                    string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };

                    using (Process proc = Process.Start(psi))
                    {
                        if (proc == null)
                        {
                            return string.Empty;
                        }
                        string output = proc.StandardOutput.ReadToEnd();
                        if (!proc.WaitForExit(timeoutMs))
                        {
                            try { proc.Kill(); } catch { }
                            return string.Empty;
                        }
                        return output;
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Write("powershell.run.failed " + ex.Message);
                    return string.Empty;
                }
            });
        }
    }
}
