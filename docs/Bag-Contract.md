# 背包契约（v1，定版）

> 定版日期：2026-12-01
> 范围：背包列表页——服务器下发"我有哪些物品、各有几个"，客户端用物品表补齐名称/图标/分类/品质，页面渲染列表、分类页签、排序。
> 不在本版范围：详情面板、合成、图标异步加载、服务器推送、写操作（因此没有 `revision`）。

---

## 1. 消息

帧格式沿用 `Infrastructure.Network`：`[ushort msgId][int32 bodyLen] + body`，小端。

| ID | 名称 | 方向 |
| --- | --- | --- |
| 510 | BagSnapshotReq | 客户端 → 服务端 |
| 511 | BagSnapshotResp | 服务端 → 客户端 |

消息号落在 **500–599**（`MessageDefine.cs` 目前只登记到 400–499 的战斗区间，需补一条"物品/背包"区间注释）。常量写在客户端背包模块的 `BagProtocol.cs`，服务端照抄。

这两条消息与现有 501/502（玩家资产整体快照：金币 + 物品 + 角色）并存，只承担背包列表。服务端实现时复用 `GetSnapshot` / `GetInventory` 的查询与校验，不新建表；背包读请求不需要 `request_id` 幂等（现有幂等表只服务加金币/抽卡）。

### 510 请求

```text
int64 requestId      // 客户端本地自增，服务端原样回填
```

### 511 响应

```text
int64 requestId      // 必须与请求一致；不一致客户端直接丢弃
int32 result         // 0 成功 / 1 请求非法 / 2 未登录 / 3 读库失败 / 4 内部错误
int64 gold           // 金币；与物品同属"玩家持有"，第一次对接时一起下发
int32 itemCount      // 0 <= itemCount <= 4096
itemCount × {
    int32 itemId     // > 0，且在整条响应内不重复
    int64 quantity   // > 0
}
```

### 结果码

沿用服务端 `PlayerAssetErrorCode`（`GameServer/Network/PlayerAssetProtocol.cs:7-23`），背包只用到其中这几个：

| code | 服务器枚举 | 含义 | 客户端表现 |
| --- | --- | --- | --- |
| 0 | `None` | 成功 | 渲染列表（可能为空） |
| 1 | `InvalidRequest` | 请求格式非法 | 日志报错，列表保持空 |
| 2 | `NotAuthenticated` | 未登录 / 会话失效 | 日志报错，列表保持空 |
| 3 | `AssetLoadFailed` | 读取或校验失败（读库异常、物品配置缺失/禁用） | 日志报错，列表保持空 |
| 4 | `InternalError` | 服务端内部错误 | 日志报错，列表保持空 |

其余码（5–13）属于合成/抽卡，背包不产生也不处理。

服务端实现约定（已与客户端对齐）：

- 请求体长度不等于 8 字节时返回 `InvalidRequest`，响应里的 `requestId` 填 **0**。
- 失败响应同样使用 511 布局，`gold` 与 `itemCount` 固定为 **0**。
- 物品条数超过 4096 时不截断，直接返回 `AssetLoadFailed(3)`。

---

## 2. 物品表

数据文件：`Assets/GameData/Configs/ItemConfig.json`（JSON 数组），**不改数据格式**。

背包只读以下字段：

| 字段 | 类型 | 规则 |
| --- | --- | --- |
| `Id` | int32 | 主键，与协议 `itemId` 同一套 id 空间 |
| `ItemType` | int32 | 1 角色碎片 / 2 消耗品 / 3 材料 |
| `ItemName` | string | 非空 |
| `Description` | string | 详情用，列表不读 |
| `IconAddress` | string | Addressables 地址，列表格子按它异步加载图标 |
| `Rarity` | string | `"C"` / `"B"` / `"A"` / `"S"`，由序列化器转成枚举 |

背包**不读**的旧字段：`DisplayOrder`、`Enabled`。它们保留在文件里不影响解析。

### 品质（Rarity）约定

- JSON 保持字母，代码里用枚举 `CharacterRarity`：`C = 0`、`B = 1`、`A = 2`、`S = 3`。
- **字符串 → 数字由序列化器完成**，代码里不写映射表（与老背包一致：`SerializeHelper.FromJson` + `StringEnumConverter`）。
- **1–5 星级本版不使用**。将来要按 1–5 显示时，用 `(int)Rarity + 2` 派生（C→2 … S→5），不要改 JSON。
- 角色碎片星级与角色 C/B/A/S 是同一维度；角色自身的养成星级不在这张表里。
- **只有碎片有角色对应关系**；消耗品/材料不参与"碎片稀有度 == 角色稀有度"这条服务端交叉校验（那条规则只作用于 `CharacterCollectionConfig.ShardItemId` 指向的物品）。

