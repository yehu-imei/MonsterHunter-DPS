# MonsterHunter-DPS

从 [HunterPie](https://github.com/HunterPie/HunterPie) 中提取并精简的独立轻量级怪物猎人队伍 DPS / 伤害统计悬浮窗工具（WPF / .NET 10）。

去除了原版主界面、LiveCharts 曲线、异常状态/怪物血条等其他悬浮组件、DiscordRPC 及遥测统计，只保留紧凑的队伍伤害统计面板，支持更窄宽度与点击穿透。

## 支持游戏

- **《怪物猎人：荒野》(Monster Hunter Wilds)**：直接内存读取，无需 DLL 注入
- **《怪物猎人：世界》(Monster Hunter World)**：通过 `libs/HunterPie.Native.dll` IPC 支持
- **《怪物猎人：崛起 / 曙光》(Monster Hunter Rise / Sunbreak)**：通过 `libs/HunterPie.Native.dll` IPC 支持

## 特性

- **紧凑界面**：顶部任务计时器 + 队员列表（14 种武器矢量图标、`Lv.` 等级、角色名、DPS 趋势与伤害占比 `%`、实时 `DPS`、`DMG` 及渐变占比条）
- **默认窄版宽度**：默认宽度 `236 px`（可在托盘菜单或 `dps-config.json` 中切换）
- **低开销悬浮窗**：`WS_EX_TRANSPARENT` 鼠标点击穿透 + 1.5 秒定时置顶守护，默认 `50 ms` 扫描间隔
- **系统托盘控制**：支持切换拖动模式、显示/隐藏、预览模拟数据、仅显示自己、窗口宽度预设（`210 / 236 / 260 / 300 px`）

## 默认操作

- `Home`：解锁 / 锁定悬浮窗位置（解锁后可拖动，锁定后自动保存坐标到 `dps-config.json`）
- `Ctrl+Alt+O`：显示 / 隐藏悬浮窗
- 命令行参数 `--preview`：无游戏时启动模拟数据预览界面

## 从源码构建

需要 **.NET 10 SDK**（Windows Desktop）：

```powershell
dotnet publish src/HunterPie.DPS/HunterPie.DPS.csproj -c Release --no-self-contained -p:DebugType=none -p:DebugSymbols=false
```

> 注意：请勿直接对 `dotnet publish` 使用 `-o` 或 `-p:PublishDir` 指向 `src` 的上级目录，否则 SDK 默认文件匹配规则可能跳过子目录中的 `.xaml` 资源编译；请在默认 `publish/` 目录生成后，将产物复制到仓库根目录与 `Address/`、`Game/`、`Languages/`、`libs/` 同级运行。

## 致谢与协议

本项目基于 [HunterPie](https://github.com/HunterPie/HunterPie) 的核心内存扫描与伤害统计模块提取修改，遵循 **Apache License 2.0** 协议开源，详见 [LICENSE](LICENSE) 与 [NOTICE](NOTICE)。
