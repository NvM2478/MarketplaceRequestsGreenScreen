# 游戏逻辑与接口调研记录

> 目标游戏：**Probably Stolen** 0.46D（AppID 4348910，Unity 2021.3.45f2 / Mono）
> 本文记录「有可交付委托时绿屏 / Green Screen When Marketplace Requests Are Deliverable」的接口证据与实现方式。

## 1. 市场委托数据流

1. `PlayerStore.Instance.storeRequests`：public `List<StoreRequest>`，玩家当前接下的市场委托。
2. `StoreRequest.CanFillRequest()`：public 实例方法，游戏官方的“现在能否交付”判断。
   - 遍历 `EmporiumEntry.Instance.GetAllOwnedItems(false, true)`；
   - 用 `CanThisItemFillRequest(GameItem)` 按 `requiredItem` 计数，排除 `ITEM_BEHIND_LOCK_TAG` 与上锁的 `LOCKED_CONTAINER_TAG`；
   - 数量达到 `requiredItemCount` 时返回 true。
3. `StoreRequestElement.Init(StoreRequest)` 用 `CanFillRequest()` 设置交付按钮是否可用，说明这是玩家可见的官方判断。
4. 本 Mod 只调用 `CanFillRequest()`，不自己遍历库存、不重写判断。

## 2. 入口对象

- 入口控制器：`StorePC`（public MonoBehaviour）。
  - `StorePC.RefreshState()`：根据 `PlayerStore.Instance.storeRequests.Count` 控制提示。
  - `StorePC.SetState(int)`：state 0/1/2 控制 `letter` / `dot` 两个提示子对象。
- `PCUIManager.storePC`：public 字段，直接引用入口控制器。
- 场景对象：**`PC`**，位于 `--Interactable` 节点下；在 `level1` 中默认 `active=false`，解锁市场委托后由游戏激活。
- `PC` 上的画面：`SpriteRenderer`，sprite 为 **`marketplace_pc`**（960×540，暖黄色纸/屏幕）。
- 提示子对象：
  - `pc_notif`（`StorePC.letter`）：sprite `marketplace_pc_notif`；
  - `pc_alert`（`StorePC.dot`）：sprite `pc_count-Sheet_0`，32×32 三个感叹号动画。

## 3. 原版发光的两种颜色

入口贴图的主色：

| 颜色 | RGB | 作用 |
|---|---|---|
| 纸面米黄 | (224, 208, 155) | 底色/发光主体 |
| 橙红 | (204, 119, 85) | 图案与通知高光 |
| 橙棕 | (187, 145, 101) | 纸边/阴影过渡 |
| 灰色 | (121, 116, 110)、(100, 83, 85) 等 | 边框/阴影 |

`pc_notif` 把纸面部分像素替换为橙红 (204,119,85)，形成第二层高光；原版靠“米黄 + 橙红”两种暖色制造发光感。

## 4. 变绿方式（色相映射）

直接 `SpriteRenderer.color = Color.green` 会把两层暖色压成一片暗绿，失去发光层次，因此改为色相映射：

1. `marketplace_pc` 与 `marketplace_pc_notif` 的 `m_IsReadable=false`，不能直接 `GetPixels`。
2. 运行时用 `Graphics.Blit` + `RenderTexture` + `ReadPixels` 把贴图读到可读的 `Texture2D`。
3. 对每个像素做 HSV 转换：
   - 饱和度低于 0.2 的灰色/白色（边框、阴影）保持原样；
   - 其余暖色把色相设为 0.33（绿色），保留原饱和度和明度；
   - 米黄 → 浅绿，橙红 → 中绿，橙棕 → 中间绿。
4. 用处理后的像素生成新贴图与新 `Sprite`，替换 `PC` 和 `pc_notif` 的 sprite；没有可交付委托时换回原 sprite。
5. 读回/生成失败时回退为 `SpriteRenderer.color = Color.green` 的整体染色，并在日志中说明。

这样保留原版的明暗与两色层次，只是把暖色光换成绿色光；灰色边框保持中性。

## 5. 本 Mod 的挂接方式

常驻监视器（`DontDestroyOnLoad`）每 0.5 秒：

