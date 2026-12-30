# 死文件 / 未使用代码归档区

审查标记为死文件 / 未使用代码后不直接删除，先移入本目录留存并提交 Git，方便日后决定彻底删除或参考。

## 规则

- 本目录不参与编译（不在 `MoonLightQoL.csproj` 的 `<Compile Include>` 中），也不被 `build.bat` 部署进游戏。
- 当前整文件级状态（`0.7.17`）：`Source/MoonLightQoL/` 下 `84` 个 `.cs` 文件与 `MoonLightQoL.csproj` 精确 `1:1` 对应，无孤儿文件。

## 当前归档

- `2026-12-23-v0.5.0-removed-unused-members.txt`：v0.5.0 code review 后清理的 3 个未使用成员代码片段，仅作文本留存。

## 已知保留项

- `Source/Directory.Build.props`：SDK 自动加载的模板属性文件（暂留原处）。
- `ManyCatsAutoDiscovery.MappedFieldCount`：轻量诊断属性，保留供探针/排查读取。
