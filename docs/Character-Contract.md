# 角色契约（v1）

> 范围：角色列表页——服务器下发"我拥有哪些角色"，客户端用角色配置补齐名字/图标/星级/故事。
> 不在本版范围：等级与经验（o10、o12）、立绘（o11）、升阶（o13）、技能与属性。

---

## 1. 消息

帧格式沿用 `Infrastructure.Network`：`[ushort msgId][int32 bodyLen] + body`，小端。

| ID | 名称 | 方向 |
| --- | --- | --- |
| 512 | CharacterSnapshotReq | 客户端 → 服务端 |
| 513 | CharacterSnapshotResp | 服务端 → 客户端 |

与 510/511（背包快照）独立，互不影响。

### 512 请求

```text
int64 requestId      // 客户端本地自增，服务端原样回填
```

### 513 响应

```text
int64 requestId      // 必须与请求一致；不一致客户端直接丢弃
int32 result         // 0 成功 / 1 请求非法 / 2 未登录 / 3 读库失败 / 4 内部错误
int32 count          // 0 <= count <= 1024
count × {
    int32 characterId   // > 0，且在整条响应内不重复
}
```

只发 id：名字、图标、星级（`Rarity`）、故事（`Description`）都由客户端查 `CharacterCollectionConfig` 得到。

### 结果码

沿用服务端 `PlayerAssetErrorCode`，与背包一致：

| code | 服务器枚举 | 含义 |
| --- | --- | --- |
| 0 | `None` | 成功 |
| 1 | `InvalidRequest` | 请求格式非法 |
| 2 | `NotAuthenticated` | 未登录 / 会话失效 |
| 3 | `AssetLoadFailed` | 读取或校验失败 |
| 4 | `InternalError` | 服务端内部错误 |

服务端实现约定：

- 请求体长度不等于 8 字节时返回 `InvalidRequest`，响应里的 `requestId` 填 **0**
- 失败响应同样使用 513 布局，`count` 固定为 **0**
- 角色条数超过 1024 时不截断，直接返回 `AssetLoadFailed(3)`
- 角色按 `character_id` 升序下发（数据库 `ORDER BY character_id`）

---

## 2. 角色配置

数据文件：`Assets/GameData/Configs/CharacterCollectionConfig.json`

背包只读以下字段：

| 字段 | 类型 | 规则 |
| --- | --- | --- |
| `Id` | int32 | 主键，与协议 `characterId` 同一套 id 空间 |
| `CharacterName` | string | 列表与详情的名字 |
| `Description` | string | 详情里的"故事" |
| `IconAddress` | string | Addressables 地址，列表卡与详情共用 |
| `Rarity` | string | `"C"/"B"/"A"/"S"`，映射成星数：C=1、B=2、A=2、S=3 |
| `Enabled` | bool | false 不显示 |

本版不读：`ShardItemId`、`SynthesizeRequired`、`DisplayOrder`。

---

## 3. 视图数据（Model → View）

```csharp
public sealed class CharacterViewData
{
    public int CharacterId;
    public string Name;
    public string IconAddress;
    public int StarCount;     // 1–3，由 Rarity 推出
    public bool IsSelected;
}

public sealed class CharacterDetailViewData
{
    public string Name;
    public string LevelText;  // 本版固定 "Lv.1"
    public int StarCount;
    public string Story;      // 配置的 Description
}
```

- 列表按 `Id` 升序
- 默认选中第一个；没有角色时列表与详情全空

---

## 4. 黄金字节（两端单测共用）

### 512 请求：requestId = 1

```
msgId   : 00 02        (512)
bodyLen : 08 00 00 00
body    : 01 00 00 00 00 00 00 00
```

### 513 响应：requestId=1，result=0，两个角色（id 1、2）

```
msgId   : 01 02        (513)
bodyLen : 18 00 00 00  (24 字节)
body    :
  01 00 00 00 00 00 00 00      requestId = 1
  00 00 00 00                  result = 0
  02 00 00 00                  count = 2
  01 00 00 00                  characterId = 1
  02 00 00 00                  characterId = 2
```

---

## 5. 变更记录

| 日期 | 变更 |
| --- | --- |
| 2026-12-06 | 定版 v1：512/513，只发已解锁角色 id。 |
