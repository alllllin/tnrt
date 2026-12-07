# 裂空之境 · UGUI 拼装包

`index.html`（HTML 演示）的 Unity 交付资源：**@2x 贴图 + 布局规格 JSON + 导入设置脚本**。
目标：把你的 UGUI 工程按本包拼装后，按键位/坐标/皮肤逐一还原演示界面，然后接入你自己的数据与逻辑。

---

## 1. 包结构

```
unity/
  Sprites/                 97 张 @2x PNG（89 张由 art/svg 渲出 + 8 张 AI 氛围图）
  ui-spec.json             布局规格：6 个屏幕 + 确认弹窗（由 js/spec-export.js 导出）
  sprites-manifest.json    贴图尺寸清单 + 九宫格切边对照表（设计像素）
  Editor/UISpecImporter.cs 素材导入设置脚本（拷进 Assets 后菜单一键执行）
  README.md                本文档
```

上游源文件（可随时改样式后重新导出）：

| 内容 | 位置 |
|---|---|
| 页面结构 / DOM 标注（data-ui） | `index.html` |
| 设计变量（颜色 / 字号 / 曲线） | `css/tokens.css` |
| 组件样式（按钮 / 面板 / 九宫格定义） | `css/components.css` |
| 各页面样式与动画关键帧 | `css/lobby.css` 等 |
| 页面逻辑（含布局参数） | `js/*.js` |
| 矢量源（Unity 贴图的源图形） | `art/svg/*.svg` |
| 布局导出器 | `js/spec-export.js` |
| 贴图转换脚本 | `tools/export_sprites.py` |

---

## 2. 设计基准（务必先对齐）

| 项目 | 值 |
|---|---|
| 参考分辨率 | **1920 × 1080** |
| Canvas Scaler | Scale With Screen Size，**Match = 1**（按高度适配） |
| 贴图倍率 | **@2x**（设计像素 ×2） |
| PPU | **200**（@2x ÷ 2 → `SetNativeSize` 后尺寸恰好等于设计尺寸） |
| 九宫格 border | **设计切边 ×2**（@2x 像素；对照表见 §5，导入脚本已内置） |
| 坐标 | 设计坐标：**左上角原点、y 向下**（与 CSS 一致） |

**坐标系换算**（ui-spec.json 的 `unity` 字段已替你算好）：

```
RectTransform.anchorMin = anchorMax = (0, 1)   // 锚点取左上
RectTransform.pivot     = (0, 1)
anchoredPosition = ( rect.x - parent.rect.x,  -(rect.y - parent.rect.y) )
sizeDelta        = ( rect.w, rect.h )
```

也就是说：每个节点都按"相对父节点左上角"摆放，父节点与子节点全部采用左上锚。
在 Match=1 的 Canvas 下这样能逐像素还原演示；等你接入真实内容后，再按需把某些节点的锚点改成中心/拉伸。

---

## 3. 快速开始

1. 新建或打开 Unity 工程（内置渲染管线 / URP 均可，UI 无差异）。
2. 拷贝资源：
   - `unity/Sprites/` → `Assets/UI/Sprites/`
   - `unity/Editor/UISpecImporter.cs` → `Assets/UI/Editor/UISpecImporter.cs`
3. 菜单执行 **工具 → 裂空之境 → 应用 UI 导入设置**：
   自动为全部 PNG 设置 Sprite(Single)、**PPU=200**、**FullRect**、**Border 九宫格**、
   无 Mipmap、不压缩、Clamp，并保存重导入。
4. 创建 Canvas：
   - Canvas 组件：`Render Mode = Screen Space - Overlay`
   - Canvas Scaler：`UI Scale Mode = Scale With Screen Size`，Reference Resolution `1920 × 1080`，`Match = 1`
5. 建一个空节点 `UIRoot`（铺满 Canvas），然后按 `ui-spec.json` 逐节点生成
   `GameObject + RectTransform + Image / Text(TMP) / Button / ScrollRect …`。
   §6 有一份可直接参考的最小 C# 构建器。
