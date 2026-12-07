# 背包第一步：数据层重写 + 主页接入

> 前置阅读：`docs/Bag-MVC-Migration-Plan.md`。本文覆盖它的 P0/P1：**不再复用现有 `PlayerAsset*` 数据层**，改为背包模块自带协议 + 自己的 Store/Model；目标是把背包主页面真正接到项目里，数据来自服务端。
> 非目标（本步不做）：物品弹窗、合成、红点、服务器推送、其他页面迁移。

---

## 1. 结论：目标能达成，但有 3 个前提

| 前提 | 不满足会怎样 |
| --- | --- |
| 服务端可以配合改协议（或新协议与现有 501/502 字节一致） | 客户端写完也没数据，只能一直跑 FakeGateway |
| 物品静态配置（名字/图标/品质/分类）有来源 | 页面只能显示 `itemId + 数量`，UI 不可用 |
| 旧 `PlayerAssetController` 暂时保留 | `MainHallUI`(金币)/`CharacterUI`/`GachaUI` 都还在用它，直接删会全线崩 |

“大替换”的可行路径不是一次删完，而是：**背包先换血 → 其它页面逐个迁移 → 最后删旧层**。删旧层是最后一步，不是第一步。

---

## 2. 目标结构

```
Assets/Scripts/Applications/Bag/            ← 新：背包模块（纯 C#，零 UnityEngine 依赖）
├── BagProtocol.cs          // 唯一的协议出口：消息 ID + Build/Parse（字节 ↔ DTO）
├── BagSnapshotData.cs      // 线上 DTO：revision + itemId/quantity 列表（不可变）
├── IBagGateway.cs          // 抽象：请求 + 回调 + Tick（超时）
├── BagGateway.cs           // 实现：NetworkManager 收发、requestId 配平、监听常驻
├── BagStore.cs             // 当前数据快照 + revision + 校验
└── BagModel.cs             // 状态机 + 筛选/排序 + ViewState + Changed 事件

Assets/Scripts/Presentation/UI/Panels/Bag/  ← 页面层（只认 UIBase + Model）
├── BagView.cs              // UIBase：渲染 + 上抛事件（改造现有文件）
├── BagController.cs        // view ↔ model 编排（薄，100 行内）
└── BagViewState.cs         // 渲染用 DTO（View 不碰领域对象）
```

依赖方向（严格单向）：

```
UIManager → BagView(UIBase) → BagController → BagModel → IBagGateway → NetworkManager
                                 ↑                └── BagStore
                          Changed 事件
```

`BagModel` 不 `using UnityEngine`、不 `using Infrastructure.Network`。这是“数据层重写”最有价值的一条：**Model 可以脱离引擎和网络单测**。

---

## 3. 协议契约（第一步只需要一对消息）

帧格式由 `NetworkManager` 固定，不动：`[ushort msgId][int32 bodyLen] + body`，小端。

```text
510  BagSnapshotReq
    int64 requestId

511  BagSnapshotResp
    int64 requestId
    int32 result          // 0 = 成功，非 0 = 失败（见下）
    int64 assetRevision   // 服务器单调递增版本号
    int32 count
    count × { int32 itemId, int64 quantity }
```

结果码（先定这几个，够用）：

| code | 含义 |
| --- | --- |
| 0 | 成功 |
| 1 | 请求格式非法 |
| 2 | 未登录 / 会话失效 |
| 9 | 版本冲突（保留，将来带 revision 的写请求用） |

设计取舍：

- **不再传 errorMessage 字符串**。错误文案按 code 客户端本地化，省字节也避免编码/长度校验的一堆边界。
- **响应里带 revision**。即使暂时没有推送，也用它判乱序/重放；以后上推送不用改模型。
- **ID 落在 500–599**。`MessageDefine` 里目前只登记到 400–499 的战斗区间，背包的 501–506 是“无主区”。新协议登记 500–599 为「物品/背包」，常量仍写在 `BagProtocol.cs`（唯一来源），服务端照抄。

协议文件是**唯一更换点**：服务端暂时不能改 510/511 时，就照 501/502 的字节写解析，页面照跑；等能改了只动 `BagProtocol.cs`。

---

## 4. 时序（打开到渲染）

```
MainHallUI.OnBagClick
  → UIManager.OpenFullScreenUI<BagView|BagUI>()      // 导航仍由 UIManager 负责
  → UICacheManager 按地址加载 prefab
  → BagView.Open(context)
      → OnOpen：new BagModel(BagGateway.Instance) → new BagController(this, model)
               → model.Activate() → gateway.RequestSnapshot(...)
  → 服务器 511 → BagGateway 解析 → BagStore.Apply → BagModel.RaiseChanged
  → BagController.Render(state) → BagView.Render(state)
  → 关闭：UIBase.Close → OnClose → controller.Dispose()（退订本地事件，不发网络请求）
```

关键约束：

