# Casino 项目维护约定

- 将项目修改、版本归档、构建输出和临时验证文件放在 项目根目录 下。Unity 工程以该目录为根，保留 `Assets/`、`Packages/`、`ProjectSettings/` 原有层级。
- 小改动和修复只递增版本号的最后一位，例如 `1.3.0` → `1.3.1`。新增完整玩法等功能更新递增中间一位，并将最后一位归零。同步更新 `ProjectSettings/ProjectSettings.asset` 的 `bundleVersion`、`Assets/Casino/Scripts/CasinoEconomy.cs` 的应用版本，以及根目录 `README.md`。
- 在 `Versions/<版本>/README.md` 说明相较上一版的用户可见改动、相关存档变化和运行方式，并更新 `Versions/README.md`。在同目录保存 `Casino-<版本>-source.zip`，把 `Assets/`、`Packages/`、`ProjectSettings/`、`Tools/`、`Docs/`、`README.md`、`Play-Casino.cmd` 等工程文件放在 ZIP 的根层级。源快照排除构建产物、Unity 缓存、日志和个人存档。保留已有版本的归档。
- 采用「Git 源码追踪 + 本地二进制归档」双轨维护：工程以 `main` 分支按版本提交并打标签（如 `v1.6.2`、`v1.7.0`），`.gitignore` 排除 `Library/`、`Temp/`、`Builds/`、根目录 `Casino-Portable.exe` 以及 `Versions/**/*.exe`、`Versions/**/*.zip`（大体积可执行文件与 ZIP 仅保留在本机磁盘，后续通过 GitHub Releases 分发），同时将 `Versions/**/README.md` 与 `Tests/Casino.Core.Tests/` 纳入 Git 追踪。
- 根目录始终提供 `Play-Casino.cmd` 调试入口和 `Casino-Portable.exe` 游玩入口。覆盖前将原版 EXE 归档为 `Versions/<版本>/Casino-<版本>-Windows-x64.exe`。重新构建 Windows x64 Player 后，用 `Tools/BuildPortable.ps1 -OutputPath` 打包到项目内的临时目录。实测成功后归档新版 EXE，再更新根目录。
- 交付前验证 Unity 可打开大厅并进入 Play Mode，验证便携 EXE 在同目录只有该文件时可以进入大厅，并核对源码快照、游戏和文档的版本号。报告任何因环境限制而无法验证的项目。清理旧的可再生成构建和临时测试文件，保留历史源码和用户存档。
- 保持发牌、下注合法性和结算规则独立于 Unity 界面以及电脑玩家策略，方便将来接入联机。
- 运行 `Tools/TestFloor.ps1` 回归赌场和德州。将实际测试结果、待验证事项写入版本 README，并在根 README 维护当前运行、测试和发布命令。