1. 通过 `PCUIManager.Instance.storePC` 定位入口；找不到时用 `Resources.FindObjectsOfTypeAll<StorePC>()` 过滤场景实例兜底。
2. 取 `StorePC.GetComponent<SpriteRenderer>()` 和 `StorePC.letter.GetComponent<SpriteRenderer>()`，记录原始 sprite/color。
3. 调用 `StoreRequest.CanFillRequest()` 判断当前是否有可交付委托。
4. 状态切换时应用绿色贴图或恢复原样。

立即检查的 Harmony Postfix：

| 挂接点 | 作用 |
|---|---|
| `PCUIManager.Start` | 界面管理器就绪后定位入口 |
| `StorePC.RefreshState` | 原版在委托列表变化/读档/交付时刷新 |
| `StorePC.SetState` | 新委托激活时刷新 |
| `StoreRequestElement.Init` | 打开委托界面、游戏自己判断交付时立即刷新 |

0.5 秒轮询只作兜底，因为游戏没有统一的“玩家搬动物品”事件。

## 6. 为什么之前的验证版没反应

之前改的是 `EmporiumScreen`（会通过 `_Emission` 发光的屏幕组件）。日志证明 `EmporiumScreen.Start` 一次都没执行；场景 `level1` 中没有任何 `EmporiumScreen` 组件。市场委托入口实际是 `PC` 对象上的 `SpriteRenderer`，与 `EmporiumScreen` 无关。

## 7. 绿色来源

- 游戏 `Interactable` 的静态构造把 `SELECT_COLOR` 设为 `Color.green`（private static，外部不能直接读）。
- 本 Mod 的色相映射使用绿色色相，回退染色使用同值的 `UnityEngine.Color.green`。

## 8. 不改动

- 不改点开后的市场委托界面（`PCUIManager.panel` / `_MarketplaceRquestPC`）。
- 不改 `pc_alert` 感叹号提示。
- 不改委托规则、奖励、库存、存档。

## 8.5 与视觉类 Mod 的冲突分析与自愈机制（1.0.1 实测）

玩家两类反馈：①有可交付委托时不绿屏；②装装修类 Mod 后提交任务、全店变回原版。根因与处理：

- **机制 A（sprite 引用型视觉 Mod）**：对方替换 `renderer.sprite`。1.0.0 版绿屏应用后不校验（状态闩），被覆盖即失效，且 `Restore` 写回过期快照覆盖对方。**1.0.1 修复**：绿屏期间每 tick 校验（`EnsureApplied`），发现接管则基于新外观重新生成绿版（跟随叠加）；`Restore` 写回最后观察到的外部外观（假 null 时退回快照兜底，防止入口消失）。
- **机制 B（状态校验型装修 Mod，实锤案例：月光夜间小店 `lanbao_shop_night_theme`）**：其 `fixtures.json` 把 `--Interactable/PC`、`pc_notif` 列为装修目标，`FixtureTheme.Tick` 按 `sprite.name == originalName` 校验；绿 sprite（`Sprite.Create` 无名）被判"Unrecognized fixture state"→ **异常 → 其自我回退全店**（`Restored ... reason=failure`，Player.log 实录）。绿屏每次切换 sprite（变绿/恢复）都会触发一次。**无法在本 Mod 侧兼容**（名字继承实验失败：对方认名后重新装修形成拉锯，且其回退流程中的短命 sprite 会污染恢复记录）；结论为互斥，README 已注明。彻底共存需覆盖层架构（不动原 sprite），复杂度不值得。
- 日志诊断树：无本 Mod 日志=补丁未生效；无"入口已定位"=定位失败；有定位无翻转=判断链被劫持（查"检查可交付委托时异常"）；有"已变绿"但玩家说没绿=视觉被覆盖（1.0.1 起会自愈并打"检测到入口视觉被外部接管"日志）。

## 9. 日志与验证

- 日志位置：`C:\Users\<用户名>\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`
- 前缀：`[MarketplaceRequestsGreenScreen]`
- 关键日志：
  - `入口已定位：... | sprite=marketplace_pc | 通知层=...`
  - `市场委托可交付（...），入口屏幕已变绿`
  - `市场委托不可交付（...），入口屏幕已恢复原色`
- 实机验证：有可交付委托时入口变绿且保留明暗层次；拿走/卖掉物品后恢复；点开委托界面不绿；禁用 Mod 后恢复。
