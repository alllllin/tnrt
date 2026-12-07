# 裂空之境 · 纯 UI Prefab 资源包

当前包只提供已经拼装好的 Unity 原生 UI。页面的文字、图片、图标、数值和静态列表展示均已保留，不需要运行代码才能看到界面。
没有 RiftUIElement、RiftUIDemo、RiftUIToggle，也不包含导航、读取数据、抽卡、升级、筛选或聊天等业务代码。按钮和其他控件的业务事件列表为空。

验证环境：Unity 2022.3.62f3、UGUI、TextMeshPro 3.0.7。

## 使用

1. 在 Package Manager 确认已安装 Unity UI（UGUI）和 TextMeshPro。
2. 使用 **Assets → Import Package → Custom Package** 导入 `RiftUI-Native.unitypackage`。
3. 直接使用 `Assets/RiftUI/Generated/Pages/` 中的页面 Prefab，放入自己的 Canvas / UI 框架。
4. 文字、字体、图片、滚动区域、滑条、开关和输入框的内部引用已经绑定。你只需要为自己的代码绑定对应控件。

包内不附带自定义 C# 脚本。编辑器生成器保留在网页项目的 `unity/Editor/`，不会导入到游戏工程。
如果之前导入过旧版，同路径的资源会更新，但 Unity 导入包不会自动删除旧文件。旧版 `Assets/RiftUI/Runtime/`、旧演示场景和旧名称的 Prefab 可以移除；先保留你自行修改过的资源。

## 页面

```text
Assets/RiftUI/Generated/
  Pages/
    rect_lobby_screen.prefab
    rect_bag_screen.prefab
    rect_role_screen.prefab
    rect_friend_screen.prefab
    rect_gacha_screen.prefab
    rect_settings_screen.prefab
  Components/
    btn_item.prefab                物品条目模板
    btn_category.prefab            分类条目模板
    btn_character.prefab           角色条目模板
    btn_friend.prefab              好友条目模板
    rect_confirm_dialog.prefab     完整确认弹窗
    img_item_frame*.prefab         稀有度边框
    img_item_background*.prefab    物品卡底板
    img_*_background.prefab        复用面板底板
  canvas_ui_root.prefab            静态总览容器，可选使用
  RiftUIPreview.unity              静态预览场景
  UIFont.asset                    中文动态 SDF 字体
```

各页面独立使用，不依赖总览根节点或任何控制器。
静态预览场景默认显示大厅；查看其他页面时，在 `canvas_ui_root/rect_stage` 下关闭大厅并勾选对应页面。点击导航不会切页，这是留给你现有框架的行为。
设置页面四个面板都保留，默认显示声音页；在 Hierarchy 切换 `rect_pane_sound`、`rect_pane_screen`、`rect_pane_language`、`rect_pane_other` 的勾选即可查看。
弹窗作为独立 Prefab 保存，可以直接挂到你的弹窗层。

## 命名

统一使用 **组件类型_实际功能**，使用小写英文与下划线，不附加哈希：

| 前缀 | 对象 |
|---|---|
| `rect_` | RectTransform 容器、布局节点 |
| `img_` | Image |
| `txt_` | TextMeshProUGUI |
| `btn_` | Button |
| `scroll_` | ScrollRect |
| `scrollbar_` | Scrollbar |
| `slider_` | Slider |
| `toggle_` | Toggle |
| `input_` | TMP_InputField |
| `canvas_` | Canvas 根节点 |

例如 `btn_nav_bag`、`txt_item_name`、`img_item_frame`、`slider_volume_master`、`rect_content`。
重复展示条目使用数据键区分；同级同功能装饰在必要时添加序号，避免重名。
可在 Hierarchy 按功能名称或 `t:Image` / `t:Button` 搜索。点击 Image 的 Source Image 字段可定位已经绑定的素材。

## 复用与展示内容

可复用条目、边框和部分面板是独立 Prefab。页面里的展示条目以嵌套 Prefab 实例引用它们，并保留当前文字、图片、数量等静态覆盖值。
例如背包保留了当前 17 件物品的静态展示，但不会读取或创建游戏道具；运行时可以清理这些展示实例，然后用 `btn_item.prefab` 和你的列表控制器填充。
分类、好友和角色条目同样提供独立模板，不需要为每个数据对象分别制作一份模板。
这些内容只是 Inspector 中序列化的展示状态，不是运行时生成逻辑。

所有控件只使用 Unity 原生组件。Slider、ScrollRect、TMP_InputField 的内部结构和引用已配置。Toggle 使用原生 checked graphic 与预合成开/关贴图，不依赖自定义皮肤脚本。页面跳转、滑条百分比文案更新以及所有游戏行为由你的框架接管。

## 尺寸与视觉

设计尺寸为 1920×1080。页面本身不含 Canvas，父容器建议使用居中的 1920×1080 设计区域，Canvas Scaler 使用 Scale With Screen Size。
包内可选总览 Canvas 使用 Expand，其他屏幕比例完整显示设计区域并留边。

文字是原生 TMP；背景、渐变、遮罩与部分装饰烘焙为透明 Sprite。与网页系统字体存在字宽、字重差异。固定布局装饰按当前显示尺寸制作，运行时改变控件尺寸时应按项目需要改为九宫格或其他适配方式。
中文字体源文件和许可证位于 `Fonts/`。

## 重新生成（仅用于网页项目开发）

网页项目保留编辑器生成工具，交付资源包不包含工具代码。
修改网页后，使用 Node.js + Chrome + Playwright + sharp 导出：

```bash
npm install --prefix tools/.unity-export-deps playwright sharp
NODE_PATH="$PWD/tools/.unity-export-deps/node_modules" node tools/export_unity.mjs
```

复制 `unity/Editor/`、`unity/Fonts/`、`unity/GeneratedSprites/` 和 `unity/ui-prefab-spec.json` 到一个 Unity 工程的 `Assets/RiftUI/`，执行 **工具 → 裂空之境 → 一键生成原生 UI**。
生成器只在编辑器中创建、命名和保存资源，不添加任何自定义运行时组件。
重复生成会覆盖生成资源。需要长期手动修改时，请复制页面或建立 Prefab Variant，并放在自己的目录中。

验证截图和报告位于网页项目 `unity/Validation/`；不随资源包导入到游戏工程。
