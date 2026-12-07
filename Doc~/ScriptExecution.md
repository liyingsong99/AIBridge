# 脚本面板与 Inspector 快捷运行

在 `AIBridge/Settings > Scripts` 管理脚本，或在 Project 窗口选中脚本后直接从 Inspector 运行，适用于可信项目中的重复操作和一次性 Editor 任务。

## 目录与文件

- 默认目录为 `Assets/AIBridgeScripts`，包含所有子目录。
- `.txt` 按 Batch 语法执行；`.cs` / `.csx` 复用原生 `code execute`。C# 内容遵循该命令的脚本格式，普通 MonoBehaviour 类文件不因此成为可执行入口。推荐 `.csx`，避免将一次性脚本作为项目 C# 源文件编译。
- 在 Scripts 页签输入目录后按 Enter 或移出焦点保存，也可以浏览选择目录。配置按项目保存，修改后 Inspector 立即采用新目录；旧 EditorPrefs 配置会在首次读取时自动迁移。
- Scripts 页签支持项目外目录；Inspector 只作用于 Unity 已导入的主资产。

## Inspector 操作

选中配置目录内的单个脚本主资产后，原生 Inspector 头部下方会显示 AIBridge 工具栏，原有文本预览和脚本信息保持可用。

- **运行脚本**：Batch 先验证语法；C# 先复制到 `.aibridge/code/` 再执行，沿用代码执行开关和原生限制。
- **校验**：仅用于 Batch，显示语法校验结果。
- Batch 执行 `delay` 时，编辑器界面仍可操作，可以在等待期间点击「停止」。
- **停止 / 取消等待**：当前 Batch 可停止（包括暂停状态）；当前 C# 可取消 AIBridge 等待。取消等待不代表终止已启动的用户代码，也不撤销副作用。
- 活动脚本占用执行入口，其他脚本的运行按钮禁用；暂停 Batch 也保留占用，可从 Scripts 页签恢复或停止。

目录外文件、相似前缀目录、多选、文件夹、场景对象、子资产和不支持的格式不会显示工具栏。代码编译或资源导入期间不能启动新脚本。

## 状态与结果

Inspector 与 Scripts 页签共享执行状态。C# 异步结果由 Editor 后台轮询，即使 Settings 窗口关闭也会更新；完成、失败和同步结果输出到 Console。打开 Scripts 页签可查看 Batch 日志及 C# 结构化结果。

本入口沿用现有执行器的域重载行为，不新增 C# 脚本自动重放或跨重载恢复。脚本重编译后工具栏重新挂接，不重复绘制。底层 `code` / `batch` CLI 的完整参数仍以当前 CLI help 为准。
