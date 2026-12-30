# 模块卡：Need Bar Overflow、智能睡眠 QoL 与 YAOPT 兼容

涉及文件：`NeedOverflow/NeedOverflowBridge.cs`、`SleepQoL/*`、`Patches/Patch_SleepQoL.cs`、`YaOpt/YaOptBridge.cs`、`YaOpt/ProjectEConstructionGuard.cs`、`YaOpt/ReplaceStuffFrameCacheGuard.cs`、`UI/PanelNeedOverflowPage.cs`、`UI/PanelNeedOverflowQolPage.cs`、`UI/PanelYaOptPage.cs`。

## 一、Need Bar Overflow 桥接（`amch.needbaroverflow`）

- **存储与无限上限（`∞`）**：
  - `Setting_Common.overflow` 存 `>= 0f` 启用、`raw < 0f` 禁用（`lvl = -raw - 1f`），`Infinity` 存真实 `float.PositiveInfinity`（禁用为 `-Infinity`）。
  - 对数滑条 `[0f, 2.002f]`：`2.002f` 为 `∞` 哨兵值（阈值 `2.0015f`），有限值稳夹 `[100%, 10000%] ↔ [0f, 2.0f]`；输入框识别 `∞ / inf / infinity / +inf / +infinity / 无限`。
  - 食物设置 `OverflowBonus (i==0)` 与 `ShowHediffLvl (i==4)` 同源支持 `PositiveInfinity`；`HealthStats` 只读折叠并缓存 `GetHealthEffectNames()`。
- **热路径零反射与启动锁定（0.7.17 优化）**：
  - `EnsureLoaded()` 编译强类型委托 `Func<Need, float> adjustedMaxLevelDelegate` 与 `Func<Need, bool> canOverflowDelegate`，并缓存直读静态字段 `cachedOverflowDict` / `cachedRestDrainStats`。
  - `GetEffectiveMaxLevel` / `GetRestDrainGainMultiplier` 热路径**禁止调用 `SyncLatestFromSource()`**（仅 UI 页调用）；`CompatibilityGuardBootstrap` 结束时调 `MarkStartupComplete()`，失败即锁 `lookupDone = true`。
- **写入防抖与数组安全（0.7.18 更新）**：UI 改动先落工作副本，400ms 防抖（切页/关面板/`Game.Dispose`/`Root.Shutdown` 强制 `FlushPendingSaves(true)`），`Scribe.mode != Inactive` 时延后 0.5s 重试；按 `ParseDisablingDefs → CanOverflow_Clear → WriteSettings`（不可用时兜底 `PatchApplier.ApplyPatches()`）提交。`.NET 10` RyuJIT 下改用 `TryWriteStaticArrayInPlace` 原地 `Array.Copy`（若与冷备份 `dflt*` 共享实例则先克隆替换 `dflt*` 槽）。全局默认睡眠目标上限随 NBO 休息上限自适应扩展（最高 `1000%`）。

## 二、智能睡眠 QoL 与紧凑 `2×2` Gizmo

- **单格 `75×75` Gizmo（四格 `36×36`、间距 `3px`）**：优先级 `Direct > Maintain > SleepTarget / SmartSchedule`：
  - 左上 **闲补（Maintain）**：仅非 `Work` 时段主动补觉；
  - 右上 **强补（Direct）**：无视作息睡到目标后自动清零并加 `600t` 冷却；
  - 左下 **休息目标（SleepTarget）**：仅管理 `Sleep` 时段，达标且够撑到时段结束视为自由时段；
  - 右下 **智能作息（SmartSchedule）**：兜底起床 ≥100%、上工开局 ≥75%。
- **安全与边界**：
  - `ClampTarget` 严禁睡眠目标设为非有限值（防止永不醒来）；`BuildTargetOptions` 采用分段步进（`0%`、`50%–200%` 步进 `25%`、`200%–500%` 步进 `50%`、更高追加 `1000%`），彻底消除 `∞` 死循环与 399 项爆屏；Gizmo Tooltip 对 `+∞` 显示 `∞` 防整型溢出。
  - `24h` 全睡作息表按日级 `Key` 对齐当日 0 点；双相睡眠找 `WorkStartTick` 遇下一 `IsSleepHour` 即止；`ComputeRequiredNow` 按有限 `GetEffectiveMaxRest` 封顶并缓存 `150t`。
  - **关键补丁（0.7.17 修复）**：`Patch_RestUtility_TimetablePreventsLayDown_SleepQoL` 在 `Direct && WantsSleep` 时返回 `false`，防止工作时段强补每 `211t` 被原版打断。
  - **热路径与防拖堂（0.7.17 优化）**：`recordByPawnId` O(1) 索引 + 同 tick `Guidance` 缓存；`Evaluate` 改为 `GetRecord(pawn, false)`（不为未点 Gizmo 的小人膨胀存档）；移除全量 `Pawn_JobTracker.JobTrackerTick` 补丁，改为 `MoonLightQoLGameComponent.GameComponentTick` 每 `60t` 扫 `FreeColonistsSpawned`；临睡防拖堂仅限 `!job.playerForced` 且不再无条件 `JobMaker.ReturnToPool`。
  - 全部 `Patch_SleepQoL` 补丁标 `[HarmonyAfter("amch.needbaroverflow")]`；豁免 `Downed / Deathresting / Medical Bed / Drafted / Baby`。

## 三、YAOPT 兼容（`sz.yaopt`）与双护栏

- **绝不静默改第三方配置**：仅用户主动点击并二次确认后调用 `YaOptBridge.TrySetOptionEnabled` 写盘。
- **`YaOptBridge` 零反射缓存（0.7.17 优化）**：热路径用 `IsOptionEnabledFast(id)`（1s TTL 字典缓存，写入时同步更新），启动完成后失败即锁 `lookupDone = true`。
- **两项低侵入护栏（`[StaticConstructorOnStartup]` 安装）**：
  - `ProjectEConstructionGuard`（`Natsuki.ProjectE`）：`ScanPrefix` 用 `Priority.First` + `__state` 配对防 `scanDepth` 失衡；拦截 `TrySpawnMissingConstructionResources` 与 `TryGetPortableConstructionRequest`（阻止扫描期向静态字典泄漏假任务）；`HasReliableReach` 首行用单次 `CanReach(Touch)` 快速否决，再查 `OccupiedRect()` 自身格与 8 邻格；`ResourceDeliverPostfix` 首行短路 `IsOptionEnabledFast("OptConstructDeliverResources")`。
  - `ReplaceStuffFrameCacheGuard`（`Memegoddess.ReplaceStuff`）：改用强类型 delegate（消除静态 `object[2]` 泄漏卸载地图），按 `IsOptionEnabledFast("OptFrameWorkToBuildCache")` 短路，对非原生 `Frame` / `IsNewThingReplacement` 旁路缓存读写。
- **保守规避（仅诊断不打 IL 补丁）**：`ProjectE TimeWatch × OptFastThingPhase/OptFastTickInterval`、`AccelerationTorch × OptFastThingPhase/OptMinifiedTickRate`、`NeedBarOverflow × OptFoodNeedLocalHoist`。
