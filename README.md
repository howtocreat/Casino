# 澳门雅局 · Casino 1.7.0

与未来 3D Steam 版共享全部核心规则与内容的 **2D 完整精装暨开发者自由调试版**。每次启动默认从 10,000 QM 币和空白记录开始（若存在上次记录，也可在大厅点击 **继续上次记录** 恢复）。保留大厅 `777` 无限次赠码兑换与 **商店** 八档 `USD 0.00` 模拟充值，方便随时自由注入资金测试。

## 启动

- **直接玩**：双击根目录的 `Casino-Portable.exe`。可单独复制到 64 位 Windows 电脑，无需安装 Unity 或另带 DLL。首次运行会自动解包内置的 Unity 运行文件到本机缓存。
- **用 Unity 调试**：双击根目录的 `Play-Casino.cmd`，用已激活的 Unity `6000.6.9f1` 打开大厅并进入 Play Mode。若项目已打开，在编辑器菜单选择 **Casino → Play Lobby**。自定义安装位置可用 `UNITY_EDITOR_PATH` 指向 `Unity.exe`。
- **看启动日志**：编辑器启动日志位于 `Logs/play-casino.log`。若看到 `Unsupported protocol version`，更新 Unity Hub 后重试。也可从 Hub 打开此目录，再从编辑器菜单运行大厅。

每次启动默认重置为 10,000 QM 币和空白记录；大厅在检测到本地检查点时提供可选恢复。音频音量、窗口/全屏分辨率等偏好设置、可选检查点和手动导出的 JSON 位于 `%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino`。

## 1.7.0 精装桌面、路单与音效

- **同页面无闪烁局部增量刷新**：重构 `CasinoView` 持久外壳与各页局部更新机制，同一页面内的选注、筹码增减、5 秒倒计时、AI 赌客落码、策略提示与德州异步模拟均原地更新，不再调用 `root.Clear()` 重建整棵树，完整保留按钮悬停态与输入框焦点。
- **程序化赌场音效与显示/音量设置**：启用 `com.unity.modules.audio`，内置零外部音频资源依赖的合成器（陶瓷圆码清脆碰撞、澳门贵宾长方形方牌 Plaque 厚重落桌、退码滑动、发牌翻牌纸面摩擦、骰盅摇晃、轮盘滚珠减速落格、老虎机机械转轴与三声停轴、获胜古董黄铜和弦、柔和低频俱乐部环境音；批处理或无声卡环境下自动静默降级不报错）。在 **设置** 中可调节 **主音量**、**牌桌音效音量**、**俱乐部环境音**，切换 **窗口模式 / 全屏显示** 与五档分辨率，并开关 **AI 策略助手** 和 **赔率与概率**，全部持久化至 `preferences.json`。
- **澳门筹码架、矢量精绘扑克与互动绒布桌面**：
  - **澳门筹码架**：提供 `10 / 50 / 100 / 500 / 1,000` 圆码与 `5,000 / 25,000` 贵宾长方形方牌（Plaque），支持点击选面额、中央绒布左键落码 / 右键退码、**重复上局**、**翻倍 ×2** 以及自定义数额输入。
  - **矢量精绘牌面**：通过 UI Toolkit `MeshGenerationContext` 矢量绘制双层古董金线内框、定制四花色、`J / Q / K` 皇室宫廷纹章与暗红菱格牌背。
  - **互动押注绒布与同桌实时筹码堆**：百家乐、单零轮盘（`0–36` 号码矩阵支持鼠标移至交界线实时高亮覆盖号码，直接落码单号/两门/三门/四门/六门）、骰宝与番摊均支持直接点击中央绒布分格落码，并在公共桌 5 秒下注窗口内实时展示同桌 AI 赌客陆续落下的筹码堆；花旗骰补齐 `4 / 5 / 6 / 8 / 9 / 10` 定点栏与 `ON / OFF` 圆盘（Puck）；番摊补齐银盅揭盖动画与白玉筹粒四粒一组点算视觉。
- **澳门特色路单（`Casino.Core` 零引擎依赖）**：各桌自动记录开奖历史，百家乐与番摊绘制标准 6 行 **珠盘路** 与 **大路**（支持对子角标、和局斜线累加与长龙转弯），单零轮盘与骰宝绘制 **近 20 局走势条** 与 **冷热统计**，在牌桌内及 **赌场** 旁观界面均可实时查看。

## 赌场现场

大厅选玩法，或点击顶部 **赌场** 进入现场。全场共 **86 张桌与机器（346 席）**：德州扑克五档共 10 桌，经典老虎机 20 台，其余 8 种玩法各 7 桌。默认 30 名常驻 AI 在各桌之间游玩、排队或观望。顶部 **专注** 显示赌场净利润及其细分（庄家玩法总计与各玩法分项、德州抽水；救济金由系统另行发放，不计入赌场支出）、**全部 10 种玩法的实时在座席位与排队情况**、各赌客最常玩项目及对应**已玩局数**，支持按 **利润率**（默认降序）、**净盈亏**、**资金**、**救济次数** 升序或降序排列赌客，并可在 **0 人至赌场总席位 1.5 倍（519 人）** 之间手动调整在场赌客人数。同玩法满座时赌客自动排队；玩家入座享有最高优先级，无需排队。资金少于 1,388.5 QM 时，正在玩的赌客会更积极出手；一旦结算后总资金低于 10 QM（不足任何游戏的入场门槛），赌客立即离桌并领取 2,777 QM 救济金。

