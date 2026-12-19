import Darwin
import Foundation

enum MacLauncher {
    static func reserveLoopbackPort() throws -> Int {
        let fd = Darwin.socket(AF_INET, SOCK_STREAM, 0)
        if fd < 0 {
            throw NSError(domain: NSPOSIXErrorDomain, code: Int(errno), userInfo: [NSLocalizedDescriptionKey: "无法创建本机监听套接字"])
        }
        defer { Darwin.close(fd) }

        var addr = sockaddr_in()
        addr.sin_len = UInt8(MemoryLayout<sockaddr_in>.size)
        addr.sin_family = sa_family_t(AF_INET)
        addr.sin_port = 0
        addr.sin_addr = in_addr(s_addr: inet_addr("127.0.0.1"))

        let bindResult = withUnsafePointer(to: &addr) { ptr in
            ptr.withMemoryRebound(to: sockaddr.self, capacity: 1) { sockPtr in
                Darwin.bind(fd, sockPtr, socklen_t(MemoryLayout<sockaddr_in>.size))
            }
        }
        if bindResult != 0 {
            throw NSError(domain: NSPOSIXErrorDomain, code: Int(errno), userInfo: [NSLocalizedDescriptionKey: "无法分配本机调试端口"])
        }

        var boundAddr = sockaddr_in()
        var len = socklen_t(MemoryLayout<sockaddr_in>.size)
        let nameResult = withUnsafeMutablePointer(to: &boundAddr) { ptr in
            ptr.withMemoryRebound(to: sockaddr.self, capacity: 1) { sockPtr in
                Darwin.getsockname(fd, sockPtr, &len)
            }
        }
        if nameResult != 0 {
            throw NSError(domain: NSPOSIXErrorDomain, code: Int(errno), userInfo: [NSLocalizedDescriptionKey: "无法读取分配的本机端口"])
        }

        return Int(UInt16(bigEndian: boundAddr.sin_port))
    }

    static func launch(install: CodexInstallation, locale: String, rendererPort: Int, inspectorPort: Int) throws -> Int32 {
        guard install.isValid else {
            throw NSError(domain: "DuApiCodexZh", code: 2001, userInfo: [NSLocalizedDescriptionKey: "未检测到有效的 Codex Desktop 应用包"])
        }

        let targetLocale = locale.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? "zh-CN" : locale
        let args = [
            "--remote-debugging-address=127.0.0.1",
            "--remote-debugging-port=\(rendererPort)",
            "--inspect=127.0.0.1:\(inspectorPort)",
            "--lang=\(targetLocale)"
        ]

        let proc = Process()
        proc.executableURL = URL(fileURLWithPath: install.executablePath)
        proc.arguments = args

        var env = ProcessInfo.processInfo.environment
        if targetLocale.lowercased().hasPrefix("zh") {
            env["LANG"] = "zh_CN.UTF-8"
            env["LC_ALL"] = "zh_CN.UTF-8"
        } else {
            env["LANG"] = "en_US.UTF-8"
            env["LC_ALL"] = "en_US.UTF-8"
        }
        proc.environment = env
        proc.standardInput = FileHandle.nullDevice
        proc.standardOutput = FileHandle.nullDevice
        proc.standardError = FileHandle.nullDevice

        AppLogger.shared.write("launch.invoke exe=\(install.executablePath) args=\(args.joined(separator: " "))")
        try proc.run()
        return proc.processIdentifier
    }
}
