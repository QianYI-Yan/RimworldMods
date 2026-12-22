# 死文件 / 未使用代码归档区

用户指示（2026-12-23）：审查标记为死文件 / 孤立文件 / 未使用代码后，不直接删除；先放进本文件夹并提交 git 存档，之后可再决定删除或留作参考，避免浪费已经写出来的文件。

规则：

- 本目录不参与编译（不在 `MoonLightQoL.csproj` 的 `<Compile Include>` 中），也不会被 `build.bat` 部署进游戏（`build.bat` 只复制 `Source` / `About` / `Languages` / `Textures` / `Defs`）。
- 后续新增死文件先移入本目录并提交 git；需要删除时再单独处理。
- 整文件级死文件当前为 0：37 个 `.cs` 与 `MoonLightQoL.csproj` 的 37 条 `<Compile Include>` 一一对应，`About` / `Languages` / `Textures` 均有引用，XML 均可解析。

## 当前归档

- `2026-12-23-v0.5.0-removed-unused-members.txt`：v0.5.0 code review 后从源码清理的 3 个新增未使用成员代码片段，仅作文本留存，不参与编译。

## 已标记但未移动（保留原处）

- v0.4.x 既有未使用成员：`MD3Widgets.DrawVerticalFade` / `DrawHoverState` / `MD3SegmentSlider` / `MD3NumberField`、`UiAnim.ResetState`、`StorageResetUtility.ApplyDefault`（非本版引入，保留原处）。
- `Source/Directory.Build.props`：SDK 自动加载的模板遗留属性（`RimWorldDir` 未被 csproj 引用），文件仍参与构建加载，暂留原处。
- `ManyCatsAutoDiscovery.MappedFieldCount`：诊断属性，历史 `rimworld-probe` 探针场景曾读取（当前仓库无活跃工具源码引用），作为轻量诊断属性保留。
