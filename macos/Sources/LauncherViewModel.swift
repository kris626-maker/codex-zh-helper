import AppKit
import Foundation
import SwiftUI
import UniformTypeIdentifiers

@MainActor
final class LauncherViewModel: ObservableObject {
    @Published var installation: CodexInstallation? = nil
    @Published var runningCount: Int = 0
    @Published var isBusy: Bool = false
    @Published var busyHint: String? = nil
    @Published var currentStage: Int = 1 // 1=Detect, 2=Sync, 3=Verify, 4=Done
    @Published var logs: [LogEntry] = []
    @Published var copiedFeedback: Bool = false
    @Published var showAboutSheet: Bool = false
    @Published var showRestartConfirm: Bool = false
    @Published var pendingLocale: String = "zh-CN"

    private var pollTimer: Timer?
    private var lastLoggedRunningCount: Int = -1
    private var hasLoggedInstall: Bool = false
    private let timeFormatter: DateFormatter

    init() {
        let df = DateFormatter()
        df.dateFormat = "HH:mm:ss"
        self.timeFormatter = df
    }

    var hasCustomOverride: Bool {
        CodexLocator.hasCustomOverride()
    }

    var isInstalled: Bool {
        installation?.isValid == true
    }

    var versionDisplay: String {
        guard let inst = installation, inst.isValid else { return "未安装" }
        return inst.version.isEmpty ? "已安装" : inst.version
    }

    var sourceSubtitle: String {
        guard let inst = installation, inst.isValid else { return "Applications" }
        return inst.isCustomSelection ? "手动指定 .app" : "应用程序目录"
    }

    var actionHintText: String {
        if isBusy, let hint = busyHint {
            return hint
        }
        guard isInstalled else {
            return "未在 /Applications 中检测到 Codex.app，请先安装 Codex Desktop 或点击下方指定 .app 路径。"
        }
        if runningCount > 0 {
            return "可一键安全关闭当前进程，并以简体中文界面和原生中文顶部菜单重新启动。"
        }
        return "Codex 已准备就绪，点击下方按钮即可直接以无损中文模式启动。"
    }

    var primaryButtonTitle: String {
        if isBusy { return "正在处理中..." }
        guard isInstalled else { return "指定 Codex.app" }
        return runningCount > 0 ? "关闭并汉化重启" : "一键中文启动"
    }

    var primaryButtonSymbol: String {
        if isBusy { return "⏳" }
        guard isInstalled else { return "＋" }
        return runningCount > 0 ? "↻" : "▶"
    }

    func startMonitoring() {
        appendLog("DuApi · Codex 中文助手已就绪，正在扫描本地环境...", severity: .info)
        Task {
            await detectAndRefresh()
            schedulePollTimer()
        }
    }

    func stopMonitoring() {
        pollTimer?.invalidate()
        pollTimer = nil
    }

    private func schedulePollTimer() {
        pollTimer?.invalidate()
        pollTimer = Timer.scheduledTimer(withTimeInterval: 2.6, repeats: true) { [weak self] _ in
            Task { @MainActor [weak self] in
                await self?.refreshProcesses(logIfZero: false)
            }
        }
    }

    func detectAndRefresh() async {
        isBusy = true
        busyHint = "正在扫描本地 Codex Desktop 应用包与运行状态..."
        currentStage = 1

        let detected = await Task.detached(priority: .userInitiated) {
            CodexLocator.detect()
        }.value

        installation = detected
        if let inst = detected, inst.isValid {
            if !hasLoggedInstall {
                appendLog("已识别 \(inst.describe())。", severity: .success)
                hasLoggedInstall = true
            }
            isBusy = false
            busyHint = nil
            await refreshProcesses(logIfZero: true)
            if currentStage < 2 {
                currentStage = 2
            }
        } else {
            runningCount = 0
            isBusy = false
            busyHint = nil
            appendLog("未检测到 Codex Desktop，请将 Codex.app 放入应用程序目录或点击左侧「指定 .app 路径」。", severity: .warning)
        }
    }

    func refreshProcesses(logIfZero: Bool) async {
        guard !isBusy, let inst = installation, inst.isValid else { return }
        let scan = await Task.detached(priority: .utility) {
            ProcessController.scan(install: inst)
        }.value

        runningCount = scan.runningCount
        if scan.runningCount != lastLoggedRunningCount {
            if scan.runningCount > 0 {
                appendLog("当前检测到 Codex 正在运行（\(scan.runningCount) 个关联进程）。", severity: .info)
            } else if logIfZero || lastLoggedRunningCount > 0 {
                appendLog("当前没有运行中的 Codex 进程，可直接点击一键中文启动。", severity: .info)
            }
            lastLoggedRunningCount = scan.runningCount
        }
    }

