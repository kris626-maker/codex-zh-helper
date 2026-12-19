# Codex Desktop 中文启动助手 (Windows / macOS)

一款轻量、开源、无损的 **Codex Desktop 简体中文界面与原生菜单汉化启动工具**，支持自动识别 Windows（Microsoft Store / 便携版）与 macOS 客户端，不修改任何官方签名文件。

> 本项目由 **[DuApi.cc — AI 大模型统一 API 聚合平台](https://duapi.cc/)** 赞助开源与持续维护。

![DuApi Codex 中文助手界面预览](docs/preview.png)

---

## 快速下载与使用（推荐 Windows 用户）

### 第一步：下载安装包

- 点击页面右侧 **「发行版 / Releases」** → 进入 **`v1.0.0`** → 下载 **`DuApiCodexZh-Setup-1.0.0.exe`**（仅约 1.8 MB，绿色安全，无需额外安装运行库）。

### 第二步：双击安装

1. 双击运行 `DuApiCodexZh-Setup-1.0.0.exe`，按简体中文向导一键安装（默认当前用户目录，**无需管理员权限**，自动创建桌面快捷方式）。
2. 如果 Windows Defender SmartScreen 提示“Windows 已保护你的电脑”（因个人/社区开源软件未购买商业代码签名证书），点击 **「更多信息」→「仍要运行」** 即可。

### 第三步：一键中文启动

1. 打开桌面的 **「DuApi Codex 中文助手」**，程序会自动识别你本机的 Codex Desktop 版本与运行状态。
2. 点击左侧青蓝色主按钮：
   - 若 Codex 未运行：点击 **「一键中文启动」**；
   - 若 Codex 正在运行：点击 **「关闭并汉化重启」**；
3. 等待右侧三步进度条（`检测环境` → `同步语言包` → `汉化生效`）全部变绿后，Codex Desktop 即自动切换为完整简体中文界面与中文菜单。

---

## 核心特性

- **零文件侵入，官方更新不失效**：不篡改 Microsoft Store 官方 `OpenAI.Codex` 或 macOS `Codex.app` 的签名与 `asar` 文件，Codex 自动更新后仍可直接使用。
- **全链路官方简体中文**：自动激活 Codex 官方内置 `zh-CN` 语言资源、同步官方 `localeOverride` 配置，并兼容顶部原生应用菜单汉化。
- **随时切回英文原版**：左侧内置「英文原版启动」按钮，一键还原英文界面。
- **支持便携版路径**：除 Microsoft Store 版外，支持手动指定任意目录的 `Codex.exe` / `ChatGPT.exe`（macOS 支持指定 `.app`）。
- **本机代理免疫**：`127.0.0.1` 调试通信显式绕过系统代理 / VPN（Clash、ClashX、Surge 等），开启代理也能稳定生效。
- **原生轻量体验**：
  - **Windows 版**：原生 `.NET Framework 4.x WPF`，单文件仅约 250 KB，Win10 / Win11 开箱即用。
  - **macOS 版**：原生 SwiftUI + AppKit 通用二进制（支持 Apple Silicon M 系列与 Intel Mac）。

---

## 常见问题 (FAQ)

**Q1：需要每次都通过本工具启动，还是运行一次就永久生效？**
- 官方语言偏好 `localeOverride = zh-CN` 会持久保存在本地；但如果你的账号尚未被官方灰度放开 `enable_i18n` 云端开关，每次重新打开 Codex 时建议直接点击本工具启动（或使用命令行参数 `DuApiCodexZh.exe --launch-zh` 创建一键直启快捷方式）。

**Q2：电脑开着 Clash / V2Ray / Surge 等代理软件，会影响汉化吗？**
- 不会。工具内置了本机回环地址代理绕过机制，开代理状态下也能正常完成语言同步。

**Q3：支持命令行静默启动吗？**
- 支持，可在快捷方式目标或脚本中直接调用：
  ```bash
  DuApiCodexZh.exe --status     # 检测 Codex 安装状态与运行进程数
  DuApiCodexZh.exe --launch-zh  # 一键关闭并汉化重启 Codex Desktop
  DuApiCodexZh.exe --launch-en  # 一键切回英文原版并重启
  ```

**Q4：macOS 用户怎么使用？**
- macOS 原生通用版源码位于 `macos/` 目录，在 Mac 上安装 Xcode Command Line Tools（`xcode-select --install`）后运行 `./macos/build-mac.sh` 即可生成支持 M 系列 + Intel 的 `DuApiCodexZh-1.0.0-macOS-Universal.dmg` 安装镜像。

---

## 开发者自行编译

### Windows (Win10/11 原生编译，无需 Visual Studio)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

产物输出在 `dist/DuApiCodexZh.exe` 与 `dist/DuApiCodexZh-Setup-1.0.0.exe`。

### macOS (Universal arm64 + x86_64)

```bash
chmod +x macos/build-mac.sh
./macos/build-mac.sh
```

产物输出在 `dist/DuApiCodexZh-1.0.0-macOS-Universal.dmg`。

---

## 目录结构

- `src/` — Windows 版 C# WPF 源码
- `assets/` — 应用图标与内嵌汉化脚本
- `installer/` — Inno Setup 6 简体中文安装包配置
- `macos/` — macOS 原生 SwiftUI + AppKit 源码与 `.dmg` 打包脚本
- `.github/workflows/build-mac.yml` — macOS 通用版自动化构建工作流
- `docs/` — 界面预览截图

---

## 赞助支持

本项目由 **[DuApi.cc](https://duapi.cc/)** 赞助开源与维护。如果你正在寻找高并发、低延迟、稳定直连的 AI 大模型 API 聚合接口，欢迎访问官网体验：**https://duapi.cc/**

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。本工具为第三方社区汉化启动器，与 OpenAI 官方无隶属关系。
