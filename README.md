# PinNote 📌

一款追求**极致轻量、零暗病、永远钉在眼前防忘**的 Windows 原生桌面置顶便签与待办工具。

基于纯原生 **C# + WPF + Win32 API** 构建，**零第三方库依赖**，生成的独立单文件 `PinNote.exe` 仅 **`~70 KB`**，静置 CPU 占用严格 **`0.0%`**。

👉 **[前往 Releases 下载最新版 ZIP](https://github.com/matteo-gz/PinNote/releases/latest)**（推荐：`PinNote-v*-win.zip`，解压后双击 `PinNote.exe`；Windows 10 / 11 免安装）

> **关于浏览器 / SmartScreen / 杀软提示**：当前公开构建在未配置代码签名证书时是 **未 Authenticode 签名** 的原生小体积 EXE，容易被标成 “未知发布者 / 有毒 / 恶意软件” 误报。请优先下 ZIP，并用 Release 内 `SHA256SUMS.txt` 校验；完整说明与签名启用步骤见 [`docs/code-signing.md`](docs/code-signing.md)。

---

## ✨ 核心特性

- **纯粹单窗口极简理念**：拒绝满屏乱飞的多窗口弹窗，全局唯一一张专注面板（左边 `☑ 清单` 记待办、右边 `✎ 便签` 记草稿），一键精准唤醒，零心智负担。
- **真·系统级强置顶**：结合 WPF `Topmost` 与原生 Win32 `SetWindowPos(HWND_TOPMOST)` 双重保障，切换窗口不掉置顶、不抢当前输入焦点。
- **双模式一键切换**：
  - **☑ 待办清单模式**：输入事项按 `Enter` 秒加待办，勾选自动划线沉底，双击文字原地编辑，支持一键清理已完成项。
  - **✎ 自由便签模式**：整块多行自由记录草稿与备忘，支持 `Ctrl + 滚轮` 缩放字号。
- **低频设置收归右键菜单**：界面表面仅保留最高频的 `清单/便签` 切换与 `置顶` 按钮；**右键点击右下角托盘图标**（或直接**右键便签顶栏**）即可随时调节外观颜色、背景透明度、唤醒快捷键、开机自启与查看版本（`v1.2.2`）。
- **逐像素底板透明与四色主题**：支持 `100% / 75% / 50% / 25%` 四档底板半透明切换（背景透视底层内容的同时保持便签文字本身 100% 锐利清晰）；内置 **暖阳黄、薄荷绿、晴空蓝、极夜灰** 四套零分配冻结画刷主题。
- **工业级防丢与防暗病设计**：
  - **原子防断电存储**：`300ms` 防抖 + 失焦/关机立即落盘，采用 `.tmp` 物理刷盘（`WriteThrough`）+ `File.Replace` 原子替换并保留 `.bak` 自愈恢复备份。
  - **多屏越界自愈**：拔掉外接显示器或分辨率变化时，自动将屏幕外的便签拉回主屏安全区域。
  - **高清屏锐利渲染**：内置 `PerMonitorV2` 高分屏感知清单，多显示器不同缩放比下字体始终清晰。

---

## 🚀 零依赖一键编译

Windows 10 / 11 系统自带所需原生编译器与运行库，**无需安装 Visual Studio 或额外 SDK**，克隆仓库后在 PowerShell 执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

约 1 秒即可在 `dist\PinNote.exe` 生成独立单文件成品，双击即用。

可选本地 Authenticode 签名（需自备代码签名证书）：

```powershell
$env:PINNOTE_SIGN_PFX = "C:\path\to\codesign.pfx"
$env:PINNOTE_SIGN_PASSWORD = "<pfx-password>"
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

CI 发版签名、SmartScreen 声誉与向 Microsoft 提交误报等步骤见 [`docs/code-signing.md`](docs/code-signing.md)。

---

## ⌨️ 常用快捷键

| 快捷键 | 功能 |
| :--- | :--- |
| `Ctrl + Alt + S` *(可在设置中自定义)* | 全局一键唤醒并聚焦便签输入框 |
| `Ctrl + T` | 切换便签置顶状态 |
| `Ctrl + Tab` / `Ctrl + M` | 在「清单模式」与「便签模式」间切换 |
| `Ctrl + ,` | 打开「设置与关于」窗口 |
| `Ctrl + 鼠标滚轮`（或 `Ctrl + +/-/0`） | 放大 / 缩小 / 重置字号 |

---

## 📂 数据存储位置

- **默认模式**：自动保存在 `%LOCALAPPDATA%\PinNote\notes.json`（含自动备份 `notes.json.bak`）。
- **纯便携模式（U 盘随身带）**：在 `PinNote.exe` 同级目录新建一个空文件 `portable.flag`，数据将自动改为保存在同级 `data\notes.json` 目录中。
