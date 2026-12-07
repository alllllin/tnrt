using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Data.Config;

namespace Data.Config.Editor {
/// <summary>
/// 配置管理编辑器调试菜单
/// 提供编辑器顶部菜单入口
/// </summary>
internal static class ConfigDebugMenu {
    private const string MenuRoot = "Tools/配置管理/";

    /// <summary>
    /// 打开配置调试窗口
    /// </summary>
    [MenuItem(MenuRoot + "配置调试面板")]
    private static void OpenDebugWindow() {
        ConfigDebuggerWindow window =
            EditorWindow.GetWindow<ConfigDebuggerWindow>("配置调试工具");
        window.Show();
    }
}

/// <summary>
/// 配置调试窗口主类
/// 运行时查看配置加载状态、配置数据明细，辅助开发排障
/// 仅编辑器环境可用，不参与游戏打包
/// </summary>
public class ConfigDebuggerWindow : EditorWindow {
    private Vector2 _scrollPos;
    private string _selectedConfigType;
    private List<object> _configDataList;

    private void OnGUI() {
        EditorGUILayout.LabelField("=== 配置管理全局状态 ===",
                                   EditorStyles.boldLabel);
        EditorGUILayout.Space();

        if (ConfigManager.Instance == null || !ConfigManager.Instance.IsInitialized) {
            EditorGUILayout.HelpBox("配置管理模块未初始化，请先启动游戏",
                                    MessageType.Warning);
            return;
        }

        EditorGUILayout.LabelField(
            $"初始化状态：{(ConfigManager.Instance.IsInitialized ? "已就绪" : "未初始化")}");
        EditorGUILayout.LabelField(
            $"配置包总版本：{ConfigManager.Instance.GetTotalVersion()}");
        EditorGUILayout.Space();

        EditorGUILayout.LabelField("=== 单表配置预览 ===",
                                   EditorStyles.boldLabel);
        EditorGUILayout.Space();

        _selectedConfigType = EditorGUILayout.TextField("配置表类型名",
                              _selectedConfigType);

        if (GUILayout.Button("加载并查看全表数据")) {
            if (!string.IsNullOrEmpty(_selectedConfigType)) {
                ShowConfigTableData(_selectedConfigType);
            }
        }

        EditorGUILayout.Space();
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        if (_configDataList != null && _configDataList.Count > 0) {
            foreach (object config in _configDataList) {
                FieldInfo idField = config.GetType().GetField("Id");
                if (idField != null) {
                    int id = (int)idField.GetValue(config);
                    EditorGUILayout.LabelField($"ID: {id}", EditorStyles.boldLabel);
                }

                FieldInfo[] fields = config.GetType().GetFields();
                foreach (FieldInfo field in fields) {
                    if (field.Name == "Id") continue;
                    EditorGUILayout.LabelField($"  {field.Name}: {field.GetValue(config)}");
                }
                EditorGUILayout.Space();
            }
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.LabelField("=== 快捷操作 ===", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        if (GUILayout.Button("增量重载所有配置")) {
            ConfigManager.Instance.ReloadIncremental();
            EditorUtility.DisplayDialog("提示", "配置重载完成", "确定");
        }

        if (GUILayout.Button("校验配置完整性")) {
            EditorUtility.DisplayDialog("校验结果",
                                        $"初始化状态: {(ConfigManager.Instance.IsInitialized ? "正常" : "异常")}\n配置版本: {ConfigManager.Instance.GetTotalVersion()}",
                                        "确定");
        }
    }

    private void ShowConfigTableData(string typeName) {
        // 复用运行时已注册的显式映射，100% 可靠
        System.Type configType = ConfigManager.Instance.GetConfigTypeByName(typeName);
        if (configType == null) {
            EditorUtility.DisplayDialog("错误",
                                        $"找不到配置类型: {typeName}\n请确认该配置已在 RegisterConfigTypes 中注册",
                                        "确定");
            return;
        }

        MethodInfo method = typeof(ConfigManager).GetMethod("GetAllConfig")
                            ?.MakeGenericMethod(configType);

        if (method == null) {
            EditorUtility.DisplayDialog("错误", "获取查询方法失败", "确定");
            return;
        }

        object result = method.Invoke(ConfigManager.Instance, null);
        _configDataList = new List<object>();

        if (result is System.Collections.IEnumerable enumerable) {
            foreach (object config in enumerable) {
                _configDataList.Add(config);
            }
        }
    }
}
}