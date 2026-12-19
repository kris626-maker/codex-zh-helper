import AppKit
import Darwin
import Foundation

enum ProcessController {
    static func scan(install: CodexInstallation) -> ProcessScanResult {
        guard install.isValid else { return .empty }
        let bundlePrefix = install.appBundlePath.hasSuffix("/")
            ? install.appBundlePath
            : install.appBundlePath + "/"
        let selfPid = getpid()

        var seen = Set<pid_t>()
        var found: [CodexProcessSnapshot] = []

        // 1. Scan full process list via /bin/ps to catch main app + Electron helpers + codex sidecars inside the .app bundle
        let proc = Process()
        proc.executableURL = URL(fileURLWithPath: "/bin/ps")
        proc.arguments = ["-axo", "pid=,comm=,args="]
        let outPipe = Pipe()
        proc.standardOutput = outPipe
        proc.standardError = FileHandle.nullDevice

        if (try? proc.run()) != nil {
            let data = outPipe.fileHandleForReading.readDataToEndOfFile()
            proc.waitUntilExit()
            if let text = String(data: data, encoding: .utf8) {
                for rawLine in text.split(separator: "\n") {
                    let line = rawLine.trimmingCharacters(in: .whitespaces)
                    guard !line.isEmpty else { continue }
                    let parts = line.split(maxSplits: 2, omittingEmptySubsequences: true, whereSeparator: { $0.isWhitespace })
                    guard parts.count >= 2, let pid = pid_t(parts[0]), pid != selfPid else { continue }
                    let comm = String(parts[1])
                    let args = parts.count >= 3 ? String(parts[2]) : comm

                    if comm.hasPrefix(bundlePrefix) || args.contains(bundlePrefix) {
                        if seen.insert(pid).inserted {
                            let shortName = URL(fileURLWithPath: comm).lastPathComponent
                            found.append(CodexProcessSnapshot(pid: pid, name: shortName, commandLine: args))
                        }
                    }
                }
            }
        }

        // 2. Also check NSWorkspace running applications by bundle URL / bundle ID
        let targetURL = URL(fileURLWithPath: install.appBundlePath).standardizedFileURL
        for app in NSWorkspace.shared.runningApplications {
            let pid = app.processIdentifier
            guard pid > 0, pid != selfPid else { continue }
            let matchesBundle = app.bundleURL?.standardizedFileURL == targetURL
            let matchesId = !install.bundleIdentifier.isEmpty && app.bundleIdentifier == install.bundleIdentifier
            if (matchesBundle || matchesId) && seen.insert(pid).inserted {
                found.append(CodexProcessSnapshot(
                    pid: pid,
                    name: app.localizedName ?? install.displayName,
                    commandLine: app.executableURL?.path ?? install.executablePath
                ))
            }
        }

        return ProcessScanResult(verified: found)
    }

    static func shutdown(
        install: CodexInstallation,
        reportLog: @escaping (String, LogSeverity) -> Void
    ) async -> ShutdownReport {
        let initial = scan(install: install)
        if initial.runningCount == 0 {
            return ShutdownReport(success: true, closedCount: 0, errorMessage: nil)
        }

        reportLog("正在关闭当前运行中的 Codex 进程（共 \(initial.runningCount) 个）...", .info)
        AppLogger.shared.write("shutdown.begin count=\(initial.runningCount)")

        // Step 1: Graceful terminate via NSWorkspace + SIGTERM
        let targetURL = URL(fileURLWithPath: install.appBundlePath).standardizedFileURL
        for app in NSWorkspace.shared.runningApplications {
            if app.bundleURL?.standardizedFileURL == targetURL ||
                (!install.bundleIdentifier.isEmpty && app.bundleIdentifier == install.bundleIdentifier) {
                app.terminate()
            }
        }
        for snap in initial.verified {
            _ = Darwin.kill(snap.pid, SIGTERM)
        }

        if await waitUntilExited(install: install, timeoutMs: 2500) {
            reportLog("原有 Codex 进程已全部关闭。", .success)
            return ShutdownReport(success: true, closedCount: initial.runningCount, errorMessage: nil)
        }

        // Step 2: Force terminate stubborn helper processes
        let remaining = scan(install: install)
        for app in NSWorkspace.shared.runningApplications {
            if app.bundleURL?.standardizedFileURL == targetURL ||
                (!install.bundleIdentifier.isEmpty && app.bundleIdentifier == install.bundleIdentifier) {
                app.forceTerminate()
            }
        }
        for snap in remaining.verified {
            _ = Darwin.kill(snap.pid, SIGKILL)
        }

        if await waitUntilExited(install: install, timeoutMs: 6000) {
            reportLog("原有 Codex 进程已完全退出。", .success)
            return ShutdownReport(success: true, closedCount: initial.runningCount, errorMessage: nil)
        }

        let finalScan = scan(install: install)
        if finalScan.runningCount == 0 {
            return ShutdownReport(success: true, closedCount: initial.runningCount, errorMessage: nil)
        }

        let err = "仍有 \(finalScan.runningCount) 个 Codex 进程未能退出，请手动退出后再试。"
        AppLogger.shared.write("shutdown.failed remaining=\(finalScan.runningCount)")
        return ShutdownReport(success: false, closedCount: 0, errorMessage: err)
    }

    private static func waitUntilExited(install: CodexInstallation, timeoutMs: Int) async -> Bool {
        let deadline = Date().addingTimeInterval(Double(timeoutMs) / 1000.0)
        while Date() < deadline {
            if scan(install: install).runningCount == 0 {
                return true
            }
            try? await Task.sleep(nanoseconds: 220_000_000)
        }
        return scan(install: install).runningCount == 0
    }
}
