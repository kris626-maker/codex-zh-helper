import SwiftUI

struct ContentView: View {
    @StateObject private var vm = LauncherViewModel()

    var body: some View {
        VStack(spacing: 0) {
            topNavBar

            HStack(spacing: 18) {
                leftControlColumn
                    .frame(width: 326)

                rightTelemetryColumn
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
            .padding(.horizontal, 22)
            .padding(.top, 18)
            .padding(.bottom, 16)
            .frame(maxWidth: .infinity, maxHeight: .infinity)

            footerBar
        }
        .frame(minWidth: 780, idealWidth: 900, minHeight: 610, idealHeight: 648)
        .background(DuApiPalette.windowBg)
        .preferredColorScheme(.dark)
        .onAppear {
            vm.startMonitoring()
        }
        .onDisappear {
            vm.stopMonitoring()
        }
        .sheet(isPresented: $vm.showAboutSheet) {
            AboutView()
        }
        .alert(
            vm.pendingLocale.lowercased().hasPrefix("zh") ? "确认关闭并汉化重启？" : "确认切回英文原版并重启？",
            isPresented: $vm.showRestartConfirm
        ) {
            Button("取消", role: .cancel) {}
            Button(vm.pendingLocale.lowercased().hasPrefix("zh") ? "立即汉化重启" : "切回英文重启") {
                vm.confirmPendingRestart()
            }
        } message: {
            Text("检测到 Codex 当前有 \(vm.runningCount) 个活跃进程。继续操作将关闭现有窗口，并以\(vm.pendingLocale.lowercased().hasPrefix("zh") ? "简体中文" : "英文原版")模式重新拉起 Codex Desktop。")
        }
    }

    // MARK: - Top Navigation Bar
    private var topNavBar: some View {
        HStack(spacing: 10) {
            if let icon = DuApiPalette.loadAppIconImage() {
                Image(nsImage: icon)
                    .resizable()
                    .interpolation(.high)
                    .frame(width: 30, height: 30)
                    .clipShape(RoundedRectangle(cornerRadius: 7, style: .continuous))
            }

            Text(BrandConfig.headerTitle)
                .font(.system(size: 15.5, weight: .bold))
                .foregroundColor(DuApiPalette.textPrimary)

            Text(BrandConfig.versionLabel)
                .font(.system(size: 11, weight: .semibold, design: .monospaced))
                .foregroundColor(DuApiPalette.cyanPrimary)
                .padding(.horizontal, 7)
                .padding(.vertical, 2.5)
                .background(
                    RoundedRectangle(cornerRadius: 5, style: .continuous)
                        .fill(DuApiPalette.cyanTintBg)
                        .overlay(
                            RoundedRectangle(cornerRadius: 5, style: .continuous)
                                .stroke(DuApiPalette.cyanTintBorder, lineWidth: 1)
                        )
                )

            Spacer()

            Button(action: { BrandConfig.openExternalURL(BrandConfig.sponsorURL) }) {
                Text("DuApi.cc 官网 ↗")
                    .font(.system(size: 12, weight: .semibold))
                    .padding(.horizontal, 12)
                    .frame(height: 30)
            }
            .buttonStyle(SubtleOutlineButtonStyle(
                accentText: DuApiPalette.skyAccent,
                bg: DuApiPalette.cyanTintBg,
                hoverBg: Color(hex: 0x13364D),
                border: DuApiPalette.cyanTintBorder,
                cornerRadius: 7
            ))

            Button(action: { vm.showAboutSheet = true }) {
                Text("关于")
                    .font(.system(size: 12))
                    .padding(.horizontal, 12)
                    .frame(height: 30)
            }
            .buttonStyle(SubtleOutlineButtonStyle(cornerRadius: 7))
        }
        .padding(.horizontal, 22)
        .padding(.vertical, 12)
        .background(DuApiPalette.chromeBg)
        .overlay(
            Rectangle()
                .fill(DuApiPalette.chromeBorder)
                .frame(height: 1),
            alignment: .bottom
        )
    }

    // MARK: - Left Control Column
    private var leftControlColumn: some View {
        VStack(spacing: 14) {
            VStack(alignment: .leading, spacing: 0) {
                HStack {
                    Text("环境与启动控制")
                        .font(.system(size: 13.5, weight: .semibold))
                        .foregroundColor(DuApiPalette.textPrimary)
                    Spacer()
                    statusPill
                }

                HStack(spacing: 10) {
                    statTile(
                        title: "Codex 版本",
                        value: vm.versionDisplay,
                        valueColor: DuApiPalette.textPrimary,
                        subtitle: vm.sourceSubtitle
                    )
                    .frame(maxWidth: .infinity)

                    statTile(
                        title: "活跃进程",
                        value: "\(vm.runningCount) 个",
                        valueColor: vm.runningCount > 0 ? DuApiPalette.skyAccent : (vm.isInstalled ? DuApiPalette.emeraldAccent : DuApiPalette.textMuted),
                        subtitle: vm.runningCount > 0 ? "运行中" : (vm.isInstalled ? "待启动" : "未发现")
                    )
                    .frame(width: 112)
                }
                .padding(.top, 14)

                Text(vm.actionHintText)
                    .font(.system(size: 12))
                    .foregroundColor(DuApiPalette.textSecondary)
                    .lineSpacing(3.5)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, 12)

                Spacer(minLength: 10)

                Button(action: { vm.handlePrimaryAction() }) {
                    HStack(spacing: 8) {
                        Text(vm.primaryButtonSymbol)
                            .font(.system(size: 13.5, weight: .bold))
                        Text(vm.primaryButtonTitle)
                            .font(.system(size: 14, weight: .bold))
                    }
                    .frame(maxWidth: .infinity)
                    .frame(height: 44)
                }
                .disabled(vm.isBusy)
                .buttonStyle(BrandGradientButtonStyle(disabled: vm.isBusy))

                HStack(spacing: 8) {
                    Button(action: { vm.handlePathButtonClick() }) {
                        Text(vm.hasCustomOverride ? "恢复自动检测" : "指定 .app 路径")
                            .font(.system(size: 12))
                            .frame(maxWidth: .infinity)
                            .frame(height: 34)
                    }
                    .disabled(vm.isBusy)
                    .buttonStyle(SubtleOutlineButtonStyle())

                    Button(action: { vm.requestLocalization(locale: "en-US") }) {
                        Text("英文原版启动")
                            .font(.system(size: 12))
                            .frame(maxWidth: .infinity)
                            .frame(height: 34)
                    }
                    .disabled(vm.isBusy || !vm.isInstalled)
                    .buttonStyle(SubtleOutlineButtonStyle())
                }
                .padding(.top, 10)
            }
            .padding(.horizontal, 18)
            .padding(.vertical, 15)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(
                RoundedRectangle(cornerRadius: 12, style: .continuous)
                    .fill(DuApiPalette.cardBg)
                    .overlay(
                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                            .stroke(DuApiPalette.cardBorder, lineWidth: 1)
                    )
            )

            DuApiBrandCardView()
        }
    }

