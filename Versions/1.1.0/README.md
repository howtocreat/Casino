# Casino 1.1.0

相较 1.0.0，本版加入 QM 币和充值流程，扩充了对局记录功能。

- 筹码改称 QM 币。每次输入赠码 `777` 都可兑换 777 QM 币。
- 模拟商店提供四档套餐，标价从 USD 4.99 到 USD 49.99。可用预设测试卡或测试钱包结算，并查看模拟收据。
- 记录页可导出 JSON 快照，也可在确认后单独清空对局记录与统计，保留现有余额。
- 工程加入 `Play-Casino.cmd`，可双击打开 Unity 并进入大厅的 Play Mode。

Local archive: `Casino-1.1.0-source.zip`。解压后双击其中的 `Play-Casino.cmd`，或用 Unity `6000.6.9f1` 打开工程，再从菜单选择 **Casino → Play Lobby**。如需本版便携 EXE，可在解压工程中构建 Windows x64 再运行其打包脚本。