选择 **进入牌桌** 即可参与。骰宝、百家乐、轮盘和番摊有 5 秒下注窗口，截止后同桌共用一个结果。离开桌面后，已确认的下注仍会结算。净赢留在原桌，大厅显示待领金额，回到原桌时自动到账。顶部通知栏常驻固定高度（无通知时不收起，避免页面跳动），大胜消息居中静态显示 3 秒。

德州有五档场次，按总体 QM 币余额匹配外显入场区间，默认携带全部资金入局，盲注与下注直接从右上角 QM 币实时扣除，不会清空右上角余额。每手自动组满 5 人，优先招募常驻 AI，2 秒未满（或场内设为 0 名常驻赌客时）由临时赌客补位。每手结算后一直保留展示牌面、牌型与结果，由玩家点击 **开始下一手** 决定是否继续。赌场从赢家当手净利润抽取 3%，每人每手最多 2 个大盲。[完整玩法与规则](Docs/GAMEPLAY.md)

## 版本与目录（Git + 本地归档双轨约定）

- [1.7.0 更新说明](Versions/1.7.0/README.md)记录本版改动和实际验证。[版本索引](Versions/README.md)列出全部历史版本。
- **Git 源码与标签**：仓库使用 `main` 分支按版本提交并打标签（如 `v1.6.2`、`v1.7.0`）。`.gitignore` 排除 Unity 缓存目录、根目录 `Casino-Portable.exe` 以及 `Versions/**/*.exe`、`Versions/**/*.zip`，以适配 GitHub 仓库体积规范；`Versions/**/README.md` 与 `Tests/Casino.Core.Tests/` 完整纳入 Git 追踪。
- **本地二进制与源码归档**：根目录 `Casino-Portable.exe` 与 `Versions/<版本>/` 下的 `Casino-<版本>-Windows-x64.exe`、`Casino-<版本>-source.zip` 完整保留在本机磁盘，后续上传 GitHub 时可直接作为 GitHub Releases 附件发布。
- `Assets/`、`Packages/`、`ProjectSettings/` 是当前 Unity 工程的核心目录。
- `Assets/Casino/Scripts/Core/` 通过 `Casino.Core.asmdef`（`noEngineReferences: true`）隔离全部发牌、下注合法性、赔率计算、澳门路单、德州引擎与赌场调度，编译期禁止引用 `UnityEngine`。
- `Assets/Casino/Scripts/` 与 `Assets/Casino/Scripts/Floor/` 负责 Unity UI Toolkit 增量视图、矢量牌面/筹码渲染、程序化合成音效、控制器与会话持久化。
- `Tests/Casino.Core.Tests/` 存放独立于 Unity 的 `.NET` 规则、概率与路单回归测试。
- `Builds/Windows/` 是 Unity 生成的常规 Windows 构建，供重新打包。打包与测试脚本位于 `Tools/`。

## 测试

1. 运行独立 `.NET` 规则、概率与路单测试（无需打开 Unity）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestCore.ps1
```

2. 关闭该工程的 Unity 编辑器后，运行完整赌场、增量界面与音效设置回归：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestFloor.ps1
```

日志位于 `Logs/floor-smoke.log`。脚本验证 `Casino.Core` 无引擎依赖、同页面局部增量刷新、程序化音效静默降级与偏好持久化、澳门筹码架与贵宾方牌、绒布左键加码/右键退码与重复翻倍、轮盘交界线覆盖解析、花旗骰定点圆盘、番摊银盅与白玉筹粒、澳门路单、86 张桌与机器（346 席 / 上限 519 人）及德州流程。

## 发布和交接

1. 开工前读本文件和 `AGENTS.md`，检查 `git status`、当前分支（`main`）与未提交修改，确认当前版本与启动方式。
2. 覆盖正式 EXE 前，确认上一版 EXE 与源码快照已保存在 `Versions/<旧版本>/`。小修订增最后一位，新增玩法或系统增中间一位。同步 `ProjectSettings/ProjectSettings.asset`、`CasinoEconomy.cs`、README 和发布文件名。
3. 用 Unity 打开根目录，选择 **Casino → Build Windows x64**，产物写入 `Builds/Windows/`。新建 `Logs/ReleaseCheck/` 后运行下方命令，先得到待验证的 EXE。

```powershell
New-Item -ItemType Directory -Force .\Logs\ReleaseCheck
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\BuildPortable.ps1 -OutputPath Logs\ReleaseCheck\Casino-Portable.exe
```

4. 在独立目录实际启动待验证的 EXE，并用 `Play-Casino.cmd` 验证进入 Play Mode。通过后归档 `Versions/<版本>/Casino-<版本>-Windows-x64.exe` 与 `Casino-<版本>-source.zip`，替换根目录的 `Casino-Portable.exe`，清理临时构建目录。
5. 在版本 README 写明改动、实际验证和待验证事项，提交 Git commit 并打上 `v<版本>` 标签。

[项目维护约定](AGENTS.md)
