using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace AIBridge.Editor.ScriptExecution
{
    [InitializeOnLoad]
    internal static class ScriptExecutionService
    {
        private const double PollIntervalSeconds = 0.2;
        private static double _nextPollTime;
        private static bool _isStarting;
        private static bool _repaintQueued;

        public static event Action StateChanged;
        public static CodeScriptExecutionViewState CodeScriptState { get; private set; } = new CodeScriptExecutionViewState();
        public static bool IsCodeRunning => CodeScriptState.IsRunning;
        public static bool IsBatchActive => ScriptExecutor.IsExecuting || ScriptExecutor.CurrentState.Status == ExecutionStatus.Paused;
        public static bool IsBusy => _isStarting || IsBatchActive || IsCodeRunning || CodeCommand.HasActiveCodeOperation;

        static ScriptExecutionService()
        {
            ScriptExecutor.OnStatusChanged += OnBatchStatusChanged;
            ScriptExecutor.OnLogUpdated += OnBatchLogUpdated;
            AssemblyReloadEvents.beforeAssemblyReload += DetachCallbacks;
            EditorApplication.quitting += DetachCallbacks;
        }

        public static void Execute(ScriptFileEntry entry)
        {
            if (entry == null || IsBusy || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            _isStarting = true;
            try
            {
                if (entry.Kind == ScriptFileKind.CSharp)
                {
                    ExecuteCodeScript(entry.Path);
                }
                else if (ValidateBatchScript(entry.Path, false))
                {
                    ScriptExecutor.Execute(entry.Path);
                    Debug.Log(AIBridgeEditorText.T($"[AIBridge] Started script: {entry.Path}", $"[AIBridge] 开始执行脚本: {entry.Path}"));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(AIBridgeEditorText.T($"[AIBridge] Script execution failed: {ex.Message}", $"[AIBridge] 脚本执行失败: {ex.Message}"));
            }
            finally
            {
                _isStarting = false;
                NotifyStateChanged();
            }
        }

        public static bool ValidateBatchScript(string scriptPath, bool showSuccess = true)
        {
            var error = ScriptParser.Validate(scriptPath);
            if (!string.IsNullOrEmpty(error) || showSuccess)
            {
                EditorUtility.DisplayDialog(
                    string.IsNullOrEmpty(error) ? AIBridgeEditorText.T("Validation Passed", "校验通过")
                        : AIBridgeEditorText.T("Script Validation Failed", "脚本验证失败"),
                    string.IsNullOrEmpty(error) ? AIBridgeEditorText.T("No syntax errors found.", "未发现脚本语法错误。") : error,
                    AIBridgeEditorText.T("OK", "确定"));
            }

            return string.IsNullOrEmpty(error);
        }

        public static bool IsCurrentScript(string scriptPath)
        {
            string currentPath = null;
            if (IsBatchActive)
            {
                currentPath = ScriptExecutor.CurrentState.ScriptPath;
            }
            else if (IsCodeRunning)
            {
                currentPath = CodeScriptState.ScriptPath;
            }
            return !string.IsNullOrEmpty(currentPath)
                   && string.Equals(Path.GetFullPath(currentPath), Path.GetFullPath(scriptPath), ScriptFileUtility.PathComparison);
        }

        public static void StopOrCancel()
        {
            if (IsBatchActive)
            {
                ScriptExecutor.Stop();
                return;
            }

            if (!IsCodeRunning)
            {
                return;
            }

            var result = new CodeCommand().Execute(ScriptFileUtility.BuildCodeCancelRequest(CodeScriptState.RequestId));
            CodeScriptState.LastResult = result;
            if (result != null && result.success)
            {
                // 取消仅释放原生执行器的等待状态，不代表已终止用户代码。
                CodeScriptState.IsRunning = false;
                CodeScriptState.Message = AIBridgeEditorText.T(
                    "C# script waiting canceled; user code may still finish.", "已取消 C# 脚本等待；用户代码仍可能继续执行。");
                EditorApplication.update -= PollCodeScriptExecution;
            }

            NotifyStateChanged();
        }

        private static void ExecuteCodeScript(string scriptPath)
        {
            var request = ScriptFileUtility.BuildCodeExecuteRequest(scriptPath, ScriptFileUtility.DefaultCodeTimeoutMs);
            var result = new CodeCommand().Execute(request);
            CodeScriptState = new CodeScriptExecutionViewState
            {
                RequestId = request.id,
                ScriptPath = Path.GetFullPath(scriptPath),
                IsRunning = result == null,
                LastResult = result,
                Message = result == null ? AIBridgeEditorText.T("C# script started asynchronously.", "C# 脚本已异步启动。") : null
            };

            if (IsCodeRunning)
            {
                _nextPollTime = 0;
                EditorApplication.update -= PollCodeScriptExecution;
                EditorApplication.update += PollCodeScriptExecution;
            }
            else
            {
                LogCodeResult();
            }
        }

        private static void PollCodeScriptExecution()
        {
            if (!IsCodeRunning)
            {
                EditorApplication.update -= PollCodeScriptExecution;
                return;
            }

            if (EditorApplication.timeSinceStartup < _nextPollTime)
            {
                return;
            }

            _nextPollTime = EditorApplication.timeSinceStartup + PollIntervalSeconds;
            try
            {
                var result = ScriptFileUtility.ReadCodeResultFile(CodeScriptState.RequestId);
                if (result == null)
                {
                    return;
                }

                CodeScriptState.LastResult = result;
                CodeScriptState.IsRunning = false;
                CodeScriptState.Message = result.success ? AIBridgeEditorText.T("C# script completed.", "C# 脚本执行完成。")
                    : AIBridgeEditorText.T("C# script failed or was canceled.", "C# 脚本执行失败或已取消。");
                LogCodeResult();
                EditorApplication.update -= PollCodeScriptExecution;
                NotifyStateChanged();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is FormatException)
            {
                // 文件可能尚未写完；保留运行状态以便重试，并允许按原请求取消等待。
                CodeScriptState.Message = AIBridgeEditorText.T($"Waiting for C# result: {ex.Message}", $"等待 C# 结果: {ex.Message}");
                NotifyStateChanged();
            }
        }

        private static void LogCodeResult()
        {
            var message = AIBridgeEditorText.T($"[AIBridge] C# script result: {CodeScriptState.ScriptPath}", $"[AIBridge] C# 脚本结果: {CodeScriptState.ScriptPath}")
                          + Environment.NewLine + ScriptFileUtility.FormatCodeResult(CodeScriptState.LastResult);
            if (CodeScriptState.LastResult != null && !CodeScriptState.LastResult.success)
            {
                Debug.LogWarning(message);
            }
            else
            {
                Debug.Log(message);
            }
        }

        private static void OnBatchStatusChanged(ExecutionStatus status) => NotifyStateChanged();
        private static void OnBatchLogUpdated(string message) => NotifyStateChanged();

        private static void NotifyStateChanged()
        {
            // 一行命令可能产生多条日志，合并到下一次编辑器更新统一重绘。
            if (_repaintQueued)
            {
                return;
            }

            _repaintQueued = true;
            EditorApplication.delayCall += FlushStateChanged;
        }

        private static void FlushStateChanged()
        {
            _repaintQueued = false;
            StateChanged?.Invoke();
            InternalEditorUtility.RepaintAllViews();
        }

        private static void DetachCallbacks()
        {
            EditorApplication.update -= PollCodeScriptExecution;
            EditorApplication.delayCall -= FlushStateChanged;
            ScriptExecutor.OnStatusChanged -= OnBatchStatusChanged;
            ScriptExecutor.OnLogUpdated -= OnBatchLogUpdated;
            AssemblyReloadEvents.beforeAssemblyReload -= DetachCallbacks;
            EditorApplication.quitting -= DetachCallbacks;
        }
    }
}
