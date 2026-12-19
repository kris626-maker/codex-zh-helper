import AppKit
import Foundation
import SwiftUI

private func runCliIfRequested() -> Int32? {
    let args = Array(CommandLine.arguments.dropFirst())
    guard let first = args.first?.lowercased(),
          first == "--help" || first == "--status" || first == "--diagnose" || first == "--launch-zh" || first == "--launch-en" else {
        return nil
    }

    if first == "--help" {
        print("\(BrandConfig.headerTitle) \(BrandConfig.versionLabel) (\(BrandConfig.sponsorURL))")
        print("用法:")
        print("  DuApiCodexZh              启动图形界面")
        print("  DuApiCodexZh --status     检测 Codex 安装与运行进程状态")
        print("  DuApiCodexZh --launch-zh  直接关闭并汉化重启 Codex Desktop")
        print("  DuApiCodexZh --launch-en  直接切换回英文原版并重启 Codex Desktop")
        return 0
    }

    guard let install = CodexLocator.detect(), install.isValid else {
        print("codex=not-found")
        return 2
    }

    let scan = ProcessController.scan(install: install)
    print("codex=found")
    print("app_bundle=\(install.appBundlePath)")
    print("executable=\(install.executablePath)")
    print("version=\(install.version)")
    print("running_processes=\(scan.runningCount)")

    if first == "--status" || first == "--diagnose" {
        return 0
    }

    let targetLocale = (first == "--launch-en") ? "en-US" : "zh-CN"
    let sem = DispatchSemaphore(value: 0)
    var exitCode: Int32 = 0

    Task {
        let printer: (String, LogSeverity) -> Void = { msg, sev in
            print("[\(sev)] \(msg)")
        }
        if scan.runningCount > 0 {
            let sr = await ProcessController.shutdown(install: install, reportLog: printer)
            if !sr.success {
                print("error=\(sr.errorMessage ?? "shutdown failed")")
                exitCode = 3
                sem.signal()
                return
            }
            try? await Task.sleep(nanoseconds: 450_000_000)
        }
        let outcome = await LocalizationEngine.launchLocalized(install: install, locale: targetLocale, reportLog: printer)
        print("launched=\(outcome.launched); locale=\(outcome.localeApplied); verified=\(outcome.verifiedChinese); menu=\(outcome.menuApplied); pid=\(outcome.processId)")
        exitCode = outcome.launched ? 0 : 4
        sem.signal()
    }

    sem.wait()
    return exitCode
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var mainWindow: NSWindow?

    func applicationDidFinishLaunching(_ notification: Notification) {
        setupApplicationMenu()

        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 900, height: 648),
            styleMask: [.titled, .closable, .miniaturizable, .resizable],
            backing: .buffered,
            defer: false
        )
        window.title = BrandConfig.windowTitle
        window.minSize = NSSize(width: 780, height: 610)
        window.appearance = NSAppearance(named: .darkAqua)
        window.backgroundColor = NSColor(red: 10.0 / 255.0, green: 15.0 / 255.0, blue: 28.0 / 255.0, alpha: 1.0)
        window.contentView = NSHostingView(rootView: ContentView())
        window.center()
        window.makeKeyAndOrderFront(nil)

        self.mainWindow = window
        NSApp.activate(ignoringOtherApps: true)
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        return true
    }

    private func setupApplicationMenu() {
        let mainMenu = NSMenu()

        let appMenuItem = NSMenuItem()
        let appMenu = NSMenu()
        appMenu.addItem(withTitle: "访问 DuApi.cc 官网", action: #selector(openSponsorWebsite), keyEquivalent: "")
        appMenu.addItem(NSMenuItem.separator())
        appMenu.addItem(withTitle: "退出 \(BrandConfig.headerTitle)", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        appMenuItem.submenu = appMenu
        mainMenu.addItem(appMenuItem)

        let editMenuItem = NSMenuItem()
        let editMenu = NSMenu(title: "编辑")
        editMenu.addItem(withTitle: "复制", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        editMenu.addItem(withTitle: "全选", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        editMenuItem.submenu = editMenu
        mainMenu.addItem(editMenuItem)

        let windowMenuItem = NSMenuItem()
        let windowMenu = NSMenu(title: "窗口")
        windowMenu.addItem(withTitle: "最小化", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        windowMenu.addItem(withTitle: "关闭窗口", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        windowMenuItem.submenu = windowMenu
        mainMenu.addItem(windowMenuItem)

        NSApp.mainMenu = mainMenu
    }

    @objc private func openSponsorWebsite() {
        BrandConfig.openExternalURL(BrandConfig.sponsorURL)
    }
}

if let cliExit = runCliIfRequested() {
    exit(cliExit)
}

let app = NSApplication.shared
app.setActivationPolicy(.regular)
if let icon = DuApiPalette.loadAppIconImage() {
    app.applicationIconImage = icon
}
let delegate = AppDelegate()
app.delegate = delegate
app.run()
