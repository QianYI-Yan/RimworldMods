# 模块卡：创意工坊工作台、Windows 原生通知与 ManyCats

涉及文件：`UI/Dialog_WorkshopWorkbench.cs`、`Patches/Patch_WorkshopUpdateLog.cs`、`Patches/Patch_ForceWorkshopUpload.cs`、`Patches/Patch_SkipUploadDelay.cs`、`Notifications/*`、`ManyCats/*`、`UI/PinyinSearchBridge.cs`、`UI/PanelManyCats*.cs`、`UI/PanelNotificationsPage.cs`。

## 一、创意工坊发布工作台（`Dialog_WorkshopWorkbench`）

- 继承 `UiDialogBase`，`720×600` 紧凑布局：`112×63`（16:9）复用 `mod.PreviewImage`、无千分位可复制 `PublishedFileId`（`CultureInfo.InvariantCulture`）、版本非空才拼；中部 3 张全宽卡片（更新日志 / Toggle 驱动介绍同步 `UiAccordionCard` / 点击驱动高级发布选项）；底部完整法务提示与可点击协议链接。
- **补丁挂点**：
  - `Workshop.Upload` Prefix / `WindowStack.Add` Prefix 接管已有条目确认窗与原版进度窗（`PublishedFileId == Invalid` 新建条目走原版）；
  - `Workshop.SetWorkshopItemDataFrom` Postfix 仅在 `!creating` 且目标匹配且勾选同步时补调 `SteamUGC.SetItemDescription`；
  - `SteamUGC.SubmitItemUpdate` Prefix 替换 `pchChangeNote`；
  - `Workshop.OnItemSubmitted` / `OnItemCreated` Postfix 通知结果（**仅成功回调置位 `uploadSucceeded`**，`CurStage` 归 `None` 后保留 `2s` 宽限期防回调竞态）。
- **状态机安全**：`ResetPending()` 与 `pendingTargetMod` 校验防跨 Mod 串台；高级选项（`translationMod / uploadBuildAssetPack / uploadSkipSourceTextures`）在失败/返回编辑/取消时回滚；`ShouldIntercept` 忽略关闭缓动期（`IsDialogClosing`）旧窗口；上传失败 `Dialog_MessageBox` 仅按本地化失败前缀接管，不误吞无关弹窗。
- **跳过倒计时与限额（0.7.18 更新）**：`Patch_SkipUploadDelay` 放行 `Dialog_ConfirmModUpload` 及第二层 `ConfirmContentAuthor` 6s 确认框（不影响删档等无关弹窗）；简介与更新日志按 Steam **UTF-8 字节数（含 `\0`）`<= 8000`** 校验并检查 `SetItemDescription` 返回值；烘焙期感知 `LongEventHandler`、上传期启用 `300s` 进度超时看门狗；优先直读本地 `About/About.xml`（兼容 `<descriptionsByVersion>`）。

## 二、进程内原生 WinRT Toast 系统通知

- **纯进程内无外部 `.exe`**：通过 `combase.dll` P/Invoke 与轻量 COM vtable 调用 WinRT Toast API；非 Windows 平台静默短路，不触发 `DllNotFoundException`。
- **COM 与 AUMID 安全**：
  - `WinRtToastNative`：`[ThreadStatic]` 确保 `RoInitialize` 每线程仅一次；工作队列上限 `128`；异常释放 `toastNotifier` 并保留 `30s` 重试退避（仅 `ForceReinitialize` 跳过节流）。
  - `AumidRegistration`：AUMID `RimWorld.MoonLightQoL`，临时 `.lnk` 写入校验后原子替换；`PropVariant` 初始化 `= default` 并经 `ole32.dll!PropVariantClear` 释放；`IPersistFile` 由 `shellLink` 强转共享 RCW，只读校验传 `0`（不传 `GPS_READWRITE`）。
- **捕获、合并与字节闸门**：
  - `LetterStack.ReceiveLetter` 仅在 `delayTicks <= 0 && CanShowInLetterStack` 捕获；`Messages.Message` 仅捕获 `Messages.IsLive`。
  - 信件锚点合并先加入信件正文，再追加先行伴随消息（避免重大信件正文被挤丢）；`mergeWindow <= 0` 先 flush 孤儿消息；定时器均带 generation token 防陈旧回调。
  - `ToastXmlBuilder` 在 `SyncRoot` 锁外执行：剥离富文本、压缩空行、去重复首行、先限 `attribution` 上限再裁 `body`，最终 XML 严格 UTF-8 `<= 4200` 字节且保持合法。

## 三、ManyCats 自动适配与拼音搜索

- **零硬依赖反射桥**：枚举 `ManyCatsToolboxSettings` / `MaintenanceSettings` 公共实例字段并经 IL 扫描映射页签归属；写入目标仅为 ManyCats 自己的 ModSettings XML。
- **只读底线（0.7.17 修复）**：`ManyCatsBridge.GetRangeFinderColors(bool createIfNull = false)` 浏览绝不自动 `field.SetValue` 写第三方字段，仅点击「添加颜色」传 `true`；`Game.Dispose` 补调 `ManyCatsBridge.FlushPendingSaves(true)`；`Additions` 设置 API 异常后直接返回 `false`。
- **拼音搜索（`PinyinSearchBridge`）**：反射绑定 `PinYinSearchFast.SearchHelper.TrySearch(string, string)` 强类型委托，普通 `IndexOf` 未命中时回退拼音；单次异常仅 `WarnOnce` 返回 `false`，不永久熔断整局搜索。
