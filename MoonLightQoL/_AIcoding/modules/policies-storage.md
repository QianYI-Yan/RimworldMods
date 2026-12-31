# 模块卡：默认方案与储物重置

涉及文件：`Policies/PolicyBaseline.cs`、`Policies/PolicyRegenerator.cs`、`Policies/PolicySnapshotWorkflow.cs`、`Storage/StorageResetUtility.cs`、`Patches/Patch_PolicyLifecycle.cs`、`Patches/Patch_RenamePolicy.cs`、`Patches/Patch_StorageSettingsClipboard_ResetGizmo.cs`、`Patches/Patch_ITabStorage_ResetButton.cs`、`Patches/Patch_ZoneStockpile_RecordPreset.cs`。

## 一、默认方案重新生成与基线机制

- **四类数据库**：`OutfitDatabase`、`FoodRestrictionDatabase`、`DrugPolicyDatabase`、`ReadingPolicyDatabase`；读档先 `new Game()` 再被 Scribe 覆盖。
- **生命周期捕获**：
  - `Game.InitNewGame` Prefix（`Priority.First`）记录构造期基线；
  - `GameComponentUtility.StartedNewGame` Postfix（`Priority.Last`）跑在异步 `LongEventHandler` 线程，**严禁在工作线程直接写 `baselineTemplates` 或调 `Scribe`**；捕获结果写入加锁待提交缓冲，由主线程 `Root.Update`（检查 `Scribe.mode == Inactive`）替换基线并写全局快照。
- **命名与改名兼容**：
  - 仅本模组插入方案追加 `（default）`（全角括号），重名按 ` (2)`、` (3)` 递增；已有/手动改名方案不碰。
  - `Patch_RenamePolicy`：`Dialog_Rename<Policy>.MaxNameLength` Postfix **必须**校验 `__instance is Dialog_RenamePolicy`（.NET 10 泛型共享 Canonical JIT 代码，不校验会污染全游戏重命名弹窗）。
- **只读扫描与来源发现**：
  - `GetPolicyCarrierMembers` 仅扫实例 `FieldInfo`（已移除 `PropertyInfo` 与 `Static`，避免触发第三方 getter 副作用）。
  - 旧档回退模板按会话缓存，`legacyFreshErrors` 在手动点击刷新时清空。
- **快照差异合并与自动快捷开局**：
  - 全局快照位于 `GenFilePaths.ConfigFolderPath\MoonLightQoL_NewGameSnapshot_<环境哈希>.xml`（`Autosave-` 在 Prefix/Postfix 入口提前过滤，空文件名直接早退）。
  - 合并时任意分类枚举/克隆失败立即中止并保留原基线（禁止 `Clear()` 整表覆写）；`useBaseline == true` 时活体 `SaveExisting` 仅参与去重签名，**绝不写回基线**。
  - `PolicySnapshotWorkflow` 销毁原游戏后若快速新游戏启动失败/超时，主线程优先重载原存档，失败则回退 `GenScene.GoToMainMenu()`。

## 二、储物筛选初始化

- **非破坏性默认解析优先级**：
  1. `defaultStorageSettings != null && filter != null`（显式空默认筛选保持为空，不回退固定筛选）；
  2. `fixedStorageSettings != null`（显式空固定筛选保持为空）；
  3. 真实父级 `GetParentStoreSettings()` 且允许项 > 0（跳过 `EverStorableFixedSettings()` 合成单例）；
  4. 仅核实过的原版 `ThingComp`（`CompChangeableProjectile` 迫击炮/炮塔、`CompBiosculpterPod`）按新建初始化逻辑生成默认，未知第三方 Comp 隔离跳过。
  - `defaults`、`fixedSettings`、`parentSettings` 三路来源均分别取对应的 `.Priority`（`StoragePriority.Unstored` 兜底为 `Normal`）；解析不到有效数据严格 no-op；显式空默认模板（`AllowedDefCount == 0`）尊重原版语义写入并在提示中明确告知玩家将清空全部允许项。
- **储存区预设与共享组**：
  - `Patch_ZoneStockpile_RecordPreset` 记录 `zone.ID → preset` 并随存档持久化；未记录预设的旧区视为无数据。
  - `CopyPasteGizmosFor` Postfix（`Priority.Last`）将 `StorageSettings s` 传入命令，点击时若帧缓存已清仍可回退补全目标。
  - `StorageGroup` 优先匹配当前选中成员（不限 `Thing`/`Zone`），批量重置前拷贝目标快照；写入前备份完整 `StorageSettings`，异常自动回滚并校验。
- **缓存生命周期**：`StorageResetUtility.ClearCache()` 每帧在 `GameComponentUpdate` 清理；`Game.Dispose` 清理缓存与区域预设映射。
