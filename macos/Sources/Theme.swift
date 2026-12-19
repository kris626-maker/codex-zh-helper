import AppKit
import SwiftUI

enum DuApiPalette {
    static let windowBg = Color(hex: 0x0A0F1C)
    static let chromeBg = Color(hex: 0x0D1424)
    static let chromeBorder = Color(hex: 0x1B263B)

    static let cardBg = Color(hex: 0x111A2E)
    static let cardBorder = Color(hex: 0x1E2D4A)
    static let tileBg = Color(hex: 0x0B1222)
    static let tileBorder = Color(hex: 0x18253E)

    static let consoleBg = Color(hex: 0x070B14)
    static let consoleHeaderBg = Color(hex: 0x0D1526)
    static let consoleBorder = Color(hex: 0x17233B)

    static let textPrimary = Color(hex: 0xF1F5F9)
    static let textSecondary = Color(hex: 0x94A3B8)
    static let textMuted = Color(hex: 0x64748B)

    static let cyanPrimary = Color(hex: 0x22D3EE)
    static let skyAccent = Color(hex: 0x38BDF8)
    static let emeraldAccent = Color(hex: 0x10B981)
    static let amberAccent = Color(hex: 0xF59E0B)
    static let roseAccent = Color(hex: 0xF43F5E)

    static let cyanTintBg = Color(hex: 0x0E283A)
    static let cyanTintBorder = Color(hex: 0x164E63)
    static let emeraldTintBg = Color(hex: 0x0B2A25)
    static let emeraldTintBorder = Color(hex: 0x145345)
    static let amberTintBg = Color(hex: 0x2C2210)
    static let amberTintBorder = Color(hex: 0x5C4315)
    static let roseTintBg = Color(hex: 0x2E121B)
    static let roseTintBorder = Color(hex: 0x631E32)

    static let subtleBtnBg = Color(hex: 0x141F36)
    static let subtleBtnHover = Color(hex: 0x1B2A48)
    static let subtleBtnBorder = Color(hex: 0x243659)

    static let logInfo = Color(hex: 0xCBD5E1)
    static let logSuccess = Color(hex: 0x34D399)
    static let logWarning = Color(hex: 0xFBBF24)
    static let logError = Color(hex: 0xFB7185)

    static let brandGradient = LinearGradient(
        colors: [Color(hex: 0x06B6D4), Color(hex: 0x2563EB)],
        startPoint: .leading,
        endPoint: .trailing
    )

    static let brandGradientHover = LinearGradient(
        colors: [Color(hex: 0x22D3EE), Color(hex: 0x3B82F6)],
        startPoint: .leading,
        endPoint: .trailing
    )

    static func loadAppIconImage() -> NSImage? {
        if let url = Bundle.main.url(forResource: "AppIcon", withExtension: "png"),
           let img = NSImage(contentsOf: url) {
            return img
        }
        return NSApp.applicationIconImage
    }
}

extension Color {
    init(hex: UInt32, alpha: Double = 1.0) {
        let r = Double((hex >> 16) & 0xFF) / 255.0
        let g = Double((hex >> 8) & 0xFF) / 255.0
        let b = Double(hex & 0xFF) / 255.0
        self.init(.sRGB, red: r, green: g, blue: b, opacity: alpha)
    }
}

struct BrandGradientButtonStyle: ButtonStyle {
    var disabled: Bool = false
    @State private var isHovering = false

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .foregroundColor(disabled ? DuApiPalette.textMuted : .white)
            .background(
                Group {
                    if disabled {
                        RoundedRectangle(cornerRadius: 9, style: .continuous)
                            .fill(Color(hex: 0x1E293B))
                    } else {
                        RoundedRectangle(cornerRadius: 9, style: .continuous)
                            .fill(isHovering ? DuApiPalette.brandGradientHover : DuApiPalette.brandGradient)
                            .opacity(configuration.isPressed ? 0.85 : 1.0)
                    }
                }
            )
            .onHover { hovering in
                isHovering = hovering
            }
    }
}

