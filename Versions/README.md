# Casino 版本索引

Version notes are listed newest first. Archive filenames refer to local files. The available Git tags provide versioned release source.

The project-root portable executable contains the most recent locally packaged player. See the [v3.1.1 GitHub Release](https://github.com/howtocreat/Casino/releases/tag/v3.1.1) for the current public Windows download and the [Releases page](https://github.com/howtocreat/Casino/releases) for previous public builds.

- [3.1.1](3.1.1/README.md) fixes global overlay and confirmation stylesheet loading and modal layering, restores the unified Macau Emerald & Dark-Gold VIP Lounge aesthetic with full-screen `Art/Lobby` main menu backdrop, makes all solo session data (QM balance, unclaimed table winnings, and latest 300 rounds) permanently persistent on startup, unlocks equal local-account JinCan prop usage for LAN guests and hosts, upgrades Treasure Pavilion pool previews to rarity-grouped thumbnail cards, and polishes the Profile view. Local archives are `3.1.1/Casino-3.1.1-Windows-x64.exe` and `3.1.1/Casino-3.1.1-source.zip`.
- [3.1.0](3.1.0/README.md) adds the shared overlay, solo patron and net-worth views, the expanded Treasure Pavilion, and PartyWire v5 with spectators, replay, stack history, and host-authorized paid props. Local archives are `3.1.0/Casino-3.1.0-Windows-x64.exe` and `3.1.0/Casino-3.1.0-source.zip`.
- [3.0.0](3.0.0/README.md) consolidates the shared menu, JinCan account, Collection Hall, solo floor, and LAN protocol v4. The release notes record fixes, test evidence, and the local archive checksums.
- [2.6.1](2.6.1/README.md) completes Phase 4B: fixes host-side interactive effect visibility across phase switches and loopback/background return, adds per-player effect muting in name cards, exposes host next-hand cadence (`5s`/`8s`/`Manual`) and all-player `BetweenHands` confirmation with seat badges, adds 2D pseudo-3D card flip animations, synchronizes Phase 2 cosmetics (card backs, legendary felts, chips, 4-color deck, luminous frames, Golden Dragon & Champagne Rain effects) and remote `AvatarBlob` custom avatars, and adds a collapsible right-side LAN chat drawer with seat bubbles. Local archives `2.6.1/Casino-2.6.1-Windows-x64.exe` and `2.6.1/Casino-2.6.1-source.zip`.
- [2.6.0](2.6.0/README.md) implements Phase 4A with LAN protocol v4, timed or unanimous next-hand dealing, free-text chat, and cached avatar transfers and cosmetic IDs. Local source archive `2.6.0/Casino-2.6.0-source.zip`.
- [2.5.0](2.5.0/README.md) completes Phase 3: compact single-player Lobby Hero with integrated gift dock, 4-category Macau game filtering (`全部 (10)` · `扑克牌类` · `骰轮传统` · `电子机台`) and one-click seating, plus an 86-table Casino Floor clarity refactor featuring default 4-hall zoomed views (`主厅综合区` · `贵宾扑克厅` · `传统骰轮厅` · `电子机台廊`), decluttered overview mode, Blueprint / List view switching, game + open-seat + active-table filters, and a fixed large-font inspector panel with live hover preview, AI patron personas & bankrolls, and trend summaries. Local source archive `2.5.0/Casino-2.5.0-source.zip`.
- [2.4.1](2.4.1/README.md) completes Phase 2B: dual-currency top bar (`✦ 金灿` & `◈ QM 币`) with modal 1:10 exchange and insufficient-JinCan auto-redirect, upgraded 3-tab Store (JinCan Recharge / Direct Sale / Treasure Pavilion), top-level Collection Hall across all 7 categories with live previews and BGM auditioning, full `Painter2D` vector skins across solo and LAN Hold'em (4 card backs, 3 card faces, 5 table themes with restrained legendary shimmer, 4 chip styles, luminous avatar frames, party effects), and 3 original procedural Macau jazz BGM tracks. Local source archive `2.4.1/Casino-2.4.1-source.zip`.
- [2.4.0](2.4.0/README.md) adds the permanent JinCan ledger, cosmetic catalog, Treasure draws, and honor reward credit. Local source archive `2.4.0/Casino-2.4.0-source.zip`.
- **2.3.0** was referenced as the Phase 1 development version. The local version history has no standalone 2.3.0 tag, notes, source archive, or executable. The Phase 1 features are included in 3.0.0.
- [2.2.1](2.2.1/README.md) hardens LAN shuffling, private replies, session boundaries, and solo presentation. Local archive `2.2.1/Casino-2.2.1-Windows-x64.exe`.
- [2.2.0](2.2.0/README.md) adds the eight-seat felt table, physical chip controls, name cards, synchronized props and phrases, match standings, consecutive +3-hand votes, ready-room return, and nine LAN honors. Local archive `2.2.0/Casino-2.2.0-Windows-x64.exe`.
- [2.1.0](2.1.0/README.md) introduces a main menu, 2–8 player LAN Texas Hold'em, local player profiles and statistics, and a zero-rake table with physical chip stacks. Local archive `2.1.0/Casino-2.1.0-Windows-x64.exe`.

- [2.0.2](2.0.2/README.md) 横向对比 `1.6.2` 与 `2.0.1` 后，将全屏与界面缩放回退至 `1.6.2` 的 `ScaleWithScreenSize (1440×900, Expand)` 与原生 `Alt + Enter` 无边框全屏，移除显示分辨率切换下拉框与分辨率持久化，全屏直接使用当前桌面原生像素清晰等比渲染。Local archive: `2.0.2/Casino-2.0.2-Windows-x64.exe`
- [2.0.1](2.0.1/README.md) 修正公共桌多彩门记账、动画预留资金、德州摊牌和离桌对账、待领赢款恢复、部分成就与大路标记，并完善窄屏布局与便携缓存修复。Local archive: `2.0.1/Casino-2.0.1-Windows-x64.exe`
- [2.0.0](2.0.0/README.md) 2D 完整版第二阶段收官升级：新增 `DealSequencer` 分步发牌与开奖悬念动画（含筹码滑向赢家、精简动画即时跳过与切页离桌安全收尾）、四区 86 桌/台 2D 俱乐部俯视平面导览图、32 项「成就馆」矢量八角黄铜镶玉/黑金勋章系统与 `achievements.json` 独立持久化，以及常驻赌客中文性格标签与「专注」全场实时富豪排名。Local archive: `2.0.0/Casino-2.0.0-Windows-x64.exe`
- [1.7.0](1.7.0/README.md) 初始化 Git 双轨版本管理，重构同页面无闪烁局部增量刷新，新增程序化赌场音效与音量/全屏分辨率设置、澳门圆码与贵宾方牌筹码架、矢量精绘牌面、百家乐/轮盘交界线/骰宝/花旗骰定点圆盘/番摊银盅白玉筹粒互动桌面及同桌 AI 实时筹码堆，并在 `Casino.Core` 加入珠盘路、大路与近 20 局冷热走势路单。Local archive: `1.7.0/Casino-1.7.0-Windows-x64.exe`
- [1.6.2](1.6.2/README.md) 除德州外各游戏增至 7 桌、老虎机增至 20 台（共 86 桌/台、346 席、上限 519 人），「专注」新增各玩法排队实况与最常玩局数显示，修复破产赌客滞留未及时领取救济金的问题。Local archive: `1.6.2/Casino-1.6.2-Windows-x64.exe`
- [1.6.1](1.6.1/README.md) 顶部通知栏常驻不跳动，「专注」加入资金排序并支持 0 至 1.5 倍容量（0–208 人）调节，德州改为直接扣减右上角 QM 币并由玩家手动确认开启下一把。Local archive: `1.6.1/Casino-1.6.1-Windows-x64.exe`
- [1.6.0](1.6.0/README.md) 隔离 `Casino.Core` 规则程序集与独立测试，公告改为居中停留 3 秒，救济金不计入赌场成本并保留庄家/抽水分项，德州改为全余额入座、统一外显入场区间并延长摊牌展示，「专注」支持三项排序、升降序、10–64 人调节与满座排队（玩家免排），大厅支持可选恢复上次记录。Local archive: `1.6.0/Casino-1.6.0-Windows-x64.exe`
- [1.5.0](1.5.0/README.md) 增至 30 名常驻赌客，加入「专注」、救济、自动五人德州和抽水、桌台倒计时与离桌赢款领取。Local archive: `1.5.0/Casino-1.5.0-Windows-x64.exe`
- [1.4.0](1.4.0/README.md) 加入活跃赌场现场、20 名可换桌赌客、旁观和下一局入座，新增五档德州场次与更灵活的电脑策略。
- [1.3.1](1.3.1/README.md) 修复德州开局前的电脑编号，补齐策略建议和真实派彩概率，新增独立开关。Local archive: `1.3.1/Casino-1.3.1-Windows-x64.exe`
- [1.3.0](1.3.0/README.md) 新增经典老虎机与多人德州扑克练习桌，每次启动重置余额和记录，并加入自定义注额。
- [1.2.0](1.2.0/README.md) 扩充模拟充值套餐，分项显示基础币和赠送币，并改善 Unity 启动诊断。
- [1.1.0](1.1.0/README.md) 引入 QM 币、模拟充值、记录导出与独立清空，以及 Unity 调试启动脚本。
- [1.0.0](1.0.0/README.md) 首版八种牌桌、牌局策略提示、练习统计与 Windows 便携打包。

要在 Unity 中查看历史版本，把对应源码 ZIP 解压到单独的目录，再用 Unity Hub 打开解压目录。解压目录应直接包含 `Assets/` 和 `ProjectSettings/`。请先退出当前版的游戏或 Play Mode。1.2.0 及更早版本会恢复本机保存的余额和记录。
