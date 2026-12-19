#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
SRC_DIR="${SCRIPT_DIR}/Sources"
RES_DIR="${SCRIPT_DIR}/Resources"
BUILD_DIR="${ROOT_DIR}/build/macos"
DIST_DIR="${ROOT_DIR}/dist"

APP_NAME="DuApiCodexZh"
APP_VERSION="1.0.0"
APP_BUNDLE="${DIST_DIR}/${APP_NAME}.app"
DMG_PATH="${DIST_DIR}/${APP_NAME}-${APP_VERSION}-macOS-Universal.dmg"
ZIP_PATH="${DIST_DIR}/${APP_NAME}-${APP_VERSION}-macOS-Universal.zip"

mkdir -p "${BUILD_DIR}" "${DIST_DIR}"
rm -rf "${BUILD_DIR:?}"/* "${APP_BUNDLE}" "${DMG_PATH}" "${ZIP_PATH}"

SDK_PATH="$(xcrun --show-sdk-path --sdk macosx)"
SWIFT_FILES=(
  "${SRC_DIR}/BrandConfig.swift"
  "${SRC_DIR}/Models.swift"
  "${SRC_DIR}/ScriptAssets.swift"
  "${SRC_DIR}/CodexLocator.swift"
  "${SRC_DIR}/ProcessController.swift"
  "${SRC_DIR}/MacLauncher.swift"
  "${SRC_DIR}/CdpBridge.swift"
  "${SRC_DIR}/LocalizationEngine.swift"
  "${SRC_DIR}/Theme.swift"
  "${SRC_DIR}/LauncherViewModel.swift"
  "${SRC_DIR}/AboutView.swift"
  "${SRC_DIR}/ContentView.swift"
  "${SRC_DIR}/main.swift"
)

COMMON_FLAGS=(
  -swift-version 5
  -O
  -sdk "${SDK_PATH}"
  -framework AppKit
  -framework SwiftUI
  -framework Foundation
  -framework UniformTypeIdentifiers
)

echo "[1/5] Compiling Apple Silicon (arm64) binary..."
xcrun swiftc "${COMMON_FLAGS[@]}" \
  -target arm64-apple-macos13.0 \
  -o "${BUILD_DIR}/${APP_NAME}-arm64" \
  "${SWIFT_FILES[@]}"

echo "[2/5] Compiling Intel (x86_64) binary..."
xcrun swiftc "${COMMON_FLAGS[@]}" \
  -target x86_64-apple-macos13.0 \
  -o "${BUILD_DIR}/${APP_NAME}-x86_64" \
  "${SWIFT_FILES[@]}"

echo "[3/5] Creating Universal Binary and generating AppIcon.icns..."
lipo -create \
  "${BUILD_DIR}/${APP_NAME}-arm64" \
  "${BUILD_DIR}/${APP_NAME}-x86_64" \
  -output "${BUILD_DIR}/${APP_NAME}"
strip -x "${BUILD_DIR}/${APP_NAME}"

ICONSET_DIR="${BUILD_DIR}/AppIcon.iconset"
mkdir -p "${ICONSET_DIR}"
SRC_PNG="${RES_DIR}/AppIcon.png"
if [[ ! -f "${SRC_PNG}" ]]; then
  SRC_PNG="${ROOT_DIR}/assets/AppIcon.png"
fi

for sz in 16 32 128 256 512; do
  sips -z "${sz}" "${sz}" "${SRC_PNG}" --out "${ICONSET_DIR}/icon_${sz}x${sz}.png" >/dev/null
  sz2=$((sz * 2))
  sips -z "${sz2}" "${sz2}" "${SRC_PNG}" --out "${ICONSET_DIR}/icon_${sz}x${sz}@2x.png" >/dev/null
done
iconutil -c icns "${ICONSET_DIR}" -o "${BUILD_DIR}/AppIcon.icns"

echo "[4/5] Assembling ${APP_NAME}.app bundle..."
mkdir -p "${APP_BUNDLE}/Contents/MacOS" "${APP_BUNDLE}/Contents/Resources"
cp "${BUILD_DIR}/${APP_NAME}" "${APP_BUNDLE}/Contents/MacOS/${APP_NAME}"
chmod +x "${APP_BUNDLE}/Contents/MacOS/${APP_NAME}"
cp "${SCRIPT_DIR}/Info.plist" "${APP_BUNDLE}/Contents/Info.plist"
cp "${BUILD_DIR}/AppIcon.icns" "${APP_BUNDLE}/Contents/Resources/AppIcon.icns"
cp "${SRC_PNG}" "${APP_BUNDLE}/Contents/Resources/AppIcon.png"

SIGN_ID="${SIGN_IDENTITY:--}"
codesign --force --deep --sign "${SIGN_ID}" "${APP_BUNDLE}"

echo "[5/5] Packaging macOS DMG installer & ZIP archive..."
DMG_STAGE="${BUILD_DIR}/dmg-stage"
mkdir -p "${DMG_STAGE}"
cp -R "${APP_BUNDLE}" "${DMG_STAGE}/"
ln -s /Applications "${DMG_STAGE}/Applications"

cat <<'EOF' > "${DMG_STAGE}/首次打开说明.txt"
DuApi · Codex 中文助手 (macOS 通用版)
官网：https://duapi.cc/

安装步骤：
1. 将「DuApiCodexZh.app」拖入右侧的「Applications（应用程序）」文件夹。
2. 首次打开若 macOS 提示“无法验证开发者”或“已损坏”：
   - 方法 A：在「应用程序」中右键点击「DuApiCodexZh.app」-> 选择「打开」-> 点击「仍要打开」。
   - 方法 B：打开「终端」执行以下命令放行隔离属性后即可直接双击打开：
     xattr -cr /Applications/DuApiCodexZh.app
EOF

hdiutil create \
  -volname "DuApi Codex 中文助手" \
  -srcfolder "${DMG_STAGE}" \
  -ov \
  -format UDZO \
  "${DMG_PATH}"

ditto -c -k --sequesterRsrc --keepParent "${APP_BUNDLE}" "${ZIP_PATH}"

echo "========================================="
echo "Built macOS Universal artifacts:"
echo "  App: ${APP_BUNDLE}"
echo "  DMG: ${DMG_PATH}"
echo "  ZIP: ${ZIP_PATH}"
lipo -info "${APP_BUNDLE}/Contents/MacOS/${APP_NAME}"
shasum -a 256 "${DMG_PATH}"
echo "========================================="
