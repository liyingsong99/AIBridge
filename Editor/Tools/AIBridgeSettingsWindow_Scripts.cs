using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using AIBridge.Editor.ScriptExecution;

namespace AIBridge.Editor
{
    public partial class AIBridgeSettingsWindow
    {
        // ==================== 脚本执行页签 ====================
        
        private string _scriptDirectory = AIBridgeProjectSettings.DefaultScriptDirectory;
        private List<ScriptFileEntry> _scriptFiles = new List<ScriptFileEntry>();
        private int _selectedScriptIndex = -1;
        private Vector2 _scriptLogScrollPosition;
        private Vector2 _codeScriptResultScrollPosition;
        private CodeScriptExecutionViewState _codeScriptState => ScriptExecutionService.CodeScriptState;

        private void DrawScriptsTab()
        {
            EditorGUILayout.LabelField(AIBridgeEditorText.T("Script Execution", "脚本执行管理"), EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            // 脚本目录设置
            DrawScriptDirectorySettings();
            EditorGUILayout.Space(10);

            // 脚本列表
            DrawScriptList();
            EditorGUILayout.Space(10);

            // 执行控制
            DrawExecutionControls();
            EditorGUILayout.Space(10);

            // 执行状态和日志
            DrawExecutionStatus();
        }

        private void DrawScriptDirectorySettings()
        {
            EditorGUILayout.LabelField(AIBridgeEditorText.T("Script Directory", "脚本目录"), EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            var directory = EditorGUILayout.DelayedTextField(AIBridgeEditorText.T("Directory Path", "目录路径"), _scriptDirectory);
            if (EditorGUI.EndChangeCheck())
            {
                SetScriptDirectory(directory);
            }
            
            if (GUILayout.Button(AIBridgeEditorText.T("Browse", "浏览"), GUILayout.Width(60)))
            {
                var path = EditorUtility.OpenFolderPanel(AIBridgeEditorText.T("Select Script Directory", "选择脚本目录"), "Assets", "");
                if (!string.IsNullOrEmpty(path))
                {
                    var directoryPath = ScriptFileUtility.IsPathUnderDirectory(path, Application.dataPath)
                        || string.Equals(path, Application.dataPath, ScriptFileUtility.PathComparison)
                        ? "Assets" + path.Substring(Application.dataPath.Length) : path;
                    SetScriptDirectory(directoryPath);
                }
            }
            
            if (GUILayout.Button(AIBridgeEditorText.T("Refresh", "刷新"), GUILayout.Width(60)))
            {
                RefreshScriptList();
            }
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button(AIBridgeEditorText.T("Create Default Directory and Example Script", "创建默认目录和示例脚本")))
            {
                CreateDefaultScriptDirectory();
            }
        }

        private void DrawScriptList()
        {
            EditorGUILayout.LabelField(AIBridgeEditorText.T("Available Scripts", "可用脚本"), EditorStyles.boldLabel);

            if (_scriptFiles.Count == 0)
            {
                EditorGUILayout.HelpBox(AIBridgeEditorText.T("No script files found. Refresh or create an example script.", "未找到脚本文件。请刷新或创建示例脚本。"), MessageType.Info);
                return;
            }

            EditorGUILayout.BeginVertical(GUI.skin.box);
            for (int i = 0; i < _scriptFiles.Count; i++)
            {
                var entry = _scriptFiles[i];
                var scriptPath = entry.Path;
                var scriptName = Path.GetFileName(scriptPath);
                
                EditorGUILayout.BeginHorizontal();
                
                // 选择按钮
                var isSelected = _selectedScriptIndex == i;
                if (GUILayout.Toggle(isSelected, "", GUILayout.Width(20)) && !isSelected)
                {
                    _selectedScriptIndex = i;
                }
                
                EditorGUILayout.LabelField(entry.Kind == ScriptFileKind.CSharp ? "C#" : "Batch", GUILayout.Width(48));
                EditorGUILayout.LabelField(scriptName);
                
                // 执行按钮
                using (new EditorGUI.DisabledScope(ScriptExecutionService.IsBusy || EditorApplication.isCompiling || EditorApplication.isUpdating))
                {
                    if (GUILayout.Button(AIBridgeEditorText.T("Run", "执行"), GUILayout.Width(60)))
                    {
                        ScriptExecutionService.Execute(entry);
                    }
                }
                
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawExecutionControls()
        {
            EditorGUILayout.LabelField(AIBridgeEditorText.T("Execution Controls", "执行控制"), EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            
            GUI.enabled = !ScriptExecutionService.IsBusy && !EditorApplication.isCompiling && !EditorApplication.isUpdating;
            if (GUILayout.Button(AIBridgeEditorText.T("Run Selected Script", "执行选中脚本")))
            {
                if (_selectedScriptIndex >= 0 && _selectedScriptIndex < _scriptFiles.Count)
                {
                    ScriptExecutionService.Execute(_scriptFiles[_selectedScriptIndex]);
                }
                else
                {
                    EditorUtility.DisplayDialog(
                        AIBridgeEditorText.T("Notice", "提示"),
                        AIBridgeEditorText.T("Select a script first.", "请先选择一个脚本"),
                        AIBridgeEditorText.T("OK", "确定"));
                }
            }
            GUI.enabled = true;

            GUI.enabled = ScriptExecutionService.IsBatchActive;
            if (GUILayout.Button(AIBridgeEditorText.T("Pause", "暂停")))
            {
                ScriptExecution.ScriptExecutor.Pause();
            }
            
            if (GUILayout.Button(AIBridgeEditorText.T("Resume", "恢复")))
            {
                ScriptExecution.ScriptExecutor.Resume();
            }
            
            if (GUILayout.Button(AIBridgeEditorText.T("Stop", "停止")))
            {
                ScriptExecution.ScriptExecutor.Stop();
            }
            GUI.enabled = true;

            GUI.enabled = _codeScriptState != null && _codeScriptState.IsRunning;
            if (GUILayout.Button(AIBridgeEditorText.T("Cancel Code Waiting", "取消代码等待")))
            {
                ScriptExecutionService.StopOrCancel();
            }
            GUI.enabled = true;
            
            EditorGUILayout.EndHorizontal();
        }

        private void DrawExecutionStatus()
        {
            EditorGUILayout.LabelField(AIBridgeEditorText.T("Execution Status", "执行状态"), EditorStyles.boldLabel);
            
            var state = ScriptExecution.ScriptExecutor.CurrentState;
            
            EditorGUILayout.BeginVertical(GUI.skin.box);
            
            EditorGUILayout.LabelField(AIBridgeEditorText.T("Status", "状态"), state.Status.ToString());
            
            if (!string.IsNullOrEmpty(state.ScriptPath))
            {
                EditorGUILayout.LabelField(AIBridgeEditorText.T("Current Script", "当前脚本"), Path.GetFileName(state.ScriptPath));
                EditorGUILayout.LabelField(AIBridgeEditorText.T("Progress", "执行进度"), AIBridgeEditorText.T($"Line {state.CurrentLine + 1}", $"{state.CurrentLine + 1} 行"));
            }
            
            if (!string.IsNullOrEmpty(state.StartTime))
            {
                EditorGUILayout.LabelField(AIBridgeEditorText.T("Start Time", "开始时间"), state.StartTime);
            }
            
            if (!string.IsNullOrEmpty(state.ErrorMessage))
            {
                EditorGUILayout.HelpBox(AIBridgeEditorText.T($"Error: {state.ErrorMessage}", $"错误: {state.ErrorMessage}"), MessageType.Error);
            }
            
            EditorGUILayout.EndVertical();
            
            // 日志输出
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField(AIBridgeEditorText.T("Execution Logs", "执行日志"), EditorStyles.boldLabel);
            
            _scriptLogScrollPosition = EditorGUILayout.BeginScrollView(_scriptLogScrollPosition, GUI.skin.box, GUILayout.Height(150));
            
            if (state.Logs != null && state.Logs.Count > 0)
            {
                foreach (var log in state.Logs)
                {
                    EditorGUILayout.LabelField(log, EditorStyles.wordWrappedLabel);
                }
            }
            else
            {
                EditorGUILayout.LabelField(AIBridgeEditorText.T("No logs", "暂无日志"), EditorStyles.centeredGreyMiniLabel);
            }
            
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField(AIBridgeEditorText.T("C# Script Result", "C# 脚本结果"), EditorStyles.boldLabel);

            EditorGUILayout.BeginVertical(GUI.skin.box);
            if (_codeScriptState != null && !string.IsNullOrEmpty(_codeScriptState.ScriptPath))
            {
                EditorGUILayout.LabelField(AIBridgeEditorText.T("Current Script", "当前脚本"), Path.GetFileName(_codeScriptState.ScriptPath));
                EditorGUILayout.LabelField(AIBridgeEditorText.T("Status", "状态"), _codeScriptState.IsRunning ? AIBridgeEditorText.T("Running", "执行中") : AIBridgeEditorText.T("Idle", "空闲"));
            }

            if (_codeScriptState == null || (string.IsNullOrEmpty(_codeScriptState.Message) && _codeScriptState.LastResult == null))
            {
                EditorGUILayout.LabelField(AIBridgeEditorText.T("No C# script result", "暂无 C# 脚本结果"), EditorStyles.centeredGreyMiniLabel);
            }
            else
            {
                _codeScriptResultScrollPosition = EditorGUILayout.BeginScrollView(_codeScriptResultScrollPosition, GUILayout.Height(150));
                if (!string.IsNullOrEmpty(_codeScriptState.Message))
                {
                    EditorGUILayout.LabelField(_codeScriptState.Message, EditorStyles.wordWrappedLabel);
                }

                if (_codeScriptState.LastResult != null)
                {
                    EditorGUILayout.LabelField(ScriptFileUtility.FormatCodeResult(_codeScriptState.LastResult), EditorStyles.wordWrappedLabel);
                }

                EditorGUILayout.EndScrollView();
            }

            EditorGUILayout.EndVertical();
        }

        private void RefreshScriptList()
        {
            _scriptFiles.Clear();
            
            // 加载保存的目录
            if (_scriptDirectoryOption == null)
            {
                _scriptDirectoryOption = new EditorOption<string>(AIBridgeProjectSettings.LegacyScriptDirectoryKey, AIBridgeProjectSettings.DefaultScriptDirectory, ReadScriptDirectory, WriteScriptDirectory);
            }
            _scriptDirectory = AIBridgeProjectSettings.GetScriptDirectoryCached();
            
            _scriptFiles.AddRange(ScriptFileUtility.FindScripts(_scriptDirectory));
            if (_selectedScriptIndex >= _scriptFiles.Count)
            {
                _selectedScriptIndex = _scriptFiles.Count - 1;
            }
            
            Debug.Log(AIBridgeEditorText.T($"[AIBridge] Found {_scriptFiles.Count} script file(s)", $"[AIBridge] 找到 {_scriptFiles.Count} 个脚本文件"));
        }

        private void SetScriptDirectory(string directory)
        {
            _scriptDirectoryOption.Value = directory;
            _scriptDirectory = AIBridgeProjectSettings.GetScriptDirectoryCached();
            RefreshScriptList();
        }

        private void CreateDefaultScriptDirectory()
        {
            var directory = AIBridgeProjectSettings.DefaultScriptDirectory;
            
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                Debug.Log(AIBridgeEditorText.T($"[AIBridge] Created script directory: {directory}", $"[AIBridge] 创建脚本目录: {directory}"));
            }
            
            // 创建示例脚本
            var exampleScriptPath = Path.Combine(directory, "example.txt");
            if (!File.Exists(exampleScriptPath))
            {
                var exampleContent = AIBridgeProjectSettings.Instance.EditorLanguage == AIBridgeEditorLanguage.SimplifiedChinese
                    ? @"# AIBridge 脚本示例
# 这是一个简单的示例脚本，演示基本命令用法

# 输出日志
log ""开始执行示例脚本""

# 延迟 1 秒
delay 1000

# 调用 AIBridge CLI 命令（示例：获取场景层级）
# call scene get_hierarchy --depth 2

# 调用 AIBridge CLI 命令（示例：编译 Unity）
# call compile unity

# 执行编辑器菜单项（示例：刷新资源）
# menu Assets/Refresh

log ""示例脚本执行完成""
"
                    : @"# AIBridge script example
# This simple example demonstrates basic command usage.

# Output a log
log ""Start running example script""

# Delay for 1 second
delay 1000

# Call an AIBridge CLI command (example: get scene hierarchy)
# call scene get_hierarchy --depth 2

# Call an AIBridge CLI command (example: compile Unity)
# call compile unity

# Execute an editor menu item (example: refresh assets)
# menu Assets/Refresh

log ""Example script completed""
";
                File.WriteAllText(exampleScriptPath, exampleContent);
                Debug.Log(AIBridgeEditorText.T($"[AIBridge] Created example script: {exampleScriptPath}", $"[AIBridge] 创建示例脚本: {exampleScriptPath}"));
            }

            var codeExamplePath = Path.Combine(directory, "example.csx");
            if (!File.Exists(codeExamplePath))
            {
                var codeExampleContent = AIBridgeProjectSettings.Instance.EditorLanguage == AIBridgeEditorLanguage.SimplifiedChinese
                    ? @"// AIBridge C# 脚本示例
// 文件模式适合复杂的一次性 Editor API 任务。
Debug.Log(""AIBridge C# script started"");
return new Dictionary<string, object>
{
    { ""message"", ""C# script completed"" },
    { ""selection"", Selection.activeObject != null ? Selection.activeObject.name : ""<none>"" }
};
"
                    : @"// AIBridge C# script example
// File mode is useful for complex one-off Editor API tasks.
Debug.Log(""AIBridge C# script started"");
return new Dictionary<string, object>
{
    { ""message"", ""C# script completed"" },
    { ""selection"", Selection.activeObject != null ? Selection.activeObject.name : ""<none>"" }
};
";
                File.WriteAllText(codeExamplePath, codeExampleContent);
                Debug.Log(AIBridgeEditorText.T($"[AIBridge] Created C# example script: {codeExamplePath}", $"[AIBridge] 创建 C# 示例脚本: {codeExamplePath}"));
            }
            
            _scriptDirectory = directory;
            _scriptDirectoryOption.Value = _scriptDirectory;
            
            RefreshScriptList();
            AssetDatabase.Refresh();
            
            EditorUtility.DisplayDialog(
                AIBridgeEditorText.T("Success", "成功"),
                AIBridgeEditorText.T($"Created script directory and example script:\n{directory}", $"已创建脚本目录和示例脚本:\n{directory}"),
                AIBridgeEditorText.T("OK", "确定"));
        }

        private static string ReadScriptDirectory(string key, string defaultValue)
        {
            return AIBridgeProjectSettings.GetScriptDirectoryCached();
        }

        private static void WriteScriptDirectory(string key, string value)
        {
            var settings = AIBridgeProjectSettings.Instance;
            var newValue = string.IsNullOrEmpty(value) ? AIBridgeProjectSettings.DefaultScriptDirectory : value;
            if (settings.ScriptDirectory == newValue)
            {
                return;
            }

            settings.ScriptDirectory = newValue;
            settings.SaveSettings();
        }
    }
}