    func handlePrimaryAction() {
        guard !isBusy else { return }
        if !isInstalled {
            selectCustomAppBundle()
            return
        }
        requestLocalization(locale: "zh-CN")
    }

    func requestLocalization(locale: String) {
        guard !isBusy, let inst = installation, inst.isValid else { return }
        pendingLocale = locale
        Task {
            let liveScan = await Task.detached(priority: .userInitiated) {
                ProcessController.scan(install: inst)
            }.value
            runningCount = liveScan.runningCount
            if liveScan.runningCount > 0 {
                showRestartConfirm = true
            } else {
                await executeLocalization(locale: locale)
            }
        }
    }

    func confirmPendingRestart() {
        showRestartConfirm = false
        let locale = pendingLocale
        Task {
            await executeLocalization(locale: locale)
        }
    }

    func executeLocalization(locale: String) async {
        guard let inst = installation, inst.isValid else {
            appendLog("未检测到 Codex Desktop，无法启动。", severity: .warning)
            return
        }

        let isZh = locale.lowercased().hasPrefix("zh")
        isBusy = true
        busyHint = isZh ? "正在执行进程重启与中文语言包同步，请稍候..." : "正在以英文原版模式重新启动 Codex..."
        currentStage = 2

        let reportLog: (String, LogSeverity) -> Void = { [weak self] msg, sev in
            Task { @MainActor [weak self] in
                self?.appendLog(msg, severity: sev)
            }
        }
        let reportStage: (Int) -> Void = { [weak self] st in
            Task { @MainActor [weak self] in
                self?.currentStage = st
            }
        }

        let liveScan = await Task.detached(priority: .userInitiated) {
            ProcessController.scan(install: inst)
        }.value

        if liveScan.runningCount > 0 {
            let shutdown = await ProcessController.shutdown(install: inst, reportLog: reportLog)
            if !shutdown.success {
                appendLog(shutdown.errorMessage ?? "关闭原有 Codex 进程失败。", severity: .error)
                isBusy = false
                busyHint = nil
                return
            }
            try? await Task.sleep(nanoseconds: 450_000_000)
        }

        let outcome = await LocalizationEngine.launchLocalized(
            install: inst,
            locale: locale,
            reportLog: reportLog,
            reportStage: reportStage
        )

        if !outcome.launched, let err = outcome.errorMessage {
            appendLog(err, severity: .error)
        } else if outcome.launched {
            lastLoggedRunningCount = -1
        }

        isBusy = false
        busyHint = nil
        await refreshProcesses(logIfZero: false)
    }

    func handlePathButtonClick() {
        if hasCustomOverride {
            CodexLocator.clearCustomOverride()
            appendLog("已恢复自动检测模式，正在重新识别 Codex Desktop...", severity: .info)
            hasLoggedInstall = false
            lastLoggedRunningCount = -1
            Task { await detectAndRefresh() }
        } else {
            selectCustomAppBundle()
        }
    }

    func selectCustomAppBundle() {
        let panel = NSOpenPanel()
        panel.title = "选择 Codex Desktop 应用程序 (.app)"
        panel.canChooseFiles = true
        panel.canChooseDirectories = false
        panel.allowsMultipleSelection = false
        panel.allowedContentTypes = [.applicationBundle]
        panel.directoryURL = URL(fileURLWithPath: "/Applications", isDirectory: true)

        guard panel.runModal() == .OK, let selectedURL = panel.url else { return }
        do {
            let inst = try CodexLocator.saveCustomAppBundle(url: selectedURL)
            installation = inst
            hasLoggedInstall = true
            lastLoggedRunningCount = -1
            appendLog("已切换为手动路径：\(inst.describe())", severity: .success)
            Task { await refreshProcesses(logIfZero: true) }
        } catch {
            appendLog("指定应用程序失败：\(error.localizedDescription)", severity: .error)
        }
    }

    func copyLogsToPasteboard() {
        let text = logs.map { "[\($0.timestamp)] \($0.message)" }.joined(separator: "\n")
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(text, forType: .string)
        copiedFeedback = true
        Task {
            try? await Task.sleep(nanoseconds: 1_500_000_000)
            copiedFeedback = false
        }
    }

    func clearLogs() {
        logs.removeAll()
    }

    func appendLog(_ message: String, severity: LogSeverity) {
        guard !message.isEmpty else { return }
        AppLogger.shared.write(message)
        let entry = LogEntry(
            timestamp: timeFormatter.string(from: Date()),
            message: message,
            severity: severity
        )
        logs.append(entry)
    }
}
