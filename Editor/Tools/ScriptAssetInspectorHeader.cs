using AIBridge.Editor.ScriptExecution;
using UnityEditor;
using UnityEngine;

namespace AIBridge.Editor
{
    [InitializeOnLoad]
    internal static class ScriptAssetInspectorHeader
    {
        static ScriptAssetInspectorHeader()
        {
            UnityEditor.Editor.finishedDefaultHeaderGUI -= OnPostHeaderGUI;
            UnityEditor.Editor.finishedDefaultHeaderGUI += OnPostHeaderGUI;
        }

        internal static bool TryGetScriptEntry(Object[] targets, out ScriptFileEntry entry)
        {
            entry = null;
            if (targets == null || targets.Length != 1 || targets[0] == null
                || !EditorUtility.IsPersistent(targets[0]) || !AssetDatabase.IsMainAsset(targets[0]))
            {
                return false;
            }

            return ScriptFileUtility.TryResolveScriptEntry(AssetDatabase.GetAssetPath(targets[0]),
                AIBridgeProjectSettings.GetScriptDirectoryCached(), out entry);
        }

        private static void OnPostHeaderGUI(UnityEditor.Editor editor)
        {
            // 混合类型多选可能被 Unity 拆成多个单目标 Editor，仍需过滤全局多选。
            if (Selection.objects.Length <= 1 && editor != null && TryGetScriptEntry(editor.targets, out var entry))
            {
                DrawScriptToolbar(entry);
            }
        }

        private static void DrawScriptToolbar(ScriptFileEntry entry)
        {
            var previousEnabled = GUI.enabled;
            // 原生资产 Header 可能禁用 GUI，工具栏单独恢复交互并确保退出时还原。
            GUI.enabled = true;
            try
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField(entry.Kind == ScriptFileKind.CSharp
                    ? AIBridgeEditorText.T("AIBridge C# Script", "AIBridge C# 脚本")
                    : AIBridgeEditorText.T("AIBridge Batch Script", "AIBridge 批处理脚本"), EditorStyles.miniBoldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (entry.Kind == ScriptFileKind.Batch)
                    {
                        using (new EditorGUI.DisabledScope(ScriptExecutionService.IsBusy))
                        {
                            if (GUILayout.Button(AIBridgeEditorText.T("Validate", "校验")))
                            {
                                ScriptExecutionService.ValidateBatchScript(entry.Path);
                            }
                        }
                    }

                    DrawExecutionButton(entry);
                }

                DrawStatus(entry);
            }
            finally
            {
                GUI.enabled = previousEnabled;
            }
        }

        private static void DrawExecutionButton(ScriptFileEntry entry)
        {
            if (ScriptExecutionService.IsCurrentScript(entry.Path))
            {
                var label = ScriptExecutionService.IsCodeRunning ? AIBridgeEditorText.T("Cancel Waiting", "取消等待")
                    : AIBridgeEditorText.T("Stop", "停止");
                if (GUILayout.Button(label))
                {
                    ScriptExecutionService.StopOrCancel();
                }

                return;
            }

            using (new EditorGUI.DisabledScope(ScriptExecutionService.IsBusy || EditorApplication.isCompiling || EditorApplication.isUpdating))
            {
                if (GUILayout.Button(AIBridgeEditorText.T("Run Script", "运行脚本")))
                {
                    ScriptExecutionService.Execute(entry);
                }
            }
        }

        private static void DrawStatus(ScriptFileEntry entry)
        {
            if (ScriptExecutionService.IsBusy)
            {
                var text = ScriptExecutionService.IsCurrentScript(entry.Path)
                    ? AIBridgeEditorText.T("Script active", "脚本执行中") : AIBridgeEditorText.T("Another script is active", "其他脚本执行中");
                EditorGUILayout.LabelField(text, EditorStyles.miniLabel);
            }
            else if (entry.Kind == ScriptFileKind.CSharp && ScriptExecutionService.CodeScriptState.ScriptPath == entry.Path)
            {
                var result = ScriptExecutionService.CodeScriptState.LastResult;
                if (result != null)
                {
                    var message = ScriptExecutionService.CodeScriptState.Message;
                    if (string.IsNullOrEmpty(message))
                    {
                        message = result.success ? AIBridgeEditorText.T("Completed", "已完成")
                            : AIBridgeEditorText.T("Failed (see Console)", "失败（查看 Console）");
                    }

                    EditorGUILayout.HelpBox(message, result.success ? MessageType.Info : MessageType.Warning);
                }
            }
        }
    }
}
