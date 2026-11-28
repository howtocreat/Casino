# 澳门雅局 · Casino 2.0.0

与未来 3D Steam 版共享全部核心规则与内容的 **2D 完整收官版暨开发者自由调试版**。延续「澳门雅局」暗绿绒布 + 黄铜金边高定俱乐部美学，每次启动默认从 10,000 QM 币和空白记录开始（若存在上次记录，也可在大厅点击 **继续上次记录** 恢复；**成就馆** 进度独立持久保存）。完整保留大厅 `777` 无限次赠码兑换与 **商店** 八档 `USD 0.00` 模拟充值，方便随时自由注入资金测试。

## 启动

- **直接玩**：双击根目录的 `Casino-Portable.exe`。可单独复制到 64 位 Windows 电脑，无需安装 Unity 或另带 DLL。首次运行会自动解包内置的 Unity 运行文件到本机缓存。
- **用 Unity 调试**：双击根目录的 `Play-Casino.cmd`，用已激活的 Unity `6000.6.9f1` 打开大厅并进入 Play Mode。若项目已打开，在编辑器菜单选择 **Casino → Play Lobby**。自定义安装位置可用 `UNITY_EDITOR_PATH` 指向 `Unity.exe`。
- **看启动日志**：编辑器启动日志位于 `Logs/play-casino.log`。若看到 `Unsupported protocol version`，更新 Unity Hub 后重试。也可从 Hub 打开此目录，再从编辑器菜单运行大厅。

每次启动默认重置为 10,000 QM 币和空白对局记录；大厅在检测到本地检查点时提供可选恢复。音频音量、窗口/全屏分辨率偏好（`preferences.json`）、独立成就进度（`achievements.json`）、可选检查点（`checkpoint.json`）和手动导出的 JSON 均位于 `%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino`。

## 2.0.0 第二阶段收官升级

- **分步发牌与开奖悬念动画（`DealSequencer`）**：
  - 百家乐闲庄首两张逐张滑入翻牌与第三张补牌悬念停顿；二十一点起手派牌与庄家暗牌翻转、逐张补牌揭晓；德州扑克翻牌（三张依次）、转牌与河牌分步亮牌；单零轮盘象牙滚珠减速落袋与号码格金光高亮；番摊银盅揭启后白玉筹粒「四粒一拨」动态点算；骰宝与花旗骰摇骰翻滚；结算瞬间筹码沿桌面滑向赢家并联动合成音效。
  - 在 **设置** 中开启 **精简动画** 时立即跳过等待直接结算（中途开启亦即时结算）；动画期间切页或离桌自动安全收尾，绝不卡死或重复结算。
- **2D 俱乐部俯视平面导览图（「赌场」页）**：
  - 将全场 **86 张桌与机器（346 席）** 按空间分区渲染为 2D 俯视建筑平面图：**中场大堂**（百家乐/轮盘/二十一点/骰宝共 28 桌）、**博雅轩**（番摊/花旗骰/加勒比扑克/娱乐场之战共 28 桌）、**金轴长廊**（20 台三轴机械老虎机）与 **德州扑克室**（五档无限注包厢共 10 桌）。
  - 每张微缩台面通过 `Painter2D` 矢量绘制专属台型，实时反映 **在座人数光点**、**开奖/进行中微光**、**留桌待领金钻** 与 **满座排队徽标**；点击任意桌台即可在右侧旁观实时牌面、澳门路单或优先入座。
- **成就馆（Hall of Honors · `Casino.Core` 零引擎引用）**：
  - 顶栏新增 **成就** 页，收录 **32 项** 荣誉，涵盖四大分类（**牌艺巅峰**、**筹码传奇**、**博雅百态**、**众生相与俱乐部**）与四阶品级（**青铜翠玉**、**白银雅士**、**鎏金宗师**、**黑金传奇**），支持分类与已解锁/未解锁筛选。
  - 每枚勋章由 `MeshGenerationContext` 矢量精绘八角黄铜镶玉/黑金边座与 32 款独立几何纹章；未解锁呈暗金浮雕，解锁后点亮光泽、进度数值与达成时间。
  - 达成瞬间在顶栏下方展示不改变任何页面布局高度的 **鎏金成就解锁提示** 与专属和弦音效；数据独立持久化至 `achievements.json`，底部提供带二次确认的 **重置成就进度（调试用）** 按钮。
- **赌客中文性格标签与全场实时富豪排名**：
  - 根据常驻 AI 的既有隐藏属性，在 **赌场**、**专注** 与德州牌桌展示精炼性格标签（**搏杀派**、**紧凶派**、**诡道客**、**稳健客**、**豪爽客**、**博雅客**、**观望名流** 及德州补席 **临席客**）。
  - **专注** 页顶部新增 **全场实时富豪榜**，直观展示玩家当前余额在全场在场赌客中的实时名次、超越人数及距前一名/全场首富差额。

## 1.7.0 精装桌面、路单与音效底座

