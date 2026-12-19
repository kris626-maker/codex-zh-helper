import Foundation

enum LogSeverity {
    case info
    case success
    case warning
    case error
}

struct LogEntry: Identifiable {
    let id = UUID()
    let timestamp: String
    let message: String
    let severity: LogSeverity
}

struct CodexInstallation {
    let appBundlePath: String
    let executablePath: String
    let bundleIdentifier: String
    let displayName: String
    let version: String
    let isCustomSelection: Bool

    var isValid: Bool {
        !appBundlePath.isEmpty && !executablePath.isEmpty && FileManager.default.isExecutableFile(atPath: executablePath)
    }

    func describe() -> String {
        let sourceTag = isCustomSelection ? "手动指定" : "应用程序"
        if !version.isEmpty {
            return "\(displayName) (\(sourceTag))，版本 \(version)"
        }
        return "\(displayName) (\(sourceTag)) — \(appBundlePath)"
    }
}

struct CodexProcessSnapshot {
    let pid: pid_t
    let name: String
    let commandLine: String
}

struct ProcessScanResult {
    let verified: [CodexProcessSnapshot]

    var runningCount: Int {
        verified.count
    }

    static let empty = ProcessScanResult(verified: [])
}

struct ShutdownReport {
    let success: Bool
    let closedCount: Int
    let errorMessage: String?
}

struct CdpTarget {
    let id: String
    let type: String
    let title: String
    let url: String
    let webSocketDebuggerUrl: String
}

struct LaunchOutcome {
    var launched: Bool = false
    var localeApplied: Bool = false
    var verifiedChinese: Bool = false
    var menuApplied: Bool = false
    var processId: Int32 = 0
    var rendererPort: Int = 0
    var inspectorPort: Int = 0
    var summary: String = ""
    var errorMessage: String? = nil
}