1. **Gateway 常驻，监听只注册一次**。不要“每次打开 AddMessageListener、关闭 Remove”——`NetworkManager` 的监听不在 `EventBus.UnsubscribeAll` 的清理范围内，漏一处就是“一次响应 apply 两次、数量翻倍”。结构上消灭它：`BagGateway` 单例，构造时注册，应用生命周期不注销。
2. **请求配平**：`requestId` 自增，响应按 id 匹配；不匹配直接丢（服务端的旧响应/重放）。
3. **超时必须做**：5 秒无响应 → 进入 `Failed`，带重试按钮。没有推送的情况下，超时是唯一的兜底。
4. **Model 的 Tick 由 View 驱动**：`BagView.Update()` → `controller.Tick(Time.deltaTime)`。Model 里不出现 `Time`。

---

## 5. 状态机（够用就好）

```
Idle → Requesting → Ready
                 ↘ Empty
                 ↘ Failed(code)   ── 重试 → Requesting
```

`BagViewState { LoadState, Items, Filter, Sort, Ascending, ErrorCode, Revision }`。

`Changed` 事件只在状态真正变化时触发（值相等就不发），避免每帧/重复渲染。

---

## 6. 执行顺序（建议按天拆）

| 步骤 | 内容 | 产物 / 验收 |
| --- | --- | --- |
| **D0 契约** | 与服务端确认 510/511（或先对齐 501/502 字节）；确认物品配置来源 | 一页协议文档，双方签字 |
| **D1 协议** | `BagProtocol.cs` + `BagSnapshotData.cs`，纯静态编解码 | EditMode 单测：Build→Parse 往返、截断/超长/负数/重复 id 全部抛 `InvalidDataException` |
| **D2 网关** | `IBagGateway` + `BagGateway` + `FakeBagGateway` | Fake 实现能让页面离线跑；真实实现能用控制台日志证明只注册一次监听 |
| **D3 数据** | `BagStore` + `BagModel`（含排序/筛选/状态机） | 单测：乱序 revision 丢弃、重复 itemId 拒绝、Empty/Ready 判定 |
| **D4 页面** | 改造 `BagView`（Render + 三态 + Update Tick）+ `BagController` | 编辑器里用 FakeGateway 跑通：加载中→列表→空→失败→重试 |
| **D5 接入** | `[UIAddress]`（或把 `BagView` 改名 `BagUI`）；`MainHallUI` 指向新类型；组合根放进 `OnOpen` | 大厅 → 背包 → 返回 → 再进，无 NRE、无重复监听 |
| **D6 联调** | 连真服务端 | 见下方验收清单 |

**D5 里那个“地址与类名”的坑**：`UICacheManager` 目前用 `uiType.Name` 当 Addressables 地址，而 `BagUI` 地址指向的 prefab 上挂的是 `BagView`。两种解法，二选一：
- 加 `[UIAddress("BagUI")]` 特性，`UICacheManager` 三行改动解析它（推荐，类名与热更地址从此解耦）；
- 或把 `BagView` 改名 `BagUI`（**保留 .meta 的 guid**，prefab 引用不断），地址不动。

---

## 7. 验收清单（这步做完应该能全过）

- [ ] 大厅点背包 → `[UIManager]` 日志可见 → 列表显示服务器上该账号的真实物品
- [ ] 分类/排序切换即时生效，且不重新发请求（纯本地视图状态）
- [ ] 关闭再打开 10 次：`NetworkManager` 监听数量恒为 1，物品数量不翻倍
- [ ] 断网/后端未响应：5 秒后进失败态，可重试，不卡死、不抛异常
- [ ] 空背包显示空态而不是“加载中”
- [ ] 退出背包后没有来自后台响应去渲染已销毁的 View（日志里不应出现对已关闭界面的 Render）
- [ ] `BagProtocol` / `BagStore` / `BagModel` 的单测在 EditMode 下全绿（不依赖引擎、不依赖网络）

---

## 8. 旧层怎么退场（顺序很重要）

1. **本步只做“并存”**：背包走新层，其它页面继续用 `PlayerAssetController`。
2. 迁移 `MainHallUI`（金币）→ `CharacterUI` → `GachaUI`，每迁一个删一段旧代码。
3. 最后删除：`Applications/PlayerAsset/*`、`Presentation/UI/Panels/BagModel.cs`、`Panels/BagController.cs`、`Panels/BagUI.cs`，以及 `Panels/Bag/` 下的 demo 文件（`BagPreview`、`BagItem`、`BagDetail*`、`ItemViewData`…）。
4. 删之前先 `[Obsolete]` 标记一轮，让编译警告替你找出所有残留引用。

注意：`ItemDetailViewData` 定义在 `Panels/BagModel.cs` 里，`ItemDetailPopup` 还在用它——删那个文件时要先把 DTO 摘出来。

---

## 9. 待拍板

1. 服务端这次是否一起改？510/511 能不能加？
2. 物品名字/图标/品质：沿用 `ConfigManager` 的 `ItemConfig`，还是先只显示 `id + 数量`？
3. 现有「请求号区间」机制（先申请一段 id 再分配）要不要保留？背包单条请求用本地自增 `requestId` 就够了，我倾向不保留。