6. 字体：导入任意中文字体（推荐思源黑体 Source Han Sans SC / Noto Sans SC），
   用 **TextMeshPro Font Asset Creator** 生成 SDF 字体资源：
   Sampling Point Size ≈ 90，Padding = 9，Atlas 2048×2048（常用汉字可拆 2 张图集）。

---

## 4. ui-spec.json 字段说明

```jsonc
{
  "meta": {
    "design": [1920, 1080],
    "ppu": 200,
    "sprites": ["btn_gold", "panel_main", "..."]   // 本包中用到的全部贴图名
  },
  "screens": {
    "lobby": {   // 节点树，根即 LobbyScreen
      "name": "LobbyScreen",       // 对应 [data-ui] 名（Unity 物体名建议同名）
      "type": "Panel",             // Panel / Image / Text / Button / ScrollRect / InputField / Toggle / Slider
      "rect": { "x": 0, "y": 0, "w": 1920, "h": 1080 },   // 设计坐标，左上原点 y 向下
      "unity": { "anchorMin": [0,1], "anchorMax": [0,1], "pivot": [0,1],
                 "anchoredPosition": [0, 0], "sizeDelta": [1920, 1080] },
      "sprite": "panel_main",      // Image 皮肤（无则为 null，可能是纯布局容器）
      "slice": { "top": 34, "right": 34, "bottom": 34, "left": 34 },  // 九宫格切边（设计像素）
      "icon": "item_potion_hp",    // 节点内部第一个 <img>（按钮图标 / 卡片主图）
      "icons": [ { "sprite": "frame_r4", "x": 35.5, "y": 30, "w": 150, "h": 150 } ],  // 全部内部图片（相对本节点）
      "color": "#0F1E40CC",        // 背景色（若有）
      "radius": 14,                // 圆角（若有；有九宫格皮肤时优先用皮肤）
      "text": "继续",               // Text / Button 上的文字
      "fontSize": 20, "fontWeight": "700", "fontColor": "#E8F1FF",
      "align": "center", "lineHeight": 26, "letterSpacing": 2,
      "slider": { "track": "slider_track", "fill": "slider_fill", "knob": "slider_knob",
                  "trackSlice": { "top": 0, "right": 12, "bottom": 0, "left": 12 }, "value": 80 },
      "toggle": { "off": "toggle_off", "on": "toggle_on", "isOn": true },
      "children": [ /* 递归 */ ]
    }
  },
  "modals": { "confirm": { /* 确认弹窗示例（结构同物品详情 / 添加好友弹窗） */ } }
}
```

要点：
- **未标注的装饰元素不导出**，导出以 `[data-ui]` 为准；卡片类节点的内部小部件（图标/边框/星级）
  用 `icons` / `text` 给出关键信息，细排版建议参考 `js/bag.js`、`js/friend.js` 的模板字符串。
- 弹窗（`modals.confirm`）的根节点即 `modal-panel dialog`（`dialog_main` 九宫格皮肤），
  背景遮罩是半透明黑 `#050A18` 约 62% 透明度、全屏铺满，可自行加一个全屏 Image。
- 抽卡过场（十连翻牌等）为运行时特制效果，不在 spec 中；结构建议见 §7。

---

## 5. 九宫格对照表（设计像素；导入脚本会自动 ×2）