### 分类页签与 ItemType 对齐

`BagCategory` 枚举值直接改成与 `ItemType` 同值，去掉映射：

```csharp
public enum BagCategory { All = 0, CharacterShard = 1, Consumable = 2, Material = 3 }
```

> ⚠️ 改枚举值后，`rect_bag_screen.prefab` 里四个 `BagCategoryButton` 的 `category` 序列化值含义会变，必须在 Inspector 里重新选择一遍，否则页签会点错。

---

## 3. ViewState（Model → View）

```csharp
public sealed class BagViewState
{
    public IReadOnlyList<BagItemViewData> Items;  // 已按当前筛选/排序处理好
    public BagCategory Filter;                    // 当前页签
    public BagSort Sort;                          // Id / Name / Count / Quality
    public bool Ascending;
}

public sealed class BagItemViewData
{
    public int ItemId;
    public string Name;
    public long Count;       // 与协议 int64 一致，不做降位
    public int Quality;      // 0–3，直接取 CharacterRarity 的枚举值
    public BagCategory Category;
    public string IconAddress; // 来自物品表，供格子加载图标
}
```

- View 只负责渲染，不做筛选、排序、join。
- ViewState 里不含 Unity 类型、不含领域对象（`BagItem` 留在 Model 内部）。
- 本版不设 `LoadState`、不设 `ErrorCode`、不设 `Revision`；空背包用 `Items.Count == 0` 判断。

---

## 4. 组装与边界规则

| 规则 | 处理 |
| --- | --- |
| 服务器 `itemId` 在物品表里查不到 | 契约假定两端配置一致（同一人维护），不作为要处理的场景；实现上仍避免空引用，显示空名并打 Warning |
| `quantity <= 0` | 不显示（服务端 DB 约束保证不会出现，防御用） |
| `Filter == All` | 不过滤 |
| 过滤后 0 条 | 显示空列表（不是错误） |
| `Sort` 平局 | 按 `ItemId` 升序 |
| 请求未响应 | 页面保持空列表；不做 loading 态（本版明确不做） |

排序字段与显示：

| Sort | 依据 | 顶部文案 |
| --- | --- | --- |
| `Id` | ItemId 升/降 | "ID" |
| `Name` | `StringComparer.Ordinal` | "名字" |
| `Count` | Count | "数量" |
| `Quality` | `Quality`（0–3 枚举序） | "品质" |

> 排序依据是 `Quality`（来自 `Rarity` 枚举序），不是 1–5 星级；枚举与文案沿用 `Quality`/“品质”，不引入 `Star` 这个词。

---

## 5. 黄金字节（两端单测共用）

### 510 请求：requestId = 1

```
msgId   : FE 01        (510)
bodyLen : 08 00 00 00
body    : 01 00 00 00 00 00 00 00
```

### 511 响应：requestId=1，result=0，金币 1000，两条物品（1001×3、2000001×15）

```
msgId   : FF 01        (511)
bodyLen : 30 00 00 00  (48 字节)
body    :
  01 00 00 00 00 00 00 00      requestId = 1
  00 00 00 00                  result = 0
  E8 03 00 00 00 00 00 00      gold = 1000
  02 00 00 00                  itemCount = 2
  E9 03 00 00                  itemId = 1001
  03 00 00 00 00 00 00 00      quantity = 3
  81 84 1E 00                  itemId = 2000001
  0F 00 00 00 00 00 00 00      quantity = 15
```

客户端单测：`Parse(上述 body)` 得到两条数据；`BuildRequest(1)` 得到上面 8 字节。
服务端单测：解析同一段 body，回填同一段响应。

---

## 6. 变更记录

| 日期 | 变更 |
| --- | --- |
| 2026-12-01 | 定版 v1。去掉 `revision`、`LoadState`、`ErrorCode`；物品表沿用 `Rarity` 字母与枚举；排序用 `Quality`（0–3）；结果码改用服务端 `PlayerAssetErrorCode`；新增独立 510/511 背包消息。 |
