import AppKit
import Foundation

enum BrandConfig {
    static let windowTitle = "DuApi · Codex 中文助手"
    static let headerTitle = "DuApi · Codex 中文助手"
    static let headerSubtitle = "Codex Desktop 无损中文启动与原生菜单汉化工具"
    static let versionLabel = "v1.0"
    static let fullVersion = "1.0.0"

    static let sponsorName = "DuApi.cc"
    static let sponsorURL = "https://duapi.cc/"
    static let promoTitle = "全模型 AI API 聚合平台"
    static let promoSubtitle = "访问官网控制台  https://duapi.cc/"

    static let appSupportFolder = "DuApiCodexZh"

    static func dataDirectory() -> URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support", isDirectory: true)
        let dir = base.appendingPathComponent(appSupportFolder, isDirectory: true)
        if !FileManager.default.fileExists(atPath: dir.path) {
            try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        }
        return dir
    }

    static func openExternalURL(_ urlString: String) {
        guard let url = URL(string: urlString) else { return }
        NSWorkspace.shared.open(url)
    }

    static func openDataDirectory() {
        NSWorkspace.shared.open(dataDirectory())
    }
}

final class AppLogger {
    static let shared = AppLogger()
    private let queue = DispatchQueue(label: "cc.duapi.codexzh.logger")
    private let formatter: DateFormatter

    private init() {
        let df = DateFormatter()
        df.dateFormat = "yyyy-MM-dd HH:mm:ss.SSS"
        self.formatter = df
    }

    var logFileURL: URL {
        BrandConfig.dataDirectory().appendingPathComponent("launcher.log")
    }

    func write(_ message: String) {
        guard !message.isEmpty else { return }
        let line = "[\(formatter.string(from: Date()))] \(message)\n"
        let url = logFileURL
        queue.async {
            do {
                let fm = FileManager.default
                if let attrs = try? fm.attributesOfItem(atPath: url.path),
                   let size = attrs[.size] as? UInt64,
                   size > 2 * 1024 * 1024 {
                    let backup = url.appendingPathExtension("old")
                    try? fm.removeItem(at: backup)
                    try? fm.moveItem(at: url, to: backup)
                }
                if !fm.fileExists(atPath: url.path) {
                    try line.write(to: url, atomically: true, encoding: .utf8)
                } else if let data = line.data(using: .utf8) {
                    let handle = try FileHandle(forWritingTo: url)
                    defer { try? handle.close() }
                    try handle.seekToEnd()
                    try handle.write(contentsOf: data)
                }
            } catch {
                // Ignore file logging errors
            }
        }
    }
}
