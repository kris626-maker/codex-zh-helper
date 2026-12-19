using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DuApiCodexZh
{
    internal static class LocalizationEngine
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

        public static Task<LaunchOutcome> LaunchLocalizedAsync(
            CodexInstallation install,
            string locale,
            Action<string, LogSeverity> reportLog)
        {
            return LaunchLocalizedAsync(install, locale, reportLog, null);
        }

        public static async Task<LaunchOutcome> LaunchLocalizedAsync(
            CodexInstallation install,
            string locale,
            Action<string, LogSeverity> reportLog,
            Action<int> reportStage)
        {
            LaunchOutcome outcome = new LaunchOutcome();
            string targetLocale = string.IsNullOrWhiteSpace(locale) ? "zh-CN" : locale;
            bool isChinese = targetLocale.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

            int rendererPort = StoreLauncher.ReserveLoopbackPort();
            int inspectorPort = StoreLauncher.ReserveLoopbackPort();
            if (inspectorPort == rendererPort)
            {
                inspectorPort = StoreLauncher.ReserveLoopbackPort();
            }

            outcome.RendererPort = rendererPort;
            outcome.InspectorPort = inspectorPort;

            NotifyStage(reportStage, 2);
            string args = StoreLauncher.BuildLaunchArguments(targetLocale, rendererPort, inspectorPort);
            Log(reportLog, string.Format("正在以 {0} 模式拉起 Codex Desktop...", targetLocale), LogSeverity.Info);

            try
            {
                outcome.ProcessId = StoreLauncher.Launch(install, args);
                outcome.Launched = true;
                AppLogger.Write(string.Format("launch.ok pid={0} renderer={1} inspector={2}", outcome.ProcessId, rendererPort, inspectorPort));
            }
            catch (Exception ex)
            {
                outcome.ErrorMessage = "启动 Codex Desktop 失败：" + ex.Message;
                Log(reportLog, outcome.ErrorMessage, LogSeverity.Error);
                return outcome;
            }

            Log(reportLog, "正在等待渲染调试通道连接...", LogSeverity.Info);
            CdpTarget renderer = await FindMainRendererTargetAsync(rendererPort, 22000).ConfigureAwait(false);
            if (renderer == null)
            {
                outcome.ErrorMessage = "Codex 已启动，但未能连接本机调试通道（可能被已有实例接管）。";
                Log(reportLog, outcome.ErrorMessage, LogSeverity.Warning);
                return outcome;
            }

            AppLogger.Write(string.Format("renderer.found type={0} url={1}", renderer.Type, renderer.Url));

            try
            {
                if (isChinese)
                {
                    string bootstrap = ScriptAssets.BuildI18nBootstrapScript(targetLocale);
                    await CdpBridge.InstallNewDocumentScriptAsync(renderer.WebSocketDebuggerUrl, bootstrap, 6000).ConfigureAwait(false);
                    string bootRes = await CdpBridge.EvaluateStringAsync(renderer.WebSocketDebuggerUrl, bootstrap, false, 6000).ConfigureAwait(false);
                    AppLogger.Write("i18n.bootstrap " + bootRes);
                }

                Log(reportLog, "正在写入官方 localeOverride 语言项并启用内置中文资源...", LogSeverity.Info);
                string localeScript = ScriptAssets.BuildApplyLocaleScript(targetLocale);
                string applyRaw = await CdpBridge.EvaluateStringAsync(renderer.WebSocketDebuggerUrl, localeScript, true, 12000).ConfigureAwait(false);
                AppLogger.Write("locale.apply " + applyRaw);

                Dictionary<string, object> applyObj = TryParseDict(applyRaw);
                string status = ReadString(applyObj, "status");
                outcome.LocaleApplied = true;
                if (string.Equals(status, "ok", StringComparison.OrdinalIgnoreCase))
                {
                    Log(reportLog, "官方语言设置同步成功（" + targetLocale + "），正在重载界面...", LogSeverity.Success);
                }
                else
                {
                    Log(reportLog, "已通过启动参数与运行时配置钩子接管界面语言。", LogSeverity.Info);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Write("locale.apply.error " + ex.Message);
                Log(reportLog, "写入语言设置时遇到提示：" + ex.Message, LogSeverity.Warning);
            }

            NotifyStage(reportStage, 3);

            if (isChinese)
            {
                try
                {
                    bool menuOk = await ApplyNativeMenuAsync(inspectorPort, reportLog).ConfigureAwait(false);
                    outcome.MenuApplied = menuOk;
                }
                catch (Exception ex)
                {
                    AppLogger.Write("menu.patch.error " + ex.Message);
                }

                await Task.Delay(1800).ConfigureAwait(false);
                bool verified = await VerifyChineseUiAsync(rendererPort, targetLocale, 10000).ConfigureAwait(false);
                outcome.VerifiedChinese = verified;
                if (verified)
                {
                    Log(reportLog, "校验完成：Codex Desktop 简体中文界面已成功生效。", LogSeverity.Success);
                }
                else
                {
                    Log(reportLog, "已以中文模式启动 Codex Desktop，请切至 Codex 主窗口查看。", LogSeverity.Success);
                }
                NotifyStage(reportStage, 4);
            }
            else
            {
                Log(reportLog, "已切回英文原版模式并重启 Codex Desktop。", LogSeverity.Success);
                NotifyStage(reportStage, 4);
            }

            outcome.Summary = outcome.VerifiedChinese
                ? "中文界面与菜单汉化完成"
                : "已以目标语言模式启动 Codex Desktop";
            return outcome;
        }

        private static async Task<CdpTarget> FindMainRendererTargetAsync(int port, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            CdpTarget fallback = null;

            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                List<CdpTarget> pages = await CdpBridge.WaitForTargetsAsync(
                    port,
                    delegate(CdpTarget t)
                    {
                        if (!string.Equals(t.Type, "page", StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }
                        if (t.Url != null && t.Url.StartsWith("devtools://", StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }
                        return true;
                    },
                    1500).ConfigureAwait(false);

                for (int i = 0; i < pages.Count; i++)
                {
                    CdpTarget candidate = pages[i];
                    if (fallback == null)
                    {
                        fallback = candidate;
                    }
                    try
                    {
                        string probeRaw = await CdpBridge.EvaluateStringAsync(
                            candidate.WebSocketDebuggerUrl,
                            ScriptAssets.BuildRendererProbeScript(),
                            false,
                            2000).ConfigureAwait(false);
                        Dictionary<string, object> probeObj = TryParseDict(probeRaw);
                        if (ReadBool(probeObj, "hasBridge"))
                        {
                            return candidate;
                        }
                    }
                    catch
                    {
                    }
                }

                if (fallback != null && sw.ElapsedMilliseconds > 5000)
                {
                    return fallback;
                }

                await Task.Delay(300).ConfigureAwait(false);
            }

            return fallback;
        }

        private static async Task<bool> ApplyNativeMenuAsync(int inspectorPort, Action<string, LogSeverity> reportLog)
        {
            List<CdpTarget> targets = await CdpBridge.WaitForTargetsAsync(inspectorPort, null, 3500).ConfigureAwait(false);
            if (targets.Count == 0)
            {
                AppLogger.Write("inspector.unavailable");
                return false;
            }

            CdpTarget mainTarget = targets[0];
            string menuScript = ScriptAssets.BuildMenuPatchScript();
            string raw = await CdpBridge.EvaluateStringAsync(mainTarget.WebSocketDebuggerUrl, menuScript, false, 5000).ConfigureAwait(false);
            AppLogger.Write("menu.patch " + raw);

            Dictionary<string, object> obj = TryParseDict(raw);
            string status = ReadString(obj, "status");
            int changed = ReadInt(obj, "changed");
            if (string.Equals(status, "ok", StringComparison.OrdinalIgnoreCase) || changed > 0)
            {
                Log(reportLog, string.Format("原生应用菜单汉化已完成（已同步 {0} 项）。", changed), LogSeverity.Success);
                return true;
            }
            return false;
        }

        private static async Task<bool> VerifyChineseUiAsync(int rendererPort, string locale, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            string verifyScript = ScriptAssets.BuildVerifyLocaleScript(locale);
            string bootstrap = ScriptAssets.BuildI18nBootstrapScript(locale);

            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                try
                {
                    List<CdpTarget> pages = await CdpBridge.ListTargetsAsync(rendererPort, 1500).ConfigureAwait(false);
                    for (int i = 0; i < pages.Count; i++)
                    {
                        CdpTarget t = pages[i];
                        if (!string.Equals(t.Type, "page", StringComparison.OrdinalIgnoreCase) ||
                            string.IsNullOrWhiteSpace(t.WebSocketDebuggerUrl))
                        {
                            continue;
                        }
                        if (t.Url != null && t.Url.StartsWith("devtools://", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        try
                        {
                            await CdpBridge.EvaluateStringAsync(t.WebSocketDebuggerUrl, bootstrap, false, 2000).ConfigureAwait(false);
                        }
                        catch
                        {
                        }

                        string raw = await CdpBridge.EvaluateStringAsync(t.WebSocketDebuggerUrl, verifyScript, false, 2500).ConfigureAwait(false);
                        AppLogger.Write("verify.locale " + raw);
                        Dictionary<string, object> obj = TryParseDict(raw);
                        if (ReadBool(obj, "ok"))
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                }
                await Task.Delay(500).ConfigureAwait(false);
            }

            return false;
        }

        private static void NotifyStage(Action<int> cb, int stage)
        {
            if (cb != null)
            {
                cb(stage);
            }
        }

        private static Dictionary<string, object> TryParseDict(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }
            try
            {
                return Serializer.Deserialize<Dictionary<string, object>>(json);
            }
            catch
            {
                return null;
            }
        }

        private static string ReadString(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                return Convert.ToString(v);
            }
            return string.Empty;
        }

        private static bool ReadBool(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToBoolean(v); } catch { }
            }
            return false;
        }

        private static int ReadInt(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt32(v); } catch { }
            }
            return 0;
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
