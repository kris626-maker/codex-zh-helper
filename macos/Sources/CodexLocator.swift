import AppKit
import Foundation

enum CodexLocator {
    private static var customPathFile: URL {
        BrandConfig.dataDirectory().appendingPathComponent("custom-app-path.txt")
    }

    static func hasCustomOverride() -> Bool {
        guard let p = loadCustomOverride() else { return false }
        return FileManager.default.fileExists(atPath: p)
    }

    static func clearCustomOverride() {
        try? FileManager.default.removeItem(at: customPathFile)
        AppLogger.shared.write("custom.override.cleared")
    }

    static func saveCustomAppBundle(url: URL) throws -> CodexInstallation {
        let bundleURL = normalizeAppBundleURL(url)
        guard let install = inspectAppBundle(at: bundleURL, isCustom: true, requireCodexSignature: false) else {
            throw NSError(
                domain: "DuApiCodexZh",
                code: 1001,
                userInfo: [NSLocalizedDescriptionKey: "所选应用不是有效的 Electron 版 Codex Desktop（缺少 Contents/Resources/app.asar）。"]
            )
        }
        try install.appBundlePath.write(to: customPathFile, atomically: true, encoding: .utf8)
        AppLogger.shared.write("custom.override.saved \(install.appBundlePath)")
        return install
    }

    static func detect() -> CodexInstallation? {
        // 1. User custom override first
        if let customPath = loadCustomOverride() {
            let url = URL(fileURLWithPath: customPath)
            if let inst = inspectAppBundle(at: url, isCustom: true, requireCodexSignature: false) {
                return inst
            }
        }

        // 2. Standard macOS Applications directories
        let homeApps = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Applications", isDirectory: true)
        let directCandidates: [(URL, Bool)] = [
            (URL(fileURLWithPath: "/Applications/Codex.app"), false),
            (homeApps.appendingPathComponent("Codex.app"), false),
            (URL(fileURLWithPath: "/Applications/OpenAI Codex.app"), false),
            (homeApps.appendingPathComponent("OpenAI Codex.app"), false),
            // ChatGPT.app only accepted automatically if it contains Codex Electron runtime
            (URL(fileURLWithPath: "/Applications/ChatGPT.app"), true),
            (homeApps.appendingPathComponent("ChatGPT.app"), true)
        ]

        for (candidate, requireCodex) in directCandidates {
            if let inst = inspectAppBundle(at: candidate, isCustom: false, requireCodexSignature: requireCodex) {
                return inst
            }
        }

        // 3. LaunchServices lookup by known Codex bundle IDs
        let knownBundleIDs = [
            "com.openai.codex",
            "com.openai.codex.desktop",
            "com.openai.codex-desktop"
        ]
        for bid in knownBundleIDs {
            if let appURL = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bid),
               let inst = inspectAppBundle(at: appURL, isCustom: false, requireCodexSignature: false) {
                return inst
            }
        }

        return nil
    }

    private static func loadCustomOverride() -> String? {
        guard let raw = try? String(contentsOf: customPathFile, encoding: .utf8) else { return nil }
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        return trimmed.isEmpty ? nil : trimmed
    }

    private static func normalizeAppBundleURL(_ url: URL) -> URL {
        var current = url.standardizedFileURL
        while current.path != "/" {
            if current.pathExtension.lowercased() == "app" {
                return current
            }
            current.deleteLastPathComponent()
        }
        return url.standardizedFileURL
    }

    private static func inspectAppBundle(at appURL: URL, isCustom: Bool, requireCodexSignature: Bool) -> CodexInstallation? {
        let fm = FileManager.default
        guard fm.fileExists(atPath: appURL.path) else { return nil }

        let contentsURL = appURL.appendingPathComponent("Contents", isDirectory: true)
        let infoPlistURL = contentsURL.appendingPathComponent("Info.plist")
        let resourcesURL = contentsURL.appendingPathComponent("Resources", isDirectory: true)
        let asarURL = resourcesURL.appendingPathComponent("app.asar")

        // Must be an Electron app containing app.asar
        guard fm.fileExists(atPath: asarURL.path) else { return nil }

        guard let plistData = try? Data(contentsOf: infoPlistURL),
              let plistObj = try? PropertyListSerialization.propertyList(from: plistData, options: [], format: nil),
              let dict = plistObj as? [String: Any] else {
            return nil
        }

        let bundleId = (dict["CFBundleIdentifier"] as? String) ?? ""
        let execName = (dict["CFBundleExecutable"] as? String) ?? ""
        let shortVer = (dict["CFBundleShortVersionString"] as? String) ?? ""
        let buildVer = (dict["CFBundleVersion"] as? String) ?? ""
        let displayName = (dict["CFBundleDisplayName"] as? String)
            ?? (dict["CFBundleName"] as? String)
            ?? appURL.deletingPathExtension().lastPathComponent

        guard !execName.isEmpty else { return nil }
        let execURL = contentsURL.appendingPathComponent("MacOS", isDirectory: true).appendingPathComponent(execName)
        guard fm.isExecutableFile(atPath: execURL.path) else { return nil }

        if requireCodexSignature {
            let hasCodexBin = fm.fileExists(atPath: resourcesURL.appendingPathComponent("codex").path)
            let hasWebviewAsar = fm.fileExists(atPath: resourcesURL.appendingPathComponent("webview.asar").path)
            let idHasCodex = bundleId.lowercased().contains("codex")
            if !hasCodexBin && !hasWebviewAsar && !idHasCodex {
                return nil
            }
        }

        let version = !shortVer.isEmpty ? shortVer : buildVer
        return CodexInstallation(
            appBundlePath: appURL.path,
            executablePath: execURL.path,
            bundleIdentifier: bundleId,
            displayName: displayName,
            version: version,
            isCustomSelection: isCustom
        )
    }
}
