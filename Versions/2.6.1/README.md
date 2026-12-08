# Casino 2.6.1 · Phase 4B

版本 `2.6.1` 在 `2.6.0`（Phase 4A 联机协议 v4）基础上完成 **阶段 4B：联机牌桌翻牌动效、右侧聊天抽屉、按人屏蔽动效、外观与自定义头像同步，以及房主看不见互动动效 Bug 彻底修复**。

## 相较 2.6.0 的用户可见改动

1. **彻底修复房主有时看不见互动动效 Bug**：
   - 将联机房间外壳与 `partyEffects` 互动特效叠层彻底与 `roomBody.Clear()`、`Waiting ↔ Playing` 及 `Finished` 结算榜切换解耦，不再在阶段切换或局部刷新时误删正在飞行中的道具特效与气泡。
   - 在每次重建前缓存有效座位与底池坐标（`CaptureLiveAnchors`），并提供基于 8 席椭圆环与等待席布局的确定性回退坐标，杜绝 `layout.width == 0` 导致 `pendingSocial` 队列挂起或起止锚点退化到画面中央重叠。
   - 飞行动画（`PartyMotion`）、浮动气泡与延迟音效改由主循环统一按帧推进，保障后台切回与本机回环房主接收任意 `PartyReply.Social` 均稳定触发动画与音效。

2. **牌局内按玩家单独屏蔽互动动效**：
   - 联机牌桌点击任意其他玩家头像打开名片卡时，新增 **「屏蔽此玩家动效」** 开关（默认关闭，仅在当前房间内生效，支持随时取消）。
   - 开启后，该玩家发出的全部互动道具（含整蛊与金龙贺岁 / 香槟雨等高级特效）在本机静默转为极简文字提示，不播放动画与音效，且不影响其他玩家。

3. **房主下一手发牌节奏设置与全员确认 UI**：
   - 房主建房设置新增 **「下一手发牌节奏」** 下拉选项：`5 秒（默认）` / `8 秒` / `手动`，并同步展示在房间大厅与等待厅摘要中。
   - `BetweenHands` 结算阶段，所有在线玩家底部均显示 **「下一手」** 按钮，动态展示 `(已确认/在线人数 · 剩余秒数)`（或 `手动`）；点击后切换为 **「已确认下一手」** 状态，并在已确认玩家座位旁显示 `✓ 已确认下一手` 徽标。全员确认或倒计时结束即自动发下一手。

4. **联机翻牌 2D 伪 3D 小动画 & Phase 2 外观与自定义头像同步**：
   - 为公共牌（翻牌 3 张错峰揭晓、转牌与河牌悬念微停）及起手底牌/摊牌加入 `scaleX: 1 → 0 → 1` 亮金边翻转动画并播放 `CardFlip` 音效；开启 **「精简动画」** 时立即揭晓。
   - 联机接入卡背皮肤、房主/本地传说牌局背景、筹码主题、四色/黑金牌面、限定流光头像框（`frame-lantern` / `frame-pearl`）以及高级互动特效（`金龙贺岁` / `香槟雨`）。
   - 客户端连接时自动将本地自定义头像规范化编码为符合协议 v4 限制（≤ 128×128、≤ 12 KiB、纯 IHDR/IDAT/IEND）的静态 PNG 并上传；客户端缓存并实时更新通过 `AvatarBlob` 收到的远端玩家自定义八角头像，解码失败自动回退矢量徽章。

5. **右侧可拉出自由聊天抽屉**：
   - 联机桌面右侧边缘常驻半透明鎏金拉手（收起时显示未读消息红点/计数），点击或按快捷键 **`T`** 平滑滑出 304px 宽半透明聊天面板（覆盖右侧不挤压椭圆牌桌），按 **`Esc`** 或点击 **「收起」** 关闭。
   - 聊天区聚合显示玩家自由发言（纯文本渲染）、预设短语与关键牌局系统播报（涨盲、主/边池结算）；底部支持回车发送、80 字上限提示与 1.2 秒发言冷却倒计时。
   - 自由发言同步在对应玩家座位旁弹出简短气泡，可在 **设置 → 联机设置 → 牌桌聊天座位气泡** 开关（默认开启，持久化至 `preferences.json`）。

## 存档与协议兼容性

- 继续使用联机协议 **v4**，与 `2.6.0` 协议字段完全兼容（建议房主与客机均使用 `2.6.1`）。
- 既有 `preferences.json`、`account.json`、单机存档及 `Multiplayer/profile-*.json` 无需迁移直接兼容；新增偏好字段 `showLanChatBubbles` 默认为 `true`。

## 运行方式

- **便携游玩**：直接运行根目录 `Casino-Portable.exe`（或归档文件 `Versions/2.6.1/Casino-2.6.1-Windows-x64.exe`）。
- **源码调试**：在项目根目录运行 `Play-Casino.cmd`，或使用 Unity `6000.6.9f1` 打开工程执行 `Casino → Play Lobby`。
- **单机双开联机测试**：运行 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\LaunchDualLanTest.ps1`。

## 实测结果（Windows 11 x64 · Unity 6000.6.9f1 · .NET 11 SDK）

- **`Tools/TestCore.ps1`**：**36/36 套件全部通过**（`CASINO_CORE_TESTS PASS: 36 suites.`）。
- **`Tools/TestFloor.ps1`**：**13/13 套件全部通过**（`CASINO_FLOOR_SMOKE PASS: 2.6.1 verified, 13 suites.`），新增 Suite 13 覆盖 `ShowLanChatBubbles` 设置持久化、高噪点图片严格 PNG 编码与 `PartyAvatar` 校验/解码回退、翻牌金边及联机外观组件初始化。
- **`Tools/LaunchDualLanTest.ps1 -Smoke`（UDP 自动发现双开）**：房主与客机 **双端 PASS**，完整验证 `party-next-hand-seconds` 下拉框、名片卡按人屏蔽动效开关、右侧聊天抽屉收发与未读计数、房主与客机双向道具动画与气泡、全员 `BetweenHands` 确认下一手、+3 局加赛投票、涨盲、断线结算与端口复用。
- **`Tools/LaunchDualLanTest.ps1 -Smoke -Direct`（IPv4 回环直连双开）**：房主与客机 **双端 PASS**。
- **独立目录单文件便携 EXE 实测（`-casino-smoke solo`）**：**PASS**（`CASINO_LAUNCH_SMOKE PASS: 2.6.1 · solo menu, profiles, 10 games, 86 tables, settings, honors and 12 mode cycles`）。
- **待真机验证项**：跨两台物理局域网主机的实际多人自定义图片上传及多窗口长时间前台/后台切换体验可由用户在局域网环境按需抽检。
