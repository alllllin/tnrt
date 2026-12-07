# 背包接入 MVC 改造计划

> 目标：让 `BagView` + `BagController` + `BagModel` 这套 MVC 成为项目真正的背包，由 `UIManager` 负责页面生命周期与导航，数据来自 `PlayerAssetStore`（服务器快照 + 增量），跨界面刷新走 `EventBus`。
> 范围：**只动 UI 架构这一小块**；`Applications` / `Infrastructure` / `Data` 保持现有分层。

---

## 1. 现状勘察（结论先行）

| 事实 | 证据 |
| --- | --- |
| `UIManager` 用 **类型名当 Addressables 地址** 加载 prefab | `UICacheManager.cs:81` `string assetKey = uiType.Name;` |
| Addressables 里 `BagUI` 指向的 prefab 上挂的是 **BagView**，不是 `BagUI` | `UI.asset:60-61` guid `30d0b1c3…` → `rect_bag_screen.prefab`；`rect_bag_screen.prefab:3524` 的脚本 guid 是 `BagView.cs`，`_uiLevel: 1`(FullScreen) |
| `BagUI` 类 **没有挂在任何 prefab 上**（空壳，59 行，`Render` 空实现） | `BagUI.cs.meta` guid `87b2c3d4…` 全工程仅出现在它自己 |
| 因此现在从大厅点背包 = 打开一个**没有被组合的** BagView | `MainHallUI.cs:150` `OpenFullScreenUI<BagUI>()` |
| 正式版 `BagController`（208 行）已经会：订阅资产事件、`OpenPopupUI<ItemDetailPopup>`、发起合成、Toast | `BagController.cs:36-53, 89-96, 114-119` |
| 正式版 `BagModel`（477 行）已经会：从 `IPlayerAssetReadModel` + `IItemCatalog` 重建列表、`GetDetail`、`TryGetSynthesisTarget`、`BagLoadState` | `BagModel.cs:239-475` |
| `BagControllerFactory.CreateDefault()` 已存在，但**无人调用** | `BagModel.cs:224-237` |
| 演示场景里靠 `BagPreview`（MonoBehaviour）在 `Start` 里手动 new 三个对象 | `BagPreview.cs:41-46` |
| 假数据只存在于 `BagPreview.CreateModel()` | `BagPreview.cs:56-82` |

**结论：数据和控制器已经写好了，缺的是"装配 + 类型/地址对齐"。** 工作量的大头不在写新逻辑，而在删掉重复的那一半、把装配点挪进 UI 生命周期。

---

## 2. 目标形态

```
MainHallUI.OnBagClick
      │  UIManager.OpenFullScreenUI<BagView>()        ← 导航归 UIManager
      ▼
UICacheManager（Addressables 地址由 [UIAddress] 决定）
      ▼
BagView (UIBase)  ── OnOpen ──► new BagController(...)   ← 组合根在 view 内
      │  ▲  C# event（本地）        │
      │  └─────────────────────────┘
      ▼                             ▼
BagDetailView（页内子面板）      BagModel
                                    ├ IPlayerAssetReadModel ← PlayerAssetStore
                                    └ IItemCatalog          ← ConfigManager

PlayerAssetController（Applications）
      │  网络响应 → Store.Apply*  → EventBus.Publish(PlayerAssetChangedEvent)
      ▼
EventBus ──► 所有关心资产的页面（背包 / 角色 / 大厅金币 / 红点）
```

纪律：

1. `UIManager` **不认识** Controller / Model，只认识 `UIBase`。
2. View 只上抛事件，不调用 `UIManager` 做业务决策（只允许 `GoBack` 这类纯导航）。
3. Controller 不 `using UnityEngine`，可脱离引擎单测。
4. 全局事件**只从 Applications 层发布**，UI 层只订阅。

---

## 3. 关键决策

### D1. 组合根放哪？
- **选定：`BagView.OnOpen` 里创建 Controller，`OnClose` 里 Dispose。**
- 理由：`UIManager` 保持"纯调度"，无需为每个界面注册工厂；`OnOpen/OnClose` 是框架已经保证成对调用的钩子（`UIBase.cs:100-138`），生命周期天然对齐；`UIBase.Close()` 末尾的 `EventBus.UnsubscribeAll(this)` 额外兜底。
- 备选（以后再说）：`UIManager` 持一个 `Type → Func<UIBase, IDisposable>` 的 Binder。等迁移到第 3 个界面再抽，避免现在为一个背包过度设计。
- 注意：`_isPermanent=0`，关闭即销毁，所以每次打开重建 Controller 是廉价且正确的。

