import Foundation

enum LocalizationEngine {
    static func launchLocalized(
        install: CodexInstallation,
        locale: String,
        reportLog: @escaping (String, LogSeverity) -> Void,
        reportStage: ((Int) -> Void)? = nil
    ) async -> LaunchOutcome {
        var outcome = LaunchOutcome()
        let targetLocale = locale.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? "zh-CN" : locale
        let isChinese = targetLocale.lowercased().hasPrefix("zh")

        let rendererPort: Int
        var inspectorPort: Int
        do {
            rendererPort = try MacLauncher.reserveLoopbackPort()
            inspectorPort = try MacLauncher.reserveLoopbackPort()
            if inspectorPort == rendererPort {
                inspectorPort = try MacLauncher.reserveLoopbackPort()
            }
        } catch {
            outcome.errorMessage = "分配本机端口失败：\(error.localizedDescription)"
            reportLog(outcome.errorMessage ?? "", .error)
            return outcome
        }

        outcome.rendererPort = rendererPort
        outcome.inspectorPort = inspectorPort

        reportStage?(2)
        reportLog("正在以 \(targetLocale) 模式拉起 Codex Desktop...", .info)

        do {
            let pid = try MacLauncher.launch(
                install: install,
                locale: targetLocale,
                rendererPort: rendererPort,
                inspectorPort: inspectorPort
            )
            outcome.processId = pid
            outcome.launched = true
            AppLogger.shared.write("launch.ok pid=\(pid) renderer=\(rendererPort) inspector=\(inspectorPort)")
        } catch {
            outcome.errorMessage = "启动 Codex Desktop 失败：\(error.localizedDescription)"
            reportLog(outcome.errorMessage ?? "", .error)
            return outcome
        }

        reportLog("正在等待渲染调试通道连接...", .info)
        guard let renderer = await findMainRendererTarget(port: rendererPort, timeoutSeconds: 22.0) else {
            outcome.errorMessage = "Codex 已启动，但未能连接本机调试通道（可能被已有实例接管）。"
            reportLog(outcome.errorMessage ?? "", .warning)
            return outcome
        }

        AppLogger.shared.write("renderer.found type=\(renderer.type) url=\(renderer.url)")

        do {
            if isChinese {
                let bootstrap = ScriptAssets.buildI18nBootstrapScript(locale: targetLocale)
                try await CdpBridge.installNewDocumentScript(wsUrl: renderer.webSocketDebuggerUrl, scriptSource: bootstrap, timeoutSeconds: 6.0)
                let bootRes = try await CdpBridge.evaluateString(wsUrl: renderer.webSocketDebuggerUrl, expression: bootstrap, awaitPromise: false, timeoutSeconds: 6.0)
                AppLogger.shared.write("i18n.bootstrap \(bootRes)")
            }

            reportLog("正在写入官方 localeOverride 语言项并启用内置中文资源...", .info)
            let localeScript = ScriptAssets.buildApplyLocaleScript(locale: targetLocale)
            let applyRaw = try await CdpBridge.evaluateString(wsUrl: renderer.webSocketDebuggerUrl, expression: localeScript, awaitPromise: true, timeoutSeconds: 12.0)
            AppLogger.shared.write("locale.apply \(applyRaw)")

            let applyDict = parseJSONDict(applyRaw)
            let status = (applyDict?["status"] as? String) ?? ""
            outcome.localeApplied = true
            if status.lowercased() == "ok" {
                reportLog("官方语言设置同步成功（\(targetLocale)），正在重载界面...", .success)
            } else {
                reportLog("已通过启动参数与运行时配置钩子接管界面语言。", .info)
            }
        } catch {
            AppLogger.shared.write("locale.apply.error \(error.localizedDescription)")
            reportLog("写入语言设置时遇到提示：\(error.localizedDescription)", .warning)
        }

        reportStage?(3)

        if isChinese {
            let menuOk = await applyNativeMenu(inspectorPort: inspectorPort, reportLog: reportLog)
            outcome.menuApplied = menuOk

            try? await Task.sleep(nanoseconds: 1_800_000_000)
            let verified = await verifyChineseUI(rendererPort: rendererPort, locale: targetLocale, timeoutSeconds: 10.0)
            outcome.verifiedChinese = verified
            if verified {
                reportLog("校验完成：Codex Desktop 简体中文界面已成功生效。", .success)
            } else {
                reportLog("已以中文模式启动 Codex Desktop，请切至 Codex 主窗口查看。", .success)
            }
            reportStage?(4)
        } else {
            reportLog("已切回英文原版模式并重启 Codex Desktop。", .success)
            reportStage?(4)
        }

        outcome.summary = outcome.verifiedChinese ? "中文界面与菜单汉化完成" : "已以目标语言模式启动 Codex Desktop"
        return outcome
    }

