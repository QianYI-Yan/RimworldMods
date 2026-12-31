# MoonLight QoL — 开发总纲（AI 必读入口）

> **阅读规则**：本文件仅保留跨模块硬底线与按需索引（控制在 ~4 KB 内）。**只按当前任务读取下方对应的 `modules/*.md`，不要无脑通读 `changelog.md`。**

## 项目信息

| 项目 | 值 |
| --- | --- |
| 目录 | `MoonLightQoL/` |
| Package ID | `yintx.deepseek.moonlightqol` |
| 当前版本 | `0.7.20`（`AssemblyVersion 0.7.20.0`） |
| 目标环境 | RimWorld `1.7`（Waylith / `net10.0` / `Krafs.Rimworld.Ref 1.7.5041` / `Lib.Harmony 2.4.3`） |
| 构建脚本 | `MoonLightQoL\build.bat`（设 `MLQ_NO_PAUSE=1` 无暂停部署至游戏 `Mods\MoonLightQoL`） |
| 工程约束 | `MoonLightQoL.csproj` 设 `<EnableDefaultItems>false</EnableDefaultItems>`，增删 `.cs` 必须手动登记 `<Compile Include>` |
| Steam 工坊 | `3861108282` |

## 项目硬底线（必须遵守）

1. **只读零副作用**：启动、加载、打开面板、扫描/刷新、捕获基线等只读行为禁止修改方案数据库、储物设定、第三方 ModSettings 或存档数据。
2. **无数据不覆盖，显式空默认尊重并提示**：默认值解析失败、来源为空、区域预设未知、共享组默认不明确时保持原样（no-op）并提示；原版或模组明确声明的空默认筛选（`AllowedDefCount == 0`）尊重原版语义写入并明确告知玩家。
3. **显式触发才写入**：仅在用户明确点击「插入所选/全部方案」「初始化储存设定」「确认修改 YAOPT/上传」或改动设置开关后才允许写入；多目标按目标隔离并保留回滚校验。
4. **`UiKit/` 零业务依赖**：所有跨页可复用控件、导航、折叠卡、弹窗底盘、菜单、滑条输入框与 Tooltip 必须放进 `Source/MoonLightQoL/UiKit/`，严禁引用任何业务命名空间。
5. **文档与 `About.xml` 底线**：`About/About.xml` 的 `<description>` 严格面向 Steam 玩家（≤ 2,500 字符），严禁堆版本流水账、内部类名与 Harmony 补丁名；`README.md` 保持精炼并与当前代码一致。
6. **禁止 `_notes.md` 膨胀**：新增机制/踩坑直接更新对应 `modules/*.md`；版本变更只往 `changelog.md` 追加一两行摘要，不要把流水账塞回本文件。

## 关联与可选联动 Mod

| Mod 名称 | PackageId | 关系 | 涉及模块 |
| --- | --- | --- | --- |
| Harmony | `brrainz.harmony` | **唯一硬依赖** | 全局补丁基础设施 |
| Core + 官方 5 DLC | `ludeon.rimworld` 等 | 软 `loadAfter` | 方案基线、意识形态、延迟信件 |
| Need Bar Overflow | `amch.needbaroverflow` | 可选（软 `loadAfter`） | `NeedOverflowBridge`、`SleepQoL` |
| Yet another Optimizer | `sz.yaopt` | 可选（软 `loadAfter`） | `YaOptBridge`、两项兼容护栏 |
| ProjectE 等价交换 | `natsuki.projecte` | 可选（软 `loadAfter`） | `ProjectEConstructionGuard` |
| Replace Stuff - Continued | `memegoddess.replacestuff` | 可选（软 `loadAfter`） | `ReplaceStuffFrameCacheGuard` |
| ManyCats Toolbox Continued | `gimmecat.manycats.toolbox.continued` | 可选（软 `loadAfter`） | `ManyCatsBridge`、`ManyCatsAutoDiscovery` |
| 快速拼音搜索 | `assssssqwww.pinyinsearchfast` | 可选（软 `loadAfter`） | `PinyinSearchBridge` |

## 按需查阅索引

| 改动领域 | 文档 | 内容概要 |
| --- | --- | --- |
| 默认方案 / 快照 / 储物初始化 | [modules/policies-storage.md](modules/policies-storage.md) | 生命周期基线、异步缓冲与主线程合并、自动快捷开局、储物默认解析与回滚 |
| UiKit / 双风格 / 主面板 / 弹窗 | [modules/uikit-panel.md](modules/uikit-panel.md) | 24 文件底盘架构、MD3 vs Win10、Waylith 只读坑、系统菜单延迟关闭、Tooltip 双通道 |
| NBO 桥接 / 智能睡眠 / YAOPT 兼容 | [modules/sleep-nbo-yaopt.md](modules/sleep-nbo-yaopt.md) | 强类型委托与 `∞` 哨兵、2×2 Gizmo 状态机、防拖堂、零反射 `YaOptBridge` 与双护栏 |
| 创意工坊工作台 / 系统通知 / ManyCats | [modules/workshop-notifications-mct.md](modules/workshop-notifications-mct.md) | 原生 WinRT Toast 与 AUMID、统一发布工作台状态机、ManyCats 反射与拼音搜索 |
| 历史版本年表（冷归档） | [changelog.md](changelog.md) | `v0.1.0`–`v0.7.19` 简明里程碑（**日常开发无需读取**） |
| 废弃成员留存区 | [_deadfiles/README.md](_deadfiles/README.md) | 历史清理成员存档说明（不参与编译部署） |

## 常用仓库规则

- 提交严格隔离：`MoonLightQoL/` 与 `_templates/uikit-lib/`、`.github/` 分开提交，严禁混入 `GPT6.3Astra/`、`antigravity/` 或 `.agents/`。
- `PATCH` 位日常可递增；仅大里程碑或明确要求时进 `MINOR` 位。每次升版本同步 `About.xml` `<modVersion>`、`AssemblyInfo.cs`、`README.md` 与本文件版本行。
- 中英 Keyed XML 键集与占位符必须 100% 对称；当前无死键（394 / 394）。
