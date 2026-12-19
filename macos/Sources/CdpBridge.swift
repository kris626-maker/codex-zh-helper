import Foundation

enum CdpBridge {
    private static let noProxySession: URLSession = {
        let cfg = URLSessionConfiguration.ephemeral
        cfg.connectionProxyDictionary = [:] // Bypass ClashX / Surge / system proxies for 127.0.0.1
        cfg.timeoutIntervalForRequest = 10
        cfg.timeoutIntervalForResource = 15
        cfg.requestCachePolicy = .reloadIgnoringLocalCacheData
        return URLSession(configuration: cfg)
    }()

    private static let idLock = NSLock()
    private static var nextCommandId = 100

    private static func allocateCommandId() -> Int {
        idLock.lock()
        defer { idLock.unlock() }
        nextCommandId += 1
        return nextCommandId
    }

    static func listTargets(port: Int, timeoutSeconds: Double = 2.0) async throws -> [CdpTarget] {
        guard let url = URL(string: "http://127.0.0.1:\(port)/json/list") else {
            return []
        }
        var req = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: timeoutSeconds)
        req.httpMethod = "GET"
        let (data, _) = try await withTimeout(seconds: timeoutSeconds) {
            try await noProxySession.data(for: req)
        }
        return parseTargets(from: data)
    }

    static func waitForTargets(
        port: Int,
        predicate: ((CdpTarget) -> Bool)? = nil,
        timeoutSeconds: Double
    ) async -> [CdpTarget] {
        let deadline = Date().addingTimeInterval(timeoutSeconds)
        while Date() < deadline {
            if let all = try? await listTargets(port: port, timeoutSeconds: 1.5) {
                let matched = all.filter { target in
                    guard !target.webSocketDebuggerUrl.isEmpty else { return false }
                    if let pred = predicate {
                        return pred(target)
                    }
                    return true
                }
                if !matched.isEmpty {
                    return matched
                }
            }
            try? await Task.sleep(nanoseconds: 250_000_000)
        }
        return []
    }

    static func installNewDocumentScript(wsUrl: String, scriptSource: String, timeoutSeconds: Double = 6.0) async throws {
        _ = try? await sendCommand(wsUrl: wsUrl, method: "Page.enable", params: [:], timeoutSeconds: timeoutSeconds)
        _ = try await sendCommand(
            wsUrl: wsUrl,
            method: "Page.addScriptToEvaluateOnNewDocument",
            params: ["source": scriptSource],
            timeoutSeconds: timeoutSeconds
        )
    }

    static func evaluateString(
        wsUrl: String,
        expression: String,
        awaitPromise: Bool,
        timeoutSeconds: Double = 8.0
    ) async throws -> String {
        let resp = try await sendCommand(
            wsUrl: wsUrl,
            method: "Runtime.evaluate",
            params: [
                "expression": expression,
                "returnByValue": true,
                "awaitPromise": awaitPromise
            ],
            timeoutSeconds: timeoutSeconds
        )
        return try extractEvaluationValue(resp)
    }

    static func sendCommand(
        wsUrl: String,
        method: String,
        params: [String: Any],
        timeoutSeconds: Double
    ) async throws -> [String: Any] {
        guard let url = URL(string: wsUrl) else {
            throw NSError(domain: "DuApiCodexZh", code: 3001, userInfo: [NSLocalizedDescriptionKey: "无效的调试 WebSocket 地址"])
        }

        let cmdId = allocateCommandId()
        let payload: [String: Any] = [
            "id": cmdId,
            "method": method,
            "params": params
        ]
        let reqData = try JSONSerialization.data(withJSONObject: payload, options: [])
        guard let reqText = String(data: reqData, encoding: .utf8) else {
            throw NSError(domain: "DuApiCodexZh", code: 3002, userInfo: [NSLocalizedDescriptionKey: "CDP JSON 序列化失败"])
        }

        let wsTask = noProxySession.webSocketTask(with: url)
        wsTask.maximumMessageSize = 16 * 1024 * 1024
        wsTask.resume()

        defer {
            wsTask.cancel(with: .normalClosure, reason: nil)
        }

        return try await withTimeout(seconds: timeoutSeconds) {
            try await wsTask.send(.string(reqText))
            while true {
                let message = try await wsTask.receive()
                let rawData: Data
                switch message {
                case .string(let s):
                    rawData = Data(s.utf8)
                case .data(let d):
                    rawData = d
                @unknown default:
                    continue
                }

                guard let obj = try? JSONSerialization.jsonObject(with: rawData, options: []) as? [String: Any] else {
                    continue
                }
                if let respId = obj["id"] as? Int, respId == cmdId {
                    return obj
                }
            }
        }
    }

    private static func extractEvaluationValue(_ resp: [String: Any]) throws -> String {
        if let err = resp["error"] {
            throw NSError(domain: "DuApiCodexZh", code: 3003, userInfo: [NSLocalizedDescriptionKey: "CDP error: \(err)"])
        }
        guard let resultDict = resp["result"] as? [String: Any] else {
            return ""
        }
        if let exc = resultDict["exceptionDetails"] {
            throw NSError(domain: "DuApiCodexZh", code: 3004, userInfo: [NSLocalizedDescriptionKey: "JS exception: \(exc)"])
        }
        guard let inner = resultDict["result"] as? [String: Any] else {
            return ""
        }
        if let str = inner["value"] as? String {
            return str
        }
        if let val = inner["value"] {
            return String(describing: val)
        }
        return ""
    }

    private static func parseTargets(from data: Data) -> [CdpTarget] {
        guard let arr = try? JSONSerialization.jsonObject(with: data, options: []) as? [[String: Any]] else {
            return []
        }
        return arr.map { item in
            CdpTarget(
                id: (item["id"] as? String) ?? "",
                type: (item["type"] as? String) ?? "",
                title: (item["title"] as? String) ?? "",
                url: (item["url"] as? String) ?? "",
                webSocketDebuggerUrl: (item["webSocketDebuggerUrl"] as? String) ?? ""
            )
        }
    }

    private static func withTimeout<T>(seconds: Double, operation: @escaping () async throws -> T) async throws -> T {
        try await withThrowingTaskGroup(of: T.self) { group in
            group.addTask {
                try await operation()
            }
            group.addTask {
                try await Task.sleep(nanoseconds: UInt64(max(0.1, seconds) * 1_000_000_000))
                throw NSError(domain: "DuApiCodexZh", code: 3005, userInfo: [NSLocalizedDescriptionKey: "本机调试通道请求超时"])
            }
            guard let first = try await group.next() else {
                throw NSError(domain: "DuApiCodexZh", code: 3006, userInfo: [NSLocalizedDescriptionKey: "未知异步错误"])
            }
            group.cancelAll()
            return first
        }
    }
}