### D2. 资源 key 与类型名解耦
- **选定：新增 `[UIAddress("BagUI")]` 特性，`UICacheManager` 优先取特性值，否则回落 `Type.Name`。**
- 理由：现在"类名即热更资源地址"，任何一次改名都要重建 Addressables 目录/热更清单。改成特性后，类名随便改，地址稳定。
- 顺带解决当前错位：`BagUI` 空壳删除（或用 `BagView` 改名 `BagUI`，**保留 .meta 里的 guid**，prefab 引用不断）。

### D3. 详情呈现：页内面板 or 弹窗
- **选定：详情用页内 `DetailHost`（已挂在背包 prefab 里，数据换 `model.GetDetail(itemId)`）；合成确认用 `UIManager.ShowMessageBox`。**
- 理由：页内详情不涉及弹窗栈/遮罩/生命周期交叉，先把它跑通成本最低；确认框本来就有通用实现（`UIManager.cs:561`）。
- `ItemDetailPopup`（Addressables 已配、带图标与合成按钮）暂时保留但**不接入**，将来"图鉴/商店"可以复用；若要接，按 P2 的规则改造它的自导航。

### D4. 事件分层
- **界面内（view ↔ controller）：C# `event`。** 单线程、强类型、随控件生命周期自动失效。
- **跨界面：`EventBus`**，但只发"事实"，不发数据本体：
  ```csharp
  public enum PlayerAssetChangeKind { Snapshot, Synthesis, Gacha, Gold }
  public sealed class PlayerAssetChangedEvent {
      public long Revision;                        // 单调递增，用于去重/补洞
      public PlayerAssetChangeKind Kind;
      public IReadOnlyList<int> ChangedItemIds;    // 只给"哪些变了"，值从 Store 拉
  }
  ```
- **红点不做逐条事件**，它是 `(数据, 已读水位)` 的纯函数，由 `RedDotService` 计算并只广播"某个 scope 的红点状态变了"。
- **服务器推送**要带补洞：收到 `revision > local + 1` 时不要增量应用，直接 `RequestSnapshot()`。这条比"发个事件"重要得多。

---

## 4. 分阶段计划

### P0 接上电（0.5–1 天）
- [ ] `UIAddressAttribute` + `UICacheManager` 解析（3 行）。
- [ ] 删除空壳 `BagUI.cs`；`BagView` 改名 `BagUI`（保 guid）或反之，二选一，全工程只留一个页面类。
- [ ] `MainHallUI.OnBagClick` 指向真实页面类型。
- [ ] 组合根从 `BagPreview` 迁到 `BagView.OnOpen/OnClose`，用 `BagControllerFactory.CreateDefault()`。
- [ ] `BagPreview` 标 `[Obsolete]` 或直接停用（测试场景临时保留一个"用假数据"的重载）。

**验收**：大厅 → 背包 → 返回 → 再进，列表数据来自 `PlayerAssetStore`；Console 无 NRE；连续开关 10 次 EventBus 订阅数不增长。

### P1 视图状态齐全（1 天）
- [ ] 渲染 `BagLoadState`：Loading / Empty / Failed / Stale（空态文案、错误文案 + 重试 → Controller → `RequestSnapshot`）。
- [ ] `DetailHost` 数据接 `model.GetDetail()`（名称/描述/数量/可否使用）。
- [ ] 分类按钮映射 `ItemType`（删掉 demo 的 `BagCategory` 副本），排序统一到 `CollectionSortField`。
- [ ] 顶部数量/容量文本。

**验收**：未登录、加载中、空背包、加载失败四种状态都能显示且不崩。

### P2 导航归位（0.5–1 天）
- [ ] 返回按钮 → Controller → `UIManager.GoBack()`。
- [ ] 合成 → `ShowMessageBox` 确认 → `IPlayerAssetCommands.RequestSynthesis` → 成功/失败 Toast。
- [ ] 任何页面不再自己 `SetActive` 顶层页面、不再自己在 `OnCloseClicked` 里 `GoBack()`（`ItemDetailPopup.cs:100` 这类要改）。

**验收**：所有页面进/出都能从 `UIManager` 的日志里看到；无 UI 绕过导航栈。