    private var statusPill: some View {
        let info: (String, Color, Color, Color) = {
            if vm.isBusy {
                return ("处理中", DuApiPalette.amberAccent, DuApiPalette.amberTintBg, DuApiPalette.amberTintBorder)
            }
            if !vm.isInstalled {
                return ("未检测到", DuApiPalette.roseAccent, DuApiPalette.roseTintBg, DuApiPalette.roseTintBorder)
            }
            if vm.runningCount > 0 {
                return ("正在运行", DuApiPalette.skyAccent, DuApiPalette.cyanTintBg, DuApiPalette.cyanTintBorder)
            }
            return ("已就绪", DuApiPalette.emeraldAccent, DuApiPalette.emeraldTintBg, DuApiPalette.emeraldTintBorder)
        }()

        return HStack(spacing: 6) {
            Circle()
                .fill(info.1)
                .frame(width: 7, height: 7)
            Text(info.0)
                .font(.system(size: 11.5, weight: .semibold))
                .foregroundColor(info.1)
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 3.5)
        .background(
            Capsule()
                .fill(info.2)
                .overlay(Capsule().stroke(info.3, lineWidth: 1))
        )
    }

    private func statTile(title: String, value: String, valueColor: Color, subtitle: String) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(title)
                .font(.system(size: 11))
                .foregroundColor(DuApiPalette.textMuted)
            Text(value)
                .font(.system(size: 14, weight: .bold, design: .monospaced))
                .foregroundColor(valueColor)
                .lineLimit(1)
                .truncationMode(.tail)
                .padding(.top, 2)
            Text(subtitle)
                .font(.system(size: 11))
                .foregroundColor(DuApiPalette.textSecondary)
                .lineLimit(1)
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: 9, style: .continuous)
                .fill(DuApiPalette.tileBg)
                .overlay(
                    RoundedRectangle(cornerRadius: 9, style: .continuous)
                        .stroke(DuApiPalette.tileBorder, lineWidth: 1)
                )
        )
    }

    // MARK: - Right Telemetry Column
    private var rightTelemetryColumn: some View {
        VStack(spacing: 14) {
            pipelineCard
            consoleCard
        }
    }

    private var pipelineCard: some View {
        HStack(spacing: 10) {
            pipelineStep(index: 1, title: "检测环境")
            connectorLine(done: vm.currentStage > 1)
            pipelineStep(index: 2, title: "同步语言包")
            connectorLine(done: vm.currentStage > 2)
            pipelineStep(index: 3, title: "汉化生效")
        }
        .padding(.horizontal, 18)
        .padding(.vertical, 13)
        .frame(maxWidth: .infinity)
        .background(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .fill(DuApiPalette.cardBg)
                .overlay(
                    RoundedRectangle(cornerRadius: 12, style: .continuous)
                        .stroke(DuApiPalette.cardBorder, lineWidth: 1)
                )
        )
    }

    private func pipelineStep(index: Int, title: String) -> some View {
        let isDone = vm.currentStage > index
        let isActive = vm.currentStage == index

        return HStack(spacing: 8) {
            ZStack {
                Circle()
                    .fill(isDone ? DuApiPalette.emeraldTintBg : (isActive ? DuApiPalette.cyanTintBg : DuApiPalette.tileBg))
                    .overlay(
                        Circle().stroke(
                            isDone ? DuApiPalette.emeraldAccent : (isActive ? DuApiPalette.cyanPrimary : DuApiPalette.cardBorder),
                            lineWidth: 1
                        )
                    )
                    .frame(width: 22, height: 22)

                if isDone {
                    Image(systemName: "checkmark")
                        .font(.system(size: 10, weight: .bold))
                        .foregroundColor(DuApiPalette.emeraldAccent)
                } else {
                    Text("\(index)")
                        .font(.system(size: 11, weight: .bold, design: .monospaced))
                        .foregroundColor(isActive ? DuApiPalette.cyanPrimary : DuApiPalette.textMuted)
                }
            }

            Text(title)
                .font(.system(size: 12.5, weight: .semibold))
                .foregroundColor(isDone ? DuApiPalette.logSuccess : (isActive ? DuApiPalette.textPrimary : DuApiPalette.textMuted))
        }
    }

    private func connectorLine(done: Bool) -> some View {
        RoundedRectangle(cornerRadius: 1)
            .fill(done ? DuApiPalette.emeraldAccent : DuApiPalette.cardBorder)
            .frame(height: 2)
            .frame(maxWidth: .infinity)
    }

    private var consoleCard: some View {
        VStack(spacing: 0) {
            HStack {
                HStack(spacing: 8) {
                    Circle()
                        .fill(DuApiPalette.cyanPrimary)
                        .frame(width: 7, height: 7)
                    Text("实时运行动态")
                        .font(.system(size: 12.5, weight: .semibold))
                        .foregroundColor(DuApiPalette.textPrimary)
                }

                Spacer()

                HStack(spacing: 6) {
                    Button(action: { vm.copyLogsToPasteboard() }) {
                        Text(vm.copiedFeedback ? "已复制 ✓" : "复制日志")
                            .font(.system(size: 11.5))
                            .padding(.horizontal, 10)
                            .frame(height: 26)
                    }
                    .buttonStyle(SubtleOutlineButtonStyle(
                        accentText: vm.copiedFeedback ? DuApiPalette.logSuccess : DuApiPalette.textSecondary,
                        cornerRadius: 6
                    ))

                    Button(action: { vm.clearLogs() }) {
                        Text("清空")
                            .font(.system(size: 11.5))
                            .padding(.horizontal, 10)
                            .frame(height: 26)
                    }
                    .buttonStyle(SubtleOutlineButtonStyle(cornerRadius: 6))
                }
            }
            .padding(.horizontal, 16)
            .padding(.vertical, 10)
            .background(DuApiPalette.consoleHeaderBg)
            .overlay(
                Rectangle()
                    .fill(DuApiPalette.consoleBorder)
                    .frame(height: 1),
                alignment: .bottom
            )

            ScrollViewReader { proxy in
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 6) {
                        ForEach(vm.logs) { entry in
                            HStack(alignment: .top, spacing: 10) {
                                Text(entry.timestamp)
                                    .font(.system(size: 12, design: .monospaced))
                                    .foregroundColor(DuApiPalette.textMuted)
                                Text(entry.message)
                                    .font(.system(size: 12.2, design: .monospaced))
                                    .foregroundColor(colorFor(entry.severity))
                                    .textSelection(.enabled)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                            }
                            .id(entry.id)
                        }
                    }
                    .padding(.horizontal, 16)
                    .padding(.vertical, 13)
                }
                .onChange(of: vm.logs.count) { _ in
                    if let lastId = vm.logs.last?.id {
                        withAnimation(.easeOut(duration: 0.15)) {
                            proxy.scrollTo(lastId, anchor: .bottom)
                        }
                    }
                }
            }
        }
        .background(DuApiPalette.consoleBg)
        .clipShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .stroke(DuApiPalette.consoleBorder, lineWidth: 1)
        )
    }

    private func colorFor(_ sev: LogSeverity) -> Color {
        switch sev {
        case .info: return DuApiPalette.logInfo
        case .success: return DuApiPalette.logSuccess
        case .warning: return DuApiPalette.logWarning
        case .error: return DuApiPalette.logError
        }
    }

    // MARK: - Bottom Status Footer
    private var footerBar: some View {
        HStack {
            Text("无损启动模式 · 不改动官方应用包与数字签名")
                .font(.system(size: 11.5))
                .foregroundColor(DuApiPalette.textMuted)
            Spacer()
            Button(action: { BrandConfig.openExternalURL(BrandConfig.sponsorURL) }) {
                Text("Powered by DuApi.cc · https://duapi.cc/")
                    .font(.system(size: 11.5))
                    .foregroundColor(DuApiPalette.textSecondary)
            }
            .buttonStyle(.plain)
        }
        .padding(.horizontal, 22)
        .padding(.vertical, 7)
        .background(DuApiPalette.chromeBg)
        .overlay(
            Rectangle()
                .fill(DuApiPalette.chromeBorder)
                .frame(height: 1),
            alignment: .top
        )
    }
}
