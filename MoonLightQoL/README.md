# MoonLight QoL

RimWorld 1.7 轻量功能增强模组，提供默认方案重新生成、储物筛选初始化、功能开关与创意工坊发布工作台、Windows 原生系统通知，以及面向常用模组的可选适配面板。面板采用仿桌面窗口设计，内置 **Material Design 3** 与 **Windows 10 Dark** 双风格无缝切换。

- Package ID：`yintx.deepseek.moonlightqol`
- 版本：`0.7.20`
- 支持版本：RimWorld `1.7`（`net10.0` / `Harmony 2.4.3`）
- 唯一硬依赖：Harmony（`brrainz.harmony`，Workshop `2009463077`）
- 语言：简体中文 / English
- Steam 创意工坊：[MoonLight QoL](https://steamcommunity.com/sharedfiles/filedetails/?id=3861108282)

---

## 核心功能

### 1. 重新生成默认方案
- 扫描当前环境（含 DLC 与模组）实际可生成的着装、食物、用药与阅读默认方案，显示数量与来源。
- 新游戏开始时捕获包含场景与 `GameComponent` 追加项的基线并随存档持久化；旧存档按会话缓存只读扫描与组件图补全。
- 支持单选、多选或一键追加到当前存档列表底部；插入名称自动追加 `（default）`，冲突按 Windows 机制编号为 ` (2)`、` (3)`，不改动已有方案。
- 支持全局新游戏快照与差异合并（只追加差异项，不覆盖或抹除已有基线）。
- 放宽 `Dialog_RenamePolicy` 的改名字符与长度限制（仅作用于原版方案改名弹窗，不影响其他重命名窗口）。

### 2. 初始化储物设定
- 选中储物建筑（含蓝图、框架、原版附属储物组件）或储存区时，在底部指令栏与 `ITab_Storage` 提供「初始化储存设定」入口。
- 仅在解析到有效默认数据（显式默认 / 固定筛选、真实父级筛选或建造时记录的储存区预设）时写入；无有效数据时保持原样并提示。
- 未知第三方 `ThingComp` 隔离跳过；共享储存组按组重置一次；写入异常自动回滚。

### 3. 功能开关与创意工坊发布工作台
分为「常规功能」与「Mod 上传优化」两个子页签：
- **常规功能**：界面动画开关与 3 档速度（舒缓 `0.65x` / 标准 `0.85x` / 轻快 `1.0x`）、Alt+F4 退出二次确认（拦截 Waylith `WindowClose`，长事件加载期间自动放行）、禁用开发者模式伪翻译、空格键仅暂停不解除暂停。
- **Mod 上传优化**：
  - 强制显示「上传 / 更新到创意工坊」入口；
  - 跳过上传确认等待倒计时（仅作用于 `Dialog_ConfirmModUpload`，不影响删档等其他危险确认框）；
  - 统一的「创意工坊发布工作台」（`Dialog_WorkshopWorkbench`，基于 `UiDialogBase`）：仅接管已有工坊条目更新（首次创建走原版流程）；16:9 预览图、无千分位可复制 `PublishedFileId`、中英文多行更新日志（支持草稿记忆）、可选同步 `About.xml` 简介（按 UTF-8 字节含结束符实时校验 8,000 字节上限，可临时微调不改动本地文件）、高级发布选项回写与联动、分阶段上传进度条与失败返回编辑。

### 4. 系统通知（进程内原生 WinRT Toast）
- 通过 `combase.dll` 原生 WinRT COM 直接推送至 Windows 通知中心，**无需额外 `.exe` 或 SDK DLL**（非 Windows 平台安全静默跳过；Windows 上会按 AUMID 规范创建或校验开始菜单快捷方式以启用通知标识）。
- 支持仅后台失焦推送、按信件 / 消息类型筛选、信件锚点合并伴随消息（`0 / 1 / 2 / 5` 秒）、200ms 短时去重、仅重大威胁发声。
- 自动剥离富文本标签、压缩空行、去除重复首行，并严格按 UTF-8 字节截断至 `<= 4200` 字节；含测试通知与恢复默认。

### 5. 好多猫工具箱适配（可选）
- 运行期反射自动枚举与映射 `ManyCats Toolbox Continued` 的设置与维护项，未安装时整页隐藏。
- 支持空格分词多词 AND 跨页签搜索，联动「快速拼音搜索」提供全拼 / 简拼 / 模糊音匹配，提供「一键启用全部功能」（二次确认）。

### 6. Need Bar Overflow 与智能睡眠 QoL（可选）
- 启用 `AmCh.NeedBarOverflow` 后显示「NBO 设置」与「QoL」两个子页签，未安装时整页隐藏。
- **NBO 设置**：Master-Detail 分类导航（溢出上限 / 食物设置 / 速率修正 / 成员范围 / 手动禁用），400ms 防抖写入，克隆替换数组避免污染 `dfltStats`；溢出上限与食物两项支持无限上限 `∞`（`float.PositiveInfinity`）及直接输入数值 / `∞ / inf / 无限`。
- **智能睡眠 QoL**：单格 `75×75` 的 `2×2` 紧凑 Gizmo（闲补 / 强补 / 休息目标 / 智能作息），目标下拉采用分段步进（`0%` 关闭、`50%–200%` 步进 `25%`、`200%–500%` 步进 `50%`、更高可选 `1000%`；睡眠目标禁止设为无限）。默认兜底起床 ≥100%、上工开局 ≥75%；可选临睡防拖堂（仅作用于 `!job.playerForced` 自动任务，按真实剩余睡眠时间判定，进度 ≥75% 允许收尾，拒绝新任务不再无条件调用 `JobMaker.ReturnToPool`）。

### 7. YAOPT 兼容与诊断（可选）
- 启用 `sz.yaopt` 后显示兼容页，未安装时整页隐藏，绝不静默修改 YAOPT 配置。
- 提供 `ProjectEConstructionGuard`（`EnergyCondenser` 供料可达性含目标自身格与单一供料所有权）与 `ReplaceStuffFrameCacheGuard`（特殊 `Frame` 旁路缓存），签名不匹配时自动降级。
- 下方提供只读冲突诊断、一键复制诊断信息与需用户二次确认的关闭选项按钮。

---

## 关联与可选联动 Mod

| Mod 名称 | PackageId | 关系 | 涉及模块 |
| --- | --- | --- | --- |
| Harmony | `brrainz.harmony` | **硬依赖** | 全局 Harmony 补丁 |
| Need Bar Overflow | `amch.needbaroverflow` | 可选（软 `loadAfter`） | `NeedOverflowBridge`、`SleepQoL` |
| Yet another Optimizer (YAOPT) | `sz.yaopt` | 可选（软 `loadAfter`） | `YaOptBridge`、两项兼容护栏 |
| ProjectE 等价交换 | `natsuki.projecte` | 可选（软 `loadAfter`） | `ProjectEConstructionGuard` |
| Replace Stuff - Continued | `memegoddess.replacestuff` | 可选（软 `loadAfter`） | `ReplaceStuffFrameCacheGuard` |
| ManyCats Toolbox Continued | `gimmecat.manycats.toolbox.continued` | 可选（软 `loadAfter`） | `ManyCatsBridge`、`ManyCatsAutoDiscovery` |
| 快速拼音搜索 | `assssssqwww.pinyinsearchfast` | 可选（软 `loadAfter`） | `PinyinSearchBridge` |

---

## 界面与 `UiKit/` 架构

- **独立非模态窗口**：位于 `WindowLayer.GameUI`，支持拖动、八向缩放、最小化 / 最大化、左上角月亮图标单击开系统菜单 / 双击关窗、`Ctrl+W` 关闭。
- **零业务依赖 `UiKit/`（24 文件）**：位于 `Source/MoonLightQoL/UiKit/`（同步模板见仓库根目录 `_templates/uikit-lib/`），统一承载：
  - 主题与渲染器：`UiStyleKind`、`UiThemeTokens`、`UiTheme`、`Material3` / `Win10` 双渲染器；
  - 输入与原语：`UiWidgets`（单行 / 多行显式使用 `Text.textFieldStyles[1]` / `Text.textAreaStyles[1]` 透明样式，MD3 Outlined `4px` 圆角、Win10 直角 Token 底色）、`UiSliderWithInput`、`UiDrawPrimitives`、`UiText`、`UiAnim`、`UiFlowLayout`；
  - 组合底盘：`UiDialogBase`、`Dialog_UiConfirm`、`UiAccordionCard`、`UiSettingsRows`、`UiSubTabs`、`UiSubPageHost`、`UiMasterDetailNav`、`UiMenuVisuals`、`UiMenuWindow`、`UiTooltip`（窗口 + 全局 HUD Overlay 双通道）。

---

## 加载顺序与兼容性

- `About.xml` 仅声明 `brrainz.harmony` 为 `<modDependencies>`，其余官方 DLC 与可选联动模组均为软 `<loadAfter>`，无 `<incompatibleWith>`。
- 无 XML Def Patch；跨模组桥接均为运行期延迟反射，关键补丁均配备 `Prepare()` 判空与优先级控制（如 HUD Tooltip Overlay 使用 `Priority.Last`，`SleepQoL` 标明 `[HarmonyAfter("amch.needbaroverflow")]`）。
- 中英 Keyed 本地化键集与占位符保持 100% 对称。

---

## 构建与部署

```powershell
# 编译 Release（0 警告 / 0 错误）
dotnet build MoonLightQoL\Source\MoonLightQoL\MoonLightQoL.csproj -c Release --no-restore

# 编译并部署到 RimWorld Mods 目录（无暂停）
$env:MLQ_NO_PAUSE = '1'
cmd /c MoonLightQoL\build.bat
```

> 注：本项目的 `MoonLightQoL.csproj` 使用 `<EnableDefaultItems>false</EnableDefaultItems>`，新增或删除 `.cs` 文件时需手动同步更新 `<Compile Include="..." />`。

## 开发记录

详细的版本变更历史、技术踩坑、探针验收结论与设计约束请查阅 [`_AIcoding/_notes.md`](_AIcoding/_notes.md)。