- **同页面无闪烁局部增量刷新**：持久顶栏、常驻公告栏与各页局部更新机制，保留悬停态与输入焦点。
- **程序化赌场音效与显示/音量设置**：内置零外部音频资源的合成器（圆码碰撞、贵宾方牌落桌、退码滑动、发牌翻牌、骰盅、轮盘滚珠、老虎机转轴与三声停轴、获胜黄铜和弦、鎏金成就解锁礼乐、柔和俱乐部环境音；批处理或无声卡环境自动安全降级）。
- **澳门筹码架、矢量精绘扑克与互动绒布桌面**：提供 `10–1,000` 圆码与 `5,000 / 25,000` 贵宾方牌（Plaque），支持绒布左键落码 / 右键退码、重复上局、翻倍 ×2、轮盘 `0–36` 交界线高亮覆盖、花旗骰定点圆盘（Puck）与澳门珠盘路/大路/近 20 局冷热走势。

## 赌场现场与规则摘要

全场共 **86 张桌与机器（346 席）**，默认 30 名常驻 AI 在各桌之间游玩、排队或观望，可在 **专注** 页将人数在 **0 至 519 人（总席位 1.5 倍）** 之间自由调整，并按 **利润率**、**净盈亏**、**资金**、**救济次数** 升降序排列。同玩法满座时赌客自动排队，玩家入座享有最高优先级无需排队。赌客结算后总资金低于 10 QM 时立即离桌并领取 2,777 QM 救济金（救济金由系统独立发放，不计入赌场成本）。

德州扑克设五档场次，按总体 QM 币余额匹配外显入场区间，默认携带全部资金入局，盲注与下注直接从右上角 QM 币实时扣除；每手结算后保留展示牌面与结果，由玩家点击 **开始下一手** 继续。赌场从赢家当手净利润抽取 3%（每人每手封顶 2 个大盲）。[完整玩法与规则](Docs/GAMEPLAY.md)

## 版本与目录（Git + 本地归档双轨约定）

- [2.0.0 更新说明](Versions/2.0.0/README.md)记录本版收官升级与实际验证。[版本索引](Versions/README.md)列出全部历史版本。
- **Git 源码与标签**：仓库使用 `main` 分支按版本提交并打标签（如 `v1.6.2`、`v1.7.0`、`v2.0.0`）。`.gitignore` 排除 Unity 缓存目录、根目录 `Casino-Portable.exe` 以及 `Versions/**/*.exe`、`Versions/**/*.zip`；`Versions/**/README.md` 与 `Tests/Casino.Core.Tests/` 完整纳入 Git 追踪。
- **本地二进制与源码归档**：根目录 `Casino-Portable.exe` 与 `Versions/<版本>/` 下的 `Casino-<版本>-Windows-x64.exe`、`Casino-<版本>-source.zip` 完整保留在本机磁盘，可直接作为 GitHub Releases 附件发布。
- `Assets/Casino/Scripts/Core/` 通过 `Casino.Core.asmdef`（`noEngineReferences: true`）隔离全部发牌、下注合法性、赔率计算、澳门路单、成就追踪、平面图分区、德州引擎与赌场调度，编译期禁止引用 `UnityEngine`。
- `Assets/Casino/Scripts/` 与 `Assets/Casino/Scripts/Floor/` 负责 Unity UI Toolkit 增量视图、`DealSequencer` 悬念序列、矢量牌面/筹码/八角勋章/微缩赌桌渲染、程序化合成音效、控制器与持久化。
- `Tests/Casino.Core.Tests/` 存放独立于 Unity 的 `.NET` 规则、概率、路单、成就与平面蓝图回归测试。

## 测试

1. 运行独立 `.NET` 核心规则、概率、路单、成就与平面图测试（无需打开 Unity）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestCore.ps1
```

2. 关闭该工程的 Unity 编辑器后，运行完整赌场、分步动画中断安全性、2D 平面图、成就馆与音效设置回归：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestFloor.ps1
```

日志位于 `Logs/floor-smoke.log`。

## 发布和交接

1. 开工前读本文件和 `AGENTS.md`，检查 `git status`、当前分支（`main`）与未提交修改，确认当前版本与启动方式。
2. 覆盖正式 EXE 前，确认上一版 EXE 与源码快照已保存在 `Versions/<旧版本>/`。同步 `ProjectSettings/ProjectSettings.asset`、`CasinoEconomy.cs`、README 和发布文件名。
3. 用 Unity 打开根目录，选择 **Casino → Build Windows x64**，产物写入 `Builds/Windows/`。新建 `Logs/ReleaseCheck/` 后运行下方命令，先得到待验证的 EXE。

```powershell
New-Item -ItemType Directory -Force .\Logs\ReleaseCheck
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\BuildPortable.ps1 -OutputPath Logs\ReleaseCheck\Casino-Portable.exe
```

4. 在独立目录实际启动待验证的 EXE，并用 `Play-Casino.cmd` 验证进入 Play Mode。通过后归档 `Versions/<版本>/Casino-<版本>-Windows-x64.exe` 与 `Casino-<版本>-source.zip`，替换根目录的 `Casino-Portable.exe`，清理临时构建目录。
5. 在版本 README 写明改动、实际验证和待验证事项，提交 Git commit 并打上 `v<版本>` 标签。

[项目维护约定](AGENTS.md)