### P3 事件收敛 + 红点（1–2 天）
- [ ] 在 `PlayerAssetController` 的 `Store.Apply*` 之后统一发布 `PlayerAssetChangedEvent`。
- [ ] `BagController` 改为订阅统一事件（保留 `SynthesisCompleted` 这种需要载荷的），用 revision 去重。
- [ ] 红点：`RedDotService` + 已读水位（按账号持久化）+ 背包/大厅入口消费。
- [ ] 服务器主动推送协议 + revision 补洞（若服务端暂时只在响应里带数据，这一步只留接口）。

**验收**：大厅里抽卡后背包未打开也有红点；打开背包红点清除；重复事件不重复重建列表。

### P4 复制与护栏（持续）
- [ ] `CharacterUI` 按同一模板迁移（它现在最像 Smart View：`CharacterUI.cs:124-172` 在视图里查存储、排序、Instantiate）。
- [ ] 加 asmdef：`Presentation` / `Applications` / `Infrastructure` / `Data`，禁止反向引用（目前全工程只有 Photon 和 Hotfix 有 asmdef，分层全靠自觉）。
- [ ] EditMode 测试：`BagModel` 排序/边界/合成前置条件；`BagController` 用 fake `IPlayerAssetReadModel` 测"收到事件 → 状态 → 渲染调用"。

---

## 5. 事件方案的补充意见

1. **同意你的判断**：界面内部用本地事件，跨界面才上 EventBus。再补一条方向纪律：view 只上抛、不下调，controller 只下调（Render），避免双向回调成环。
2. **"服务端变更 → 广播 → 所有页面刷新"是对的，但要加三件事**：
   - 载荷只带 `revision + kind + 变更的 id`，不带数据本体（避免同一份数据多条来源、避免 payload 过大）；
   - 订阅方幂等：`if (evt.Revision <= _lastSeen) return;`；
   - 顺序与补洞：`EventBus` 没有顺序保证，`revision` 是唯一可信的时序依据。
3. **红点不要做在背包里**。红点规则属于 Application 层（"有可合成碎片""新角色"），UI 只消费 `RedDotService` 的结果；否则每个界面都会长出一份判断，且无法测试。
4. **EventBus 现有实现的三个坑**（`EventBus.cs`）：
   - `Publish` 吞异常（`:50-54`）——订阅方刷新失败会静默，建议 Editor 下 `throw`；
   - 静态字典 + 无锁，`Publish` 过程中订阅/退订可能改集合；
   - 只能按对象批量退订 → **Controller 订阅时必须传 view（或一个明确 owner）**，别传 `null`（`:22` 直接 return，静默丢订阅）。
5. **当前没有真正的"服务器推送"**，只有响应式更新（`PlayerAssetController` 在响应处理里 `Publish`）。要做推送需要新协议 + 重连后的 revision 对齐，别把它当成免费的。

---

## 6. 风险清单

| 风险 | 影响 | 处置 |
| --- | --- | --- |
| Addressables 地址改名 | 热更清单失效、包体需重打 | P0 用 `[UIAddress]` 固定地址，此后类名与地址解耦 |
| 两套同名类型（`Presentation.UI.BagModel` vs `newtest.BagModel`） | 改错文件、编译器不报错 | P0 只保留一套；`BagPreview` 停止使用 |
| Controller 订阅 owner 传错 | 关闭后仍在刷新（对已销毁 view 调 Render） | owner 传 view；`Render` 前判 `IsOpened` |
| 详情面板与弹窗并存 | 两套详情逻辑各自腐化 | 现在就定 D3，`ItemDetailPopup` 明确"未接入" |
| 没有 asmdef | 分层只是目录约定，随时被绕过 | P4 补，或在 code review 用依赖规则检查 |
| 无测试 | 每次改排序/合成规则都靠手点 | P1 起补 `BagModel` 纯逻辑测试（它没有 UnityEngine 依赖，成本极低） |

---

## 7. 待你拍板

1. `BagView` 是否改名 `BagUI`（符合项目"页面 = *UI"的命名惯例）？——我倾向改，保 guid 不动 prefab。
2. 详情用页内 `DetailHost` 还是弹窗 `ItemDetailPopup`？——我倾向页内，弹窗留给确认类交互。
3. 红点的"已读水位"存哪：本地 `PlayerPrefs` 还是服务器字段？——先本地，服务器有了再迁。