struct SubtleOutlineButtonStyle: ButtonStyle {
    var accentText: Color = DuApiPalette.textSecondary
    var bg: Color = DuApiPalette.subtleBtnBg
    var hoverBg: Color = DuApiPalette.subtleBtnHover
    var border: Color = DuApiPalette.subtleBtnBorder
    var cornerRadius: CGFloat = 8
    @State private var isHovering = false

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .foregroundColor(accentText)
            .background(
                RoundedRectangle(cornerRadius: cornerRadius, style: .continuous)
                    .fill(isHovering ? hoverBg : bg)
                    .opacity(configuration.isPressed ? 0.85 : 1.0)
            )
            .overlay(
                RoundedRectangle(cornerRadius: cornerRadius, style: .continuous)
                    .stroke(border, lineWidth: 1)
            )
            .onHover { hovering in
                isHovering = hovering
            }
    }
}

struct DuApiBrandCardView: View {
    @State private var isHovering = false

    var body: some View {
        Button(action: {
            BrandConfig.openExternalURL(BrandConfig.sponsorURL)
        }) {
            VStack(alignment: .leading, spacing: 0) {
                DuApiPalette.brandGradient
                    .frame(height: 3)

                VStack(alignment: .leading, spacing: 0) {
                    HStack {
                        Text("DUAPI.CC")
                            .font(.system(size: 10.5, weight: .bold, design: .monospaced))
                            .foregroundColor(DuApiPalette.cyanPrimary)
                            .padding(.horizontal, 7)
                            .padding(.vertical, 2.5)
                            .background(
                                RoundedRectangle(cornerRadius: 4, style: .continuous)
                                    .fill(DuApiPalette.cyanTintBg)
                                    .overlay(
                                        RoundedRectangle(cornerRadius: 4, style: .continuous)
                                            .stroke(DuApiPalette.cyanTintBorder, lineWidth: 1)
                                    )
                            )
                        Spacer()
                        Text("官方技术支持")
                            .font(.system(size: 11))
                            .foregroundColor(DuApiPalette.textMuted)
                    }

                    Text(BrandConfig.promoTitle)
                        .font(.system(size: 14.5, weight: .bold))
                        .foregroundColor(DuApiPalette.textPrimary)
                        .padding(.top, 10)
                        .padding(.bottom, 8)

                    HStack(spacing: 6) {
                        chip("高并发")
                        chip("低延迟")
                        chip("稳定直连")
                    }
                    .padding(.bottom, 12)

                    HStack {
                        Text("前往控制台  duapi.cc")
                            .font(.system(size: 12, weight: .semibold))
                            .foregroundColor(DuApiPalette.skyAccent)
                        Spacer()
                        Text("↗")
                            .font(.system(size: 13, weight: .bold))
                            .foregroundColor(DuApiPalette.cyanPrimary)
                    }
                    .padding(.horizontal, 12)
                    .padding(.vertical, 8)
                    .background(
                        RoundedRectangle(cornerRadius: 8, style: .continuous)
                            .fill(isHovering ? DuApiPalette.cyanTintBg : DuApiPalette.tileBg)
                            .overlay(
                                RoundedRectangle(cornerRadius: 8, style: .continuous)
                                    .stroke(isHovering ? DuApiPalette.cyanTintBorder : DuApiPalette.tileBorder, lineWidth: 1)
                            )
                    )
                }
                .padding(.horizontal, 16)
                .padding(.top, 13)
                .padding(.bottom, 14)
            }
            .background(DuApiPalette.cardBg)
            .clipShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
            .overlay(
                RoundedRectangle(cornerRadius: 12, style: .continuous)
                    .stroke(isHovering ? DuApiPalette.cyanTintBorder : DuApiPalette.cardBorder, lineWidth: 1)
            )
        }
        .buttonStyle(.plain)
        .onHover { hovering in
            isHovering = hovering
        }
    }

    private func chip(_ label: String) -> some View {
        Text(label)
            .font(.system(size: 11))
            .foregroundColor(DuApiPalette.skyAccent)
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .background(
                RoundedRectangle(cornerRadius: 5, style: .continuous)
                    .fill(DuApiPalette.cyanTintBg)
                    .overlay(
                        RoundedRectangle(cornerRadius: 5, style: .continuous)
                            .stroke(DuApiPalette.cyanTintBorder, lineWidth: 1)
                    )
            )
    }
}