    private static func findMainRendererTarget(port: Int, timeoutSeconds: Double) async -> CdpTarget? {
        let start = Date()
        let deadline = start.addingTimeInterval(timeoutSeconds)
        var fallback: CdpTarget? = nil

        while Date() < deadline {
            let pages = await CdpBridge.waitForTargets(
                port: port,
                predicate: { target in
                    target.type.lowercased() == "page" && !target.url.lowercased().hasPrefix("devtools://")
                },
                timeoutSeconds: 1.5
            )

            for candidate in pages {
                if fallback == nil {
                    fallback = candidate
                }
                if let raw = try? await CdpBridge.evaluateString(
                    wsUrl: candidate.webSocketDebuggerUrl,
                    expression: ScriptAssets.buildRendererProbeScript(),
                    awaitPromise: false,
                    timeoutSeconds: 2.0
                ),
                   let dict = parseJSONDict(raw),
                   (dict["hasBridge"] as? Bool) == true {
                    return candidate
                }
            }

            if fallback != nil && Date().timeIntervalSince(start) > 5.0 {
                return fallback
            }
            try? await Task.sleep(nanoseconds: 300_000_000)
        }
        return fallback
    }

    private static func applyNativeMenu(inspectorPort: Int, reportLog: @escaping (String, LogSeverity) -> Void) async -> Bool {
        let targets = await CdpBridge.waitForTargets(port: inspectorPort, predicate: nil, timeoutSeconds: 3.5)
        guard let mainTarget = targets.first else {
            AppLogger.shared.write("inspector.unavailable")
            return false
        }

        do {
            let raw = try await CdpBridge.evaluateString(
                wsUrl: mainTarget.webSocketDebuggerUrl,
                expression: ScriptAssets.buildMenuPatchScript(),
                awaitPromise: false,
                timeoutSeconds: 5.0
            )
            AppLogger.shared.write("menu.patch \(raw)")
            let dict = parseJSONDict(raw)
            let status = (dict?["status"] as? String) ?? ""
            let changed = (dict?["changed"] as? Int) ?? 0
            if status.lowercased() == "ok" || changed > 0 {
                reportLog("原生顶部菜单汉化已完成（已同步 \(changed) 项）。", .success)
                return true
            }
        } catch {
            AppLogger.shared.write("menu.patch.error \(error.localizedDescription)")
        }
        return false
    }

    private static func verifyChineseUI(rendererPort: Int, locale: String, timeoutSeconds: Double) async -> Bool {
        let deadline = Date().addingTimeInterval(timeoutSeconds)
        let verifyScript = ScriptAssets.buildVerifyLocaleScript(expectedLocale: locale)
        let bootstrap = ScriptAssets.buildI18nBootstrapScript(locale: locale)

        while Date() < deadline {
            if let pages = try? await CdpBridge.listTargets(port: rendererPort, timeoutSeconds: 1.5) {
                for page in pages {
                    guard page.type.lowercased() == "page",
                          !page.webSocketDebuggerUrl.isEmpty,
                          !page.url.lowercased().hasPrefix("devtools://") else {
                        continue
                    }
                    _ = try? await CdpBridge.evaluateString(wsUrl: page.webSocketDebuggerUrl, expression: bootstrap, awaitPromise: false, timeoutSeconds: 2.0)
                    if let raw = try? await CdpBridge.evaluateString(wsUrl: page.webSocketDebuggerUrl, expression: verifyScript, awaitPromise: false, timeoutSeconds: 2.5) {
                        AppLogger.shared.write("verify.locale \(raw)")
                        if let dict = parseJSONDict(raw), (dict["ok"] as? Bool) == true {
                            return true
                        }
                    }
                }
            }
            try? await Task.sleep(nanoseconds: 500_000_000)
        }
        return false
    }

    private static func parseJSONDict(_ raw: String) -> [String: Any]? {
        guard let data = raw.data(using: .utf8) else { return nil }
        return (try? JSONSerialization.jsonObject(with: data, options: [])) as? [String: Any]
    }
}
