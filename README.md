# 有可交付委托时绿屏 / Green Screen When Marketplace Requests Are Deliverable

Probably Stolen（AppID 4348910）的原生 ModLoader Mod。

- Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3842557106
- 当前版本：1.0.1

## 功能

市场委托里只要有**可以立刻交付**的委托，商店里市场委托入口的屏幕就会变成游戏自带的绿色；没有可交付委托时恢复原色。

- 可交付判断完全调用游戏自身接口（与委托界面“交付”按钮相同的判断），不自己检查库存、不重写委托规则
- 每 0.5 秒检查一次；另外在游戏自己刷新委托的时机（打开委托界面、读档、接受/交付委托等）立即检查
- 变绿时保留原版的明暗层次：纸面米黄映射为浅绿、橙红高光/图案映射为中绿，灰色边框保持中性，发光感不丢
- 纹理读回失败时自动退化为整体染色，保证仍然可见
- 只改入口屏幕；点开后的市场委托界面完全不改
- 不修改原版通知提示、委托奖励、库存或存档
- 绿色使用游戏自带的绿色

## 已知限制

- 与店铺装修类 Mod（如「深空当铺 · 月光夜间小店」）**冲突**：装修 Mod 对入口屏幕有状态校验（按 sprite 名识别），绿屏替换 sprite 会触发其整体回退（全店变回原版）；撤销绿屏或装修 Mod 任一即可恢复。本 Mod 对"替换 sprite 引用"型视觉 Mod 已做跟随兼容，但无法兼容"状态校验 + 失败回退"型装修 Mod。

## 需求

- Probably Stolen **0.46D**
- 游戏原生 ModLoader（无需 BepInEx / MelonLoader）

## 安装（本地）

```powershell
dotnet build .\MarketplaceRequestsGreenScreen.csproj -c Release
.\scripts\deploy.ps1
```

`dotnet` 不在 PATH 时：

```powershell
.\scripts\deploy.ps1 -Dotnet "D:\app_code\scoop\apps\dotnet-sdk\current\dotnet.exe"
```

部署会复制 `MarketplaceRequestsGreenScreen.dll` 和 `manifest.xml` 到：

```
<游戏目录>\Mods\MarketplaceRequestsGreenScreen\
```

启动游戏 → 标题画面 Mods → 启用「有可交付委托时绿屏」→ 重启游戏。

## 日志

`Player.log` 中查找 `[MarketplaceRequestsGreenScreen]`：

- `入口已定位：... | sprite=marketplace_pc | 通知层=marketplace_pc_notif | 原色=(...)`
- `市场委托可交付（...），入口屏幕已变绿`
- `市场委托不可交付（...），入口屏幕已恢复原色`
- 贴图生成失败时会写 `入口绿色贴图生成失败，回退为整体染色`

没有可交付委托时不会变绿是正常的；日志会说明当前委托数量和判断结果。

## 开发说明

- 目标框架 `netstandard2.1`；引用游戏自带 `0Harmony` 2.4.2、`Assembly-CSharp`、`UnityEngine.CoreModule`，全部 `Private=false`。
- 入口是场景对象 `PC`（`StorePC` 组件）上的 `SpriteRenderer`，贴图为 `marketplace_pc`；通知层是 `pc_notif`。
- 详细数据流与接口证据见 [docs/game-logic.md](docs/game-logic.md)。

## 许可

MIT，见本目录 [LICENSE](LICENSE)。
