# Casino 2.0.2

针对 `1.6.2` 与 `2.0.1` 的全屏和分辨率机制横向对比修订版，将全屏体验回退至 `1.6.2` 的原生等比缩放架构并移除显示分辨率切换。

## 1.6.2 与 2.0.1 全屏实现横向对比

| 维度 | Casino 1.6.2 (`28F5AC90...`) | Casino 2.0.1 (`EF1995E8...`) | Casino 2.0.2（本版） |
| --- | --- | --- | --- |
| `PanelSettings` 缩放 | `ScaleWithScreenSize`（`1440×900`，`Expand`） | `ConstantPixelSize`（固定 1:1 物理像素） | 回退为 `ScaleWithScreenSize`（`1440×900`，`Expand`） |
| 分辨率切换器 | 无分辨率切换，不改显示分辨率 | 五档预设下拉框（`1280×720`–`2560×1440`），调用 `Screen.SetResolution` | 移除分辨率下拉框，不切换显示分辨率 |
| 全屏渲染表现 | `Alt + Enter` 原生无边框全屏，按桌面原生像素等比放大，字体与图形清晰 | 设置切全屏时按 `1440×900` / `1920×1080` 非原生拉伸模糊；`Alt + Enter` 原生像素下界面缩成细小区域 | `Alt + Enter` 与设置「全屏显示」均直接使用当前显示器桌面原生像素无边框全屏，等比清晰缩放 |
| 窗口模式表现 | 默认 `1440×900`，可自由拖拽边缘或最大化 | 受 `preferences.json` 与注册表旧分辨率（如 `1920×1080`）覆盖 | 默认 `1440×900` 可自由调整大小，退出全屏自动恢复窗口尺寸 |

## 本版改动

- **恢复 `1.6.2` 界面等比缩放底座（`CasinoBootstrap` / `ProjectSettings` / `CasinoBuild`）**：将 `PanelSettings` 回退为 `PanelScaleMode.ScaleWithScreenSize`、`referenceResolution = 1440 × 900`、`PanelScreenMatchMode.Expand`，并保持 `allowFullscreenSwitch = 1`、`defaultIsNativeResolution = 1`、`resizableWindow = 1`。
- **移除显示分辨率切换（`CasinoInfoViews` / `CasinoController` / `Session`）**：删除 **设置** 页的分辨率选择下拉框及 `SupportedResolutions` / `resolutionWidth` / `resolutionHeight` 字段，不再提供或触发任何显示分辨率切换。
- **原生无边框全屏同步**：保留 **设置 → 全屏显示** 开关并与系统 **Alt + Enter** 双向同步；进入全屏始终读取当前显示器桌面原生像素尺寸（`FullScreenMode.FullScreenWindow`，绝不更改系统桌面分辨率），返回窗口模式时恢复窗口尺寸（默认 `1440 × 900`）。旧版含 `resolutionWidth / resolutionHeight` 的 `preferences.json` 可无缝兼容读取，并在下次保存时自动清理冗余分辨率字段。

## 运行和存档

从项目根目录运行 `Casino-Portable.exe` 游玩，或运行 `Play-Casino.cmd` 打开 Unity `6000.6.9f1` 并进入大厅 Play Mode。`preferences.json`、`achievements.json` 与 `checkpoint.json` 与 2.0.1 完全兼容。完整说明见[根目录 README](../../README.md)与[玩法说明](../../Docs/GAMEPLAY.md)。

Local archive: `Casino-2.0.2-Windows-x64.exe` · Local archive: `Casino-2.0.2-source.zip`

## 验证 · 2026-11-29

- `Tools/TestCore.ps1` **13/13 组通过**：完整覆盖牌靴与发牌概率、德州边池抽水、519 人调度救济、澳门珠盘路与大路、32 项荣誉及 2D 俱乐部平面图。
- `Tools/TestFloor.ps1` **9/9 组通过**：新增校验 `PanelSettings` 为 `ScaleWithScreenSize (1440×900, Expand)`、设置页仅保留 `toggle-fullscreen` 且无任何分辨率下拉框、旧版含 `resolutionWidth / resolutionHeight` 的 `preferences.json` 兼容加载并在保存后自动清理冗余分辨率字段。
- **Windows x64 便携版独立目录实测通过**：
  - 在仅含 `Casino-Portable.exe` 的独立目录启动，确认 `Casino 2.0.2 floor ready: 86 tables, 30 guests.`。
  - 实测 `UnityWndClass` 主窗口：窗口模式客户区精确为 **`1440 × 900`** 居中显示；开启全屏显示时客户区精确为当前显示器桌面原生像素 **`2560 × 1600`**（`(0,0)-(2560,1600)` 无边框全屏），全程未更改系统桌面分辨率。
  - 本地用户数据（`preferences.json`、`checkpoint.json`、`achievements.json`）验收前后 SHA-256 一致。
- **`Play-Casino.cmd` 实测通过**：自动打开 `Lobby.unity` 并进入 Unity `6000.6.9f1` Play Mode（日志输出 `Casino 2.0.2 floor ready: 86 tables, 30 guests.`）。

本地原始归档的 Windows 单文件 SHA-256 为 `00E009E4E4737569296E4162557F4D3ABCC760D979940C727DE7FE6BE66CF078`。

## GitHub release

- The public Windows x64 package removes local symbol paths and bundles the existing font license notice. Gameplay remains at 2.0.2. The repackaged EXE reached the lobby from a directory containing only that file, and the existing player data checksums matched before and after launch. [Download the portable EXE](https://github.com/howtocreat/Casino/releases/download/v2.0.2/Casino-2.0.2-Windows-x64-Portable.exe)
- The public package SHA-256 is `5CF8CA8FA892D9F7C9E3C2D9ED675FCB37377345E42355594776663700DAD1DB`. [GitHub release notes](https://github.com/howtocreat/Casino/releases/tag/v2.0.2)

## Android package and public source

- The local Android test APK uses ARM64, landscape orientation, and Android API 26 or later. The APK signature and embedded lobby were verified. Device launch remains untested.
- The public source repository uses Git tags for the available release history. Installer and source archive filenames above refer to local copies.
