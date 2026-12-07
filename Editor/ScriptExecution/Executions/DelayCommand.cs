using UnityEditor;

namespace AIBridge.Editor.ScriptExecution.Commands
{
    /// <summary>
    /// 延迟命令
    /// 格式: delay [milliseconds]
    /// </summary>
    public class DelayCommand : IScriptCommand
    {
        public string Type => "delay";

        private readonly int _milliseconds;
        private double? _endTime;

        public DelayCommand(int milliseconds)
        {
            _milliseconds = milliseconds;
        }

        public ScriptCommandResult Execute(ScriptExecutionContext context)
        {
            if (_milliseconds < -1)
            {
                return ScriptCommandResult.Fail($"无效的延迟时间: {_milliseconds}");
            }

            if (!_endTime.HasValue)
            {
                // 由执行器在后续编辑器帧继续检查，等待期间仍可处理停止操作。
                _endTime = _milliseconds == -1
                    ? double.PositiveInfinity
                    : EditorApplication.timeSinceStartup + _milliseconds / 1000.0;
                context.Log($"[Delay] 等待 {_milliseconds}ms...");
            }

            if (EditorApplication.timeSinceStartup < _endTime.Value)
            {
                return ScriptCommandResult.Wait();
            }

            _endTime = null;
            context.Log("[Delay] 等待完成");
            return ScriptCommandResult.Ok($"延迟 {_milliseconds}ms 完成");
        }
    }
}
