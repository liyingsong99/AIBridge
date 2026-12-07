using System;
using System.Collections;
using System.IO;
using System.Linq;
using AIBridge.Editor.ScriptExecution;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AIBridge.Editor.Tests
{
    public class ScriptExecutionServiceTests
    {
        private string _root;
        private string _oldDirectory;
        private bool _oldMigrated;
        private bool _oldEnabled;
        private bool _oldAccepted;
        private bool _hadLegacyDirectory;
        private string _legacyDirectory;

        [SetUp]
        public void SetUp()
        {
            Assert.That(ScriptExecutionService.IsBusy, Is.False, "Tests require an idle script executor.");
            _root = Path.Combine(Path.GetTempPath(), "aibridge_service_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            var settings = AIBridgeProjectSettings.Instance;
            _oldDirectory = settings.ScriptDirectory;
            _oldMigrated = settings.LegacyScriptDirectoryMigrated;
            _oldEnabled = settings.EnableCodeExecution;
            _oldAccepted = settings.CodeExecutionRiskAccepted;
            _hadLegacyDirectory = EditorPrefs.HasKey(AIBridgeProjectSettings.LegacyScriptDirectoryKey);
            _legacyDirectory = EditorPrefs.GetString(AIBridgeProjectSettings.LegacyScriptDirectoryKey);
            settings.EnableCodeExecution = true;
            settings.CodeExecutionRiskAccepted = true;
        }

        [TearDown]
        public void TearDown()
        {
            ScriptExecutionService.StopOrCancel();
            var state = ScriptExecutionService.CodeScriptState;
            if (!string.IsNullOrEmpty(state.RequestId) && state.ScriptPath != null && state.ScriptPath.StartsWith(_root))
            {
                var resultPath = Path.Combine(AIBridge.BridgeDirectory, "results", state.RequestId + ".json");
                if (File.Exists(resultPath)) File.Delete(resultPath);
                var request = ScriptFileUtility.BuildCodeExecuteRequest(state.ScriptPath, 0);
                File.Delete(request.@params["file"].ToString());
            }

            var settings = AIBridgeProjectSettings.Instance;
            settings.ScriptDirectory = _oldDirectory;
            settings.LegacyScriptDirectoryMigrated = _oldMigrated;
            settings.EnableCodeExecution = _oldEnabled;
            settings.CodeExecutionRiskAccepted = _oldAccepted;
            settings.SaveSettings();
            if (_hadLegacyDirectory) EditorPrefs.SetString(AIBridgeProjectSettings.LegacyScriptDirectoryKey, _legacyDirectory);
            else EditorPrefs.DeleteKey(AIBridgeProjectSettings.LegacyScriptDirectoryKey);
            Directory.Delete(_root, true);
        }

        [Test]
        public void DirectoryCache_UpdatesOnPropertySaveAndReload()
        {
            var settings = AIBridgeProjectSettings.Instance;
            settings.LegacyScriptDirectoryMigrated = true;
            settings.ScriptDirectory = _root;
            Assert.That(AIBridgeProjectSettings.GetScriptDirectoryCached(), Is.EqualTo(_root));
            settings.ScriptDirectory = _root + "/changed";
            Assert.That(AIBridgeProjectSettings.GetScriptDirectoryCached(), Is.EqualTo(settings.ScriptDirectory));
            settings.SaveSettings();
            AIBridgeProjectSettings.LoadOrCreate();
            Assert.That(AIBridgeProjectSettings.GetScriptDirectoryCached(), Is.EqualTo(_root + "/changed"));
        }

        [Test]
        public void DirectoryCache_MigratesLegacyPreferenceWithoutSettingsWindow()
        {
            var settings = AIBridgeProjectSettings.Instance;
            settings.LegacyScriptDirectoryMigrated = false;
            EditorPrefs.SetString(AIBridgeProjectSettings.LegacyScriptDirectoryKey, _root);
            AIBridgeProjectSettings.InvalidateScriptDirectoryCache();
            Assert.That(AIBridgeProjectSettings.GetScriptDirectoryCached(), Is.EqualTo(_root));
            Assert.That(settings.LegacyScriptDirectoryMigrated, Is.True);
            Assert.That(EditorPrefs.HasKey(AIBridgeProjectSettings.LegacyScriptDirectoryKey), Is.False);
        }

        [Test]
        public void InspectorFilter_OnlyAcceptsSingleMainScriptInConfiguredDirectory()
        {
            var assetRoot = "Assets/AIBridgeInspectorTest_" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(assetRoot + "/nested");
            File.WriteAllText(assetRoot + "/nested/script.txt", "log hello");
            File.WriteAllText(assetRoot + "/nested/script.csx", "return 1;");
            AssetDatabase.Refresh();
            var sceneObject = new GameObject("Inspector filter test");
            try
            {
                AIBridgeProjectSettings.Instance.LegacyScriptDirectoryMigrated = true;
                AIBridgeProjectSettings.Instance.ScriptDirectory = assetRoot;
                var batch = AssetDatabase.LoadMainAssetAtPath(assetRoot + "/nested/script.txt");
                var code = AssetDatabase.LoadMainAssetAtPath(assetRoot + "/nested/script.csx");
                Assert.That(ScriptAssetInspectorHeader.TryGetScriptEntry(new[] { batch }, out var entry), Is.True);
                Assert.That(entry.Kind, Is.EqualTo(ScriptFileKind.Batch));
                Assert.That(ScriptAssetInspectorHeader.TryGetScriptEntry(new[] { code }, out entry), Is.True);
                Assert.That(entry.Kind, Is.EqualTo(ScriptFileKind.CSharp));
                Assert.That(ScriptAssetInspectorHeader.TryGetScriptEntry(new[] { batch, code }, out _), Is.False);
                Assert.That(ScriptAssetInspectorHeader.TryGetScriptEntry(new Object[] { sceneObject }, out _), Is.False);
                Assert.That(ScriptAssetInspectorHeader.TryGetScriptEntry(new[] { AssetDatabase.LoadMainAssetAtPath(assetRoot) }, out _), Is.False);
                Assert.That(ScriptAssetInspectorHeader.TryGetScriptEntry(null, out _), Is.False);
                AIBridgeProjectSettings.Instance.ScriptDirectory = assetRoot + "2";
                Assert.That(ScriptAssetInspectorHeader.TryGetScriptEntry(new[] { batch }, out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(sceneObject);
                AssetDatabase.DeleteAsset(assetRoot);
            }
        }

        [UnityTest]
        public IEnumerator BatchExecution_PauseKeepsBusyAndStopReleasesState()
        {
            var batch = CreateScript("batch.txt", "delay 1000\nlog completed");
            ScriptExecutionService.Execute(batch);
            Assert.That(ScriptExecutionService.IsBusy, Is.True);
            Assert.That(ScriptExecutionService.IsCurrentScript(batch.Path), Is.True);
            ScriptExecutor.Pause();
            Assert.That(ScriptExecutionService.IsBusy, Is.True);
            ScriptExecutionService.Execute(CreateScript("other.txt", "log other"));
            Assert.That(ScriptExecutor.CurrentState.ScriptPath, Is.EqualTo(batch.Path));
            ScriptExecutionService.StopOrCancel();
            Assert.That(ScriptExecutionService.IsBusy, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BatchExecution_StopsWhileDelayIsPending()
        {
            var batch = CreateScript("pending.txt", "delay 5000\nlog after-delay");
            ScriptExecutionService.Execute(batch);
            var deadline = EditorApplication.timeSinceStartup + 2;
            var state = ScriptExecutor.CurrentState;
            while (!state.Logs.Any(log => log.Contains("[Delay]")) && EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(state.Logs.Any(log => log.Contains("[Delay]")), Is.True);
            Assert.That(state.CurrentLine, Is.Zero);
            yield return null;
            yield return null;
            Assert.That(state.Logs.Count(log => log.Contains("执行命令: delay")), Is.EqualTo(1));
            ScriptExecutionService.StopOrCancel();
            Assert.That(ScriptExecutionService.IsBusy, Is.False);
            yield return null;
            Assert.That(state.Logs.Any(log => log.Contains("after-delay")), Is.False);
        }

        [UnityTest]
        public IEnumerator BatchExecution_CompletesAndPublishesLogs()
        {
            ScriptExecutionService.Execute(CreateScript("complete.txt", "log service-batch-completed"));
            var deadline = EditorApplication.timeSinceStartup + 5;
            while (ScriptExecutionService.IsBatchActive && EditorApplication.timeSinceStartup < deadline) yield return null;
            Assert.That(ScriptExecutionService.IsBusy, Is.False);
            Assert.That(ScriptExecutor.CurrentState.Status, Is.EqualTo(ExecutionStatus.Completed));
            Assert.That(ScriptExecutor.CurrentState.Logs.Any(log => log.Contains("service-batch-completed")), Is.True);
        }

        [Test]
        public void CodeExecution_ReturnsSynchronousResult()
        {
            ScriptExecutionService.Execute(CreateScript("sync.csx", "return 42;"));
            Assert.That(ScriptExecutionService.IsBusy, Is.False);
            Assert.That(ScriptExecutionService.CodeScriptState.LastResult.success, Is.True);
            StringAssert.Contains("returnValue: 42", ScriptFileUtility.FormatCodeResult(ScriptExecutionService.CodeScriptState.LastResult));
        }

        [UnityTest]
        public IEnumerator CodeExecution_CompletesAndNotifiesWithoutSettingsWindow()
        {
            Assert.That(Resources.FindObjectsOfTypeAll<AIBridgeSettingsWindow>().Any(), Is.False,
                "Run this integration test with Settings closed.");
            var completionNotified = false;
            Action changed = () =>
            {
                if (!ScriptExecutionService.IsCodeRunning)
                {
                    completionNotified = true;
                }
            };
            ScriptExecutionService.StateChanged += changed;
            try
            {
                ScriptExecutionService.Execute(CreateScript("async.csx", "await System.Threading.Tasks.Task.Delay(200); return 42;"));
                Assert.That(ScriptExecutionService.IsCodeRunning, Is.True, ScriptFileUtility.FormatCodeResult(ScriptExecutionService.CodeScriptState.LastResult));
                var deadline = EditorApplication.timeSinceStartup + 15;
                while (!completionNotified && EditorApplication.timeSinceStartup < deadline)
                {
                    yield return null;
                }
                Assert.That(ScriptExecutionService.IsCodeRunning, Is.False);
                Assert.That(ScriptExecutionService.CodeScriptState.LastResult.success, Is.True);
                StringAssert.Contains("returnValue: 42", ScriptFileUtility.FormatCodeResult(ScriptExecutionService.CodeScriptState.LastResult));
                Assert.That(completionNotified, Is.True, "The editor did not publish the completion notification.");
                Assert.That(ScriptExecutionService.IsBusy, Is.False);
            }
            finally
            {
                ScriptExecutionService.StateChanged -= changed;
            }
        }

        [UnityTest]
        public IEnumerator CodeExecution_RejectsSecondScriptAndSupportsCancellation()
        {
            var script = CreateScript("cancel.csx", "await System.Threading.Tasks.Task.Delay(500); return 1;");
            ScriptExecutionService.Execute(script);
            Assert.That(ScriptExecutionService.IsCodeRunning, Is.True, ScriptFileUtility.FormatCodeResult(ScriptExecutionService.CodeScriptState.LastResult));
            var requestId = ScriptExecutionService.CodeScriptState.RequestId;
            ScriptExecutionService.Execute(CreateScript("ignored.csx", "return 2;"));
            Assert.That(ScriptExecutionService.CodeScriptState.RequestId, Is.EqualTo(requestId));
            ScriptExecutionService.StopOrCancel();
            Assert.That(ScriptExecutionService.IsBusy, Is.False);
            Assert.That(ScriptExecutionService.CodeScriptState.IsRunning, Is.False);
            Assert.That(ScriptExecutionService.CodeScriptState.Message, Does.Contain("canceled").Or.Contain("取消"));
            // 等待取消前已开始的用户任务自然结束，避免干扰下一个测试。
            var deadline = EditorApplication.timeSinceStartup + 0.7;
            while (EditorApplication.timeSinceStartup < deadline) yield return null;
        }

        [Test]
        public void CodeExecution_RespectsDisabledSettingAndShowsImmediateFailure()
        {
            AIBridgeProjectSettings.Instance.EnableCodeExecution = false;
            ScriptExecutionService.Execute(CreateScript("disabled.csx", "return 42;"));
            Assert.That(ScriptExecutionService.IsCodeRunning, Is.False);
            Assert.That(ScriptExecutionService.CodeScriptState.LastResult.success, Is.False);
            StringAssert.Contains("disabled", ScriptExecutionService.CodeScriptState.LastResult.error);
        }

        private ScriptFileEntry CreateScript(string name, string content)
        {
            var path = Path.Combine(_root, name);
            File.WriteAllText(path, content);
            return new ScriptFileEntry(path, ScriptFileUtility.IsCSharpScriptPath(path) ? ScriptFileKind.CSharp : ScriptFileKind.Batch);
        }
    }
}
