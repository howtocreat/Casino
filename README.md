# 澳门雅局 · Casino 1.6.2

用 Unity 制作的本地桌游模拟器。每次启动默认从 10,000 QM 币和空白记录开始（若存在上次记录，也可在大厅点击 **继续上次记录** 恢复）。在大厅输入 `777` 可兑换虚拟筹码。

## 启动

- **直接玩**：双击根目录的 `Casino-Portable.exe`。可单独复制到 64 位 Windows 电脑，无需安装 Unity 或另带 DLL。首次运行会自动解包内置的 Unity 运行文件到本机缓存。
- **用 Unity 调试**：双击根目录的 `Play-Casino.cmd`，用已激活的 Unity `6000.6.9f1` 打开大厅并进入 Play Mode。若项目已打开，在编辑器菜单选择 **Casino → Play Lobby**。自定义安装位置可用 `UNITY_EDITOR_PATH` 指向 `Unity.exe`。
- **看启动日志**：编辑器启动日志位于 `Logs/play-casino.log`。若看到 `Unsupported protocol version`，更新 Unity Hub 后重试。也可从 Hub 打开此目录，再从编辑器菜单运行大厅。

每次启动默认重置为 10,000 QM 币和空白记录；大厅在检测到本地检查点时提供可选恢复。显示设置、可选检查点和手动导出的 JSON 位于 `%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino`。

在 **设置** 中可分别开启或关闭 **AI 策略助手** 和 **赔率与概率**。选中一项投注可查看该项的具体结算与概率。

## 赌场现场

大厅选玩法，或点击顶部 **赌场** 进入现场。全场共 **86 张桌与机器（346 席）**：德州扑克五档共 10 桌，经典老虎机 20 台，其余 8 种玩法各 7 桌。默认 30 名常驻 AI 在各桌之间游玩、排队或观望。顶部 **专注** 显示赌场净利润及其细分（庄家玩法总计与各玩法分项、德州抽水；救济金由系统另行发放，不计入赌场支出）、**全部 10 种玩法的实时在座席位与排队情况**、各赌客最常玩项目及对应**已玩局数**，支持按 **利润率**（默认降序）、**净盈亏**、**资金**、**救济次数** 升序或降序排列赌客，并可在 **0 人至赌场总席位 1.5 倍（519 人）** 之间手动调整在场赌客人数。同玩法满座时赌客自动排队；玩家入座享有最高优先级，无需排队。资金少于 1,388.5 QM 时，正在玩的赌客会更积极出手；一旦结算后总资金低于 10 QM（不足任何游戏的入场门槛），赌客立即离桌并领取 2,777 QM 救济金。

选择 **进入牌桌** 即可参与。骰宝、百家乐、轮盘和番摊有 5 秒下注窗口，截止后同桌共用一个结果。离开桌面后，已确认的下注仍会结算。净赢留在原桌，大厅显示待领金额，回到原桌时自动到账。顶部通知栏常驻固定高度（无通知时不收起，避免页面跳动），大胜消息居中静态显示 3 秒。

德州有五档场次，按总体 QM 币余额匹配外显入场区间，默认携带全部资金入局，盲注与下注直接从右上角 QM 币实时扣除，不会清空右上角余额。每手自动组满 5 人，优先招募常驻 AI，2 秒未满（或场内设为 0 名常驻赌客时）由临时赌客补位。每手结算后一直保留展示牌面、牌型与结果，由玩家点击 **开始下一手** 决定是否继续。赌场从赢家当手净利润抽取 3%，每人每手最多 2 个大盲。[完整玩法与规则](Docs/GAMEPLAY.md)

## 版本与目录

- [1.6.2 更新说明](Versions/1.6.2/README.md)记录本版改动和实际验证。[版本索引](Versions/README.md)列出全部历史版本。
- `Assets/`、`Packages/`、`ProjectSettings/` 是当前 Unity 工程的核心目录。
- `Assets/Casino/Scripts/Core/` 通过 `Casino.Core.asmdef`（`noEngineReferences: true`）隔离全部发牌、下注合法性、赔率计算、德州引擎与赌场调度，编译期禁止引用 `UnityEngine`。
- `Assets/Casino/Scripts/` 与 `Assets/Casino/Scripts/Floor/` 负责 Unity UI Toolkit 视图、控制器与会话持久化。
- `Tests/Casino.Core.Tests/` 存放独立于 Unity 的 `.NET` 规则与概率回归测试。
- `Versions/<版本>/` 存放该版变更说明、源码快照和已归档的 Windows 单文件 EXE。
- [玩法与本次游戏记录](Docs/GAMEPLAY.md)说明牌桌规则、策略提示、模拟充值和 JSON 导出。
- `Builds/Windows/` 是 Unity 生成的常规 Windows 构建，供重新打包。打包与测试脚本位于 `Tools/`。
- `Library/` 和 `Logs/` 由 Unity 生成。`UserSettings/` 保存本机编辑器设置。

## 测试

1. 运行独立 `.NET` 规则与概率测试（无需打开 Unity）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestCore.ps1
```

2. 关闭该工程的 Unity 编辑器后，运行完整赌场与界面回归：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestFloor.ps1
```

日志位于 `Logs/floor-smoke.log`。脚本验证 `Casino.Core` 无引擎依赖、86 张桌与机器（346 席 / 上限 519 人）、低于 10 QM 立即离桌领取救济、常驻顶部通知栏、「专注」各玩法排队实况与最常玩局数统计、德州右上角实时扣款与手动开下一把。

## 发布和交接

1. 开工前读本文件和 `AGENTS.md`，确认当前版本、启动方式和已有修改。有 Git 时检查分支和未提交修改。当前目录用版本快照追溯。
2. 覆盖正式 EXE 前，将已交付版本的 EXE 连同源码与变更说明保存在 `Versions/<版本>/`。小修订增最后一位，新增玩法或系统增中间一位。同步 Unity Player Settings、程序版本、README 和发布文件名。仅文档或内部整理沿用原版本。
3. 用 Unity 打开根目录，选择 **Casino → Build Windows x64**，产物写入 `Builds/Windows/`。新建 `Logs/ReleaseCheck/` 后运行下方命令，先得到待验证的 EXE。

```powershell
New-Item -ItemType Directory -Force .\Logs\ReleaseCheck
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\BuildPortable.ps1 -OutputPath Logs\ReleaseCheck\Casino-Portable.exe
```

4. 实际启动待验证的 EXE，确认单独运行和本次受影响的功能，并用 `Play-Casino.cmd` 验证进入 Play Mode。通过后归档版本化 EXE 与源码快照，并替换根目录的 `Casino-Portable.exe`。
5. 在版本 README 写明改动、实际验证和仍待验证的事项。清理临时构建与测试副本，保留旧版本与用户数据。源码快照包含 Unity 源文件、测试、文档和工具，排除构建产物和缓存。

[项目维护约定](AGENTS.md)