| sprite | 上 | 右 | 下 | 左 | 说明 |
|---|---:|---:|---:|---:|---|
| panel_main | 34 | 34 | 34 | 34 | 主面板玻璃底 |
| panel_sub | 26 | 26 | 26 | 26 | 次级面板 |
| panel_dark | 26 | 26 | 26 | 26 | 深色面板（列表底） |
| panel_card | 16 | 16 | 16 | 16 | 物品卡片 |
| dialog_main | 44 | 44 | 44 | 44 | 弹窗底板 |
| btn_primary | 18 | 18 | 18 | 18 | 主按钮（蓝） |
| btn_gold | 18 | 18 | 18 | 18 | 金色按钮 |
| btn_secondary | 16 | 16 | 16 | 16 | 次级按钮 |
| btn_danger | 16 | 16 | 16 | 16 | 危险按钮（红） |
| btn_icon | 16 | 16 | 16 | 16 | 圆形图标按钮底 |
| input_main | 12 | 12 | 12 | 12 | 输入框（input_focus 同值） |
| tab_off / tab_on | 14 | 14 | 14 | 14 | 页签 |
| chip_bg | 0 | 30 | 0 | 30 | 货币条（仅左右切） |
| toast_bg | 0 | 32 | 0 | 32 | 提示条（仅左右切） |
| slider_track / slider_fill | 0 | 12 | 0 | 12 | 滑杆轨道（仅左右切） |
| toggle_off / toggle_on | 0 | 25 | 0 | 25 | 开关（三格） |
| scroll_track / scroll_thumb | 7 | 0 | 7 | 0 | 滚动条（仅上下切） |

Unity: `Image.Type = Sliced` + `Fill Center = true`；卡片/按钮的图片务必勾选 **FullRect**（脚本已设）。

---

## 6. 最小 C# 构建器（读取 spec 生成界面骨架）

场景中挂一个空物体的脚本即可看到拼装效果（需安装 Newtonsoft Json 包：
Package Manager → Add package by name → `com.unity.nuget.newtonsoft-json`）。
把 `ui-spec.json` 放到 `Assets/Resources/` 下。

```csharp
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UISpecBuilder : MonoBehaviour
{
    public string screen = "lobby"; // lobby / bag / role / friend / gacha / settings

    void Start()
    {
        var json = Resources.Load<TextAsset>("ui-spec");
        var node = (JObject)JObject.Parse(json.text)["screens"][screen];
        Build(node, transform);
    }

    void Build(JObject n, Transform parent)
    {
        var go = new GameObject((string)n["name"], typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);

        var u = (JObject)n["unity"];
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        var size = (JArray)u["sizeDelta"];
        rt.sizeDelta = new Vector2((float)size[0], (float)size[1]);
        var pos = (JArray)u["anchoredPosition"];
        rt.anchoredPosition = new Vector2((float)pos[0], (float)pos[1]);

        string spriteName = (string)n["sprite"] ?? (string)n["icon"];
        if (spriteName != null)
        {
            var img = go.AddComponent<Image>();
            img.sprite = Resources.Load<Sprite>("Sprites/" + spriteName);
            img.type = n["slice"] != null ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
        }

        if (n["text"] != null)
        {
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = (string)n["text"];
            tmp.fontSize = (float)n["fontSize"];
            tmp.alignment = TextAlignmentOptions.Center;
        }

        if ((string)n["type"] == "Button")
            go.AddComponent<Button>().targetGraphic = go.GetComponent<Graphic>();

        foreach (var c in (JArray)n["children"]) Build((JObject)c, rt);
    }
}
```

> 这只是一个"把坐标摆对"的骨架生成器，按钮事件、列表复用、动效请按你的工程规范接。
> 中文 TMP 需要先创建 Font Asset 并在代码里指定（`tmp.font = myFontAsset`）。

---

## 7. 逐屏拼装要点与源码对照

| 屏 | data-ui 根 | 关键组件 | 对照源码 |
|---|---|---|---|
| 大厅 | LobbyScreen | 背景图 + 左右立绘 + 4 个斜排导航按钮 | `index.html` §大厅、`css/lobby.css` |
| 背包 | BagScreen | 左分类列表 / 排序下拉 / ScrollRect 网格 / 物品详情弹窗 | `js/bag.js`、`css/bag.css` |
| 角色 | RoleScreen | 左侧 ScrollRect 列表 / 右侧立绘 + 属性 + 技能 / 切换动画 | `js/role.js`、`css/role.css` |
| 好友 | FriendScreen | 列表(ScrollRect) / 详情卡 / 聊天 ScrollRect + 输入框 | `js/friend.js`、`css/friend.css` |
| 抽卡 | GachaScreen | Banner / 概率 / 保底进度 / 单抽十连按钮 / 全屏过场 | `js/gacha.js`、`css/gacha.css` |
| 设置 | SettingsScreen | 左 Tab / 音量 Slider×4 / 画质 Chips / 开关×3 / 语言单选 | `js/settings.js`、`css/settings.css` |

