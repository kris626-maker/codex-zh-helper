import SwiftUI

struct AboutView: View {
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack(spacing: 14) {
                if let icon = DuApiPalette.loadAppIconImage() {
                    Image(nsImage: icon)
                        .resizable()
                        .interpolation(.high)
                        .frame(width: 46, height: 46)
                        .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
                }
                VStack(alignment: .leading, spacing: 3) {
                    Text("\(BrandConfig.headerTitle)  \(BrandConfig.versionLabel)")
                        .font(.system(size: 17.5, weight: .bold))
                        .foregroundColor(DuApiPalette.textPrimary)
                    Text(BrandConfig.headerSubtitle)
                        .font(.system(size: 12))
                        .foregroundColor(DuApiPalette.textSecondary)
                }
                Spacer()
            }

            VStack(alignment: .leading, spacing: 6) {
                Text("核心特性说明：")
                    .font(.system(size: 12.5, weight: .semibold))
                    .foregroundColor(DuApiPalette.textPrimary)
                Text("• 零文件侵入：不修改官方 Codex.app 应用包或数字签名")
                Text("• 自动识别：支持 /Applications 与 LaunchServices 定位，支持手动选择 .app")
                Text("• 全链路汉化：自动启用官方简体中文语言包并同步 macOS 顶部原生菜单")
                Text("• 代理兼容：本机 127.0.0.1 调试连接自动绕过 ClashX / Surge 系统代理")
            }
            .font(.system(size: 12))
            .foregroundColor(DuApiPalette.textSecondary)
            .lineSpacing(3)
            .padding(14)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: 10, style: .continuous)
                    .fill(DuApiPalette.cardBg)
                    .overlay(
                        RoundedRectangle(cornerRadius: 10, style: .continuous)
                            .stroke(DuApiPalette.cardBorder, lineWidth: 1)
                    )
            )

            DuApiBrandCardView()

            HStack {
                Button(action: { BrandConfig.openDataDirectory() }) {
                    Text("打开本地日志目录")
                        .font(.system(size: 12.5))
                        .padding(.horizontal, 14)
                        .frame(height: 34)
                }
                .buttonStyle(SubtleOutlineButtonStyle(accentText: DuApiPalette.textPrimary))

                Spacer()

                Button(action: { dismiss() }) {
                    Text("关闭")
                        .font(.system(size: 12.5, weight: .semibold))
                        .frame(width: 84, height: 34)
                }
                .buttonStyle(BrandGradientButtonStyle())
            }
            .padding(.top, 2)
        }
        .padding(24)
        .frame(width: 490)
        .background(DuApiPalette.windowBg)
        .preferredColorScheme(.dark)
    }
}
