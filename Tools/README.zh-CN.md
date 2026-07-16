# QudTweaker 启动器

`launch-qudtweaker-only-rosetta.command` 用 Rosetta/x86_64 启动 Caves of Qud，并建立只暴露 QudTweaker 的独立运行配置。

它不会修改正常的 `Local/ModSettings.json`。隔离方式包括：

- 独立 `SavePath`，其中 `Mods` 目录只链接 QudTweaker；
- 独立 `SharedPath`，保存专用 `PlayerOptions.json` 与 `ModSettings.json`；
- `STEAM:NO`，阻止本次启动发现 Workshop Mod；
- 显式复用正常 `Synced` 路径，因此原有存档仍可见；
- 将隔离环境的 `QudTweaker` runtime 目录链接回正常 `Local/QudTweaker`，共享概率配置、日志和 Hybrid grant 去重状态。

注意事项：

1. QudTweaker 的玩法 master 与各功能在这个独立 Options profile 中仍默认关闭。首次启动后按需启用，完全退出，再用同一命令重新启动。
2. 推荐新建或复制一个可丢弃存档。载入记录了其他 Mod 的旧存档时，游戏会显示缺少 Mod；不要选择“使用该存档的 Mod 配置重启”。
3. 启动器会拒绝同时运行第二个 CoQ 进程，避免两个实例共享存档。
4. 启动器允许继续传递普通 Unity / 游戏参数，但拒绝 `-SAVEPATH`、`-SHAREDPATH`、`-SYNCEDPATH`，避免绕过隔离。

原有的 `QudAutopilot/Tools/launch-qud-rosetta.command` 只选择 CPU 架构，不选择 Mod；它会加载 Qud Mod Manager 当时启用的所有 Mod，因此能够同时加载 QudAutopilot、QudTweaker 或更多 Mod。