### 组件对应建议

- **列表 / 网格**：`ScrollRect + Viewport(RectMask2D) + Content`；
  滚动条用 `scroll_track` / `scroll_thumb` 贴图（竖向 7px 切边）。
- **按钮**：底图（btn_gold / btn_primary / btn_secondary / btn_danger）+ 子物体 Image（图标）
  ＋ 子物体 Text；spec 里按钮节点的 `icon` 即图标名。
- **物品卡片**：`panel_card` 皮肤 + `frame_r{3,4,5}` 稀有度边框（150×150 设计区）
  + 物品图标（`item_*`）+ 名字 + 星级（`icon_star`）+ 数量角标（`badge` 样式）。
- **角色卡 / 抽卡卡牌**：卡面 = 稀有度底色 + 立绘（`hero_*`，顶部对齐裁切）+ `frame_r5/4/3` 四角框。
- **弹窗**：全屏遮罩(黑 62%) + `dialog_main` 面板；进入动画 0.22s 缩放 0.92→1 + 淡入。

### 抽卡过场（程序化效果，按此复刻）

1. 全屏 `#050A18` 深空底 → 0.38s 淡入
2. 放射光芒（旋转的条纹圆盘，46s/圈）+ 3 圈扩散环 + 星点上浮
3. ≈1.4s 后白光爆（0.5s 衰减）→ 卡牌自中心逐个弹入（每张间隔 60ms 按距中心距离）
4. 自动逐张翻牌（rotateY 0→180°，0.58s，`cubic-bezier(.32,.82,.32,1)`，间隔 175ms）
5. 五星：金闪 + 屏幕震动 + 背景转金 + 「五星降临 · 名字」标题；四星：紫闪
6. 全部翻完 → 底部「本次获得」汇总 + 返回 / 再来一次；动画中任意点击 = 跳过

### UI 关键动效参数（供 Animator / DOTween 参考）

| 动效 | 时长 | 曲线 |
|---|---|---|
| 屏幕切换淡入 | 240ms | cubic-bezier(0.22, 0.9, 0.3, 1) |
| 面板上浮入场(spIn) | 320ms | 同上；位移 +14px → 0 |
| 气泡消息入场 | 220ms | 位移 +8px + 淡入 |
| 卡牌翻面 | 580ms | cubic-bezier(0.32, 0.82, 0.32, 1) |
| 弹窗出入 | 220ms | 缩放 0.92↔1 + 淡入淡出 |
| 提示条(toast) | 300ms | 上滑 + 淡入；3s 后自动消失 |

---

## 8. 重新导出（改了 HTML 之后）

```bash
# 1) 启动本地回传服务（把浏览器的导出结果写入 unity/ui-spec.json）
python3 tools/spec_server.py

# 2) 浏览器打开 index.html?spec=1（会自动导出并回传），或打开 index.html
#    然后在控制台执行 exportUISpec()

# 3) 重新渲染贴图（SVG → @2x PNG）
python3 tools/export_sprites.py
```

---

## 9. 已知简化与替代建议

| HTML 效果 | Unity 替代 |
|---|---|
| `box-shadow` 外发光 | 叠加 `glow_*` 贴图 / 后处理 Bloom（URP Volume） |
| 背景模糊 `backdrop-filter` | 场景相机模糊 + 半透明叠加（或跳过） |
| CSS 粒子（大厅光尘） | ParticleSystem（上浮、随机尺寸、3~6s 寿命） |
| 抽卡光芒条纹 | 旋转的放射贴图（可用 `glow_gold` 放大）或 Shader |
| 文本渐变 / 描边 | TMP 材质 Preset（Outline / Underlay） |

祝拼装顺利——所有贴图名、坐标、切边都能与 HTML 演示一一对应，如有对不上的地方，
以 `css/` 与 `js/` 内的数值为准（那才是"设计源文件"）。
