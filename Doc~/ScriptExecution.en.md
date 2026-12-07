# Scripts panel and Inspector shortcuts

Manage scripts in `AIBridge/Settings > Scripts`, or select a script in the Project window and run it from the Inspector. These entry points support repeated operations and one-off Editor tasks in trusted projects.

## Directory and files

- The default directory is `Assets/AIBridgeScripts`, including subdirectories.
- `.txt` files use Batch syntax. `.cs` / `.csx` files use native `code execute` and must follow its script format; a regular MonoBehaviour class does not become an executable entry point. Prefer `.csx` to avoid compiling one-off snippets as project C# sources.
- Enter a directory in the Scripts tab and press Enter or leave the field to save, or browse for a directory. The project setting immediately updates the Inspector. Legacy EditorPrefs values migrate on first access.
- The Scripts tab also supports directories outside the project. Inspector shortcuts require imported Unity main assets.

## Inspector actions

Select one supported script main asset inside the configured directory to display the AIBridge toolbar below its native Inspector header. Existing text previews and script information remain available.

- **Run Script** validates Batch syntax before starting. C# sources are copied to `.aibridge/code/` and use the existing code execution setting and native restrictions.
- **Validate** displays syntax validation for Batch scripts.
- The Editor stays responsive during a Batch `delay`. You can click **Stop** while it waits.
- **Stop / Cancel Waiting** stops the current Batch script, including paused scripts, or cancels AIBridge waiting for the current C# script. Canceling waiting does not terminate user code that already started or roll back its side effects.
- An active script disables other script run buttons. A paused Batch script keeps its slot until resumed or stopped from the Scripts tab.

Files outside the directory, similar directory prefixes, multiple selections, folders, scene objects, sub-assets and unsupported formats do not display the toolbar. New scripts cannot start during compilation or asset import.

## State and results

The Inspector and Scripts tab share execution state. The Editor polls asynchronous C# results even while Settings is closed. Completed, failed and synchronous results are written to the Console. Open the Scripts tab for Batch logs and structured C# results.

This entry point preserves existing executor behavior across domain reloads; it adds no automatic replay or recovery of C# scripts across reloads. The toolbar reconnects after recompilation without duplicate drawing. Use current CLI help for full `code` / `batch` command parameters.
