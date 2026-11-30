# Eden Modding SDK

Offline Avalonia authoring tools for Eden skills, C# server plugins and Python client extensions.
The solution is at the repository root: **Eden.Modding.Tools.slnx**.

The desktop app uses the violet code-bracket icon from the coordinated Eden application family in its
executable, window and header. Editable SVG, 1024-pixel PNG and multi-size ICO assets are included in
`src/Eden.Modding.Tools/Assets/eden-sdk.*`. Original vector artwork is covered by the repository's MIT license;
canonical sources and export instructions are in
[Eden application icons](https://github.com/CJ-SPT/Eden/tree/main/assets/icons).

The desktop workspace uses the Eden Launcher's dark palette, cyan primary actions and space backdrop.
The backdrop is EVE Online artwork owned by CCP Games and its rights holders. Its source URL and
SHA-256 checksum are recorded in `src/Eden.Modding.Tools/Assets/sources.json`.

Icon automated validation (November 9, 2026): SVG/PNG/ICO exports, transparency, all nine ICO sizes and
copy equality passed; Windows extracted the embedded executable icon. Tool/solution restore, zero-warning
solution build (2.49 seconds) and formatting passed. The exact filter
`FullyQualifiedName=Eden.Modding.Tools.Tests.DesktopTests.MainWindowAndSkillEditorKeepDraftsAndExplainBonusModes`
passed (one case, 656-millisecond runner duration). The full suite was not run.

Icon live acceptance: Not performed; agent client testing is disabled.

Icon optional maintainer checks: inspect the rebuilt executable, taskbar and SDK header at your display scaling.

## Build and run

Install the pinned .NET SDK from `global.json` and Python 3 for the formatting width check.

```powershell
dotnet tool restore
dotnet restore
dotnet build --no-restore
dotnet test --no-build --filter 'FullyQualifiedName~Eden.Modding.Tools.Tests.ProjectTests|FullyQualifiedName~Eden.Modding.Tools.Tests.DesktopTests'
.\tools\Format.ps1 -Check
dotnet run --project src/Eden.Modding.Tools
```

The bundled `packages` feed contains the versioned Eden API and shared Gameplay rules. Builds do not reference
a sibling Eden checkout. Framework package sources are Eden's matching source revision; these preview packages
are distributed with the SDK rather than published to a public NuGet feed. The initial package source is
[Eden 81262480](https://github.com/CJ-SPT/Eden/commit/8126248076f0bd13847fb14fab4b39e40eab1d75).

## Create a mod

First export an original-catalog reference from Eden:

```powershell
dotnet run --project src/Eden.Server -- --export-modding-reference C:\Mods\reference.json
```

In the SDK, choose an empty project folder, select that reference, enter a mod identity such as `author.example`,
and choose Skills, C# server mod, Python client extension or Combined mod. The C# template generates `Mod.slnx`,
a .NET project, pinned API packages, an entry class, a namespaced `hello` command, configuration and instructions.
Open its solution in your normal editor; use the SDK to validate and build the `.edenmod` package.

The same workflow is available without a graphical session:

```powershell
dotnet run --project src/Eden.Modding.Tools.Cli -- new Combined author.example C:\Mods\Example C:\Mods\reference.json
dotnet run --project src/Eden.Modding.Tools.Cli -- validate C:\Mods\Example
dotnet run --project src/Eden.Modding.Tools.Cli -- build C:\Mods\Example
dotnet run --project src/Eden.Modding.Tools.Cli -- build C:\Mods\Example --debug
```

Build output is under the project's `artifacts` folder. Server compilation diagnostics include source file and line.
Release packages omit debug symbols; `--debug` includes them. SDK validation does not execute a mod's entry class.
Building C# projects runs their build instructions, so build projects you trust.

## Export client Python source

Install Python 3.11 or later and [uncompyle6](https://github.com/rocky/python-uncompyle6) in the interpreter the
SDK will use. The SDK uses `python` on Windows and `python3` elsewhere. Set `EDEN_PYTHON` to the interpreter
executable before launching the SDK to use a virtual environment or a different installation.

```powershell
python -m pip install uncompyle6==3.9.3
dotnet run --project src/Eden.Modding.Tools.Cli -- decompile-client E:\EdenDev\3662168 C:\Mods\ClientSource 'reprocessing/*.pyj'
```

In the desktop SDK, use **Client Code → Export client Python source**. Choose the original build-3662168
`code.ccp` or `.eden-original-code.ccp`, or enter the client installation folder to locate either archive.
Select a new output folder outside the mod project. The optional glob matches case-sensitive archive paths
using forward slashes. Leave it blank, or omit it on the CLI, to export all modules.

The exporter verifies the original archive hash, reads Python 2.7 bytecode without running client code, and
preserves module paths under `source/`. Repeated archive entries go under `duplicates/`. When a decompiler
error occurs, the output includes that module's `.pyc` for disassembly. See `report.json` for counts, versions,
duplicates and errors. Reconstructed source may contain inaccuracies and omits original comments and formatting.
A full export can take several minutes. Canceling leaves any partial files in the output folder.
Keep the export local and outside version control.

## Skills and bonus modes

Search the catalog, create a skill or copy one, then edit Identity & training, Bonuses, Requirements & access,
or Technical rules. Save/discard and draft status remain outside the scrolling form. Changing selection with
unsaved edits retains the draft and asks you to save or discard it first.

**Fixed bonus once learned** grants its full bonus at level I and keeps the same strength through level V.
For example, a fixed +25% bonus stays +25% at every trained level. **Bonus per skill level** scales with the
trained level: +25%, +50%, +75%, +100%, +125%. Both modes show level previews. Neither is a consumed or temporary buff.
Training multiplier changes SP requirements independently of bonus strength.

The bonus builder shares Eden's stat/target discovery, overlap protection and scaling calculations. Original
skills with dedicated gameplay calculations retain read-only bonus rules. Technical rules preserve unfamiliar
combinations; adding only a stored attribute does not apply a bonus. Only custom skills can be retired, and a
current prerequisite prevents retirement. Revision history can restore saved definitions, including retired skills.

Export existing web-editor work from Eden with `--export-skill-project C:\Mods\MigratedSkills`, then open that folder
in the SDK. The export includes drafts, history and a world-bound identity map. Install its built package back into
the same world to preserve numeric skill IDs, trained points and assets. Do not discard the identity map.

## Install and activate

On the host, install the `.edenmod`, enable its printed package hash, build the selected set against the pinned
client, then restart. Dependencies use exact versions; overrides are explicit. The host determines the required
client components, which the matching launcher installs. SDK builds never modify an installed game.

Server plugin methods use `IServerMod`, `IModRegistration` and `IModServices`. Client code uses Python 2.7
`register(api)` with supported menu/window/session/command adapters. C# runs on the server. Code mods are trusted
host-selected software; the API is a compatibility boundary, not an isolation mechanism.

## Initial SDK validation

Automated validation: build with zero warnings/errors; four focused tests passed, covering generated C# project
compilation, API loading, reproducible packages, debug symbols, offline persistence/history, stale-save rejection,
logical prerequisites and explicit bonus modes. The Avalonia headless case checks bindings, draft retention and
mode explanations. The final focused run took four seconds; the preceding build took 1.54 seconds. Formatting passed.

Live acceptance: Not performed; agent client testing is disabled. Desktop and native-client rendering are unverified.

Optional maintainer checks: inspect the desktop forms at your preferred scaling and confirm the two bonus modes read clearly.

## Final SDK cutover

The bundled feed now uses Eden.Modding `1.0.0-preview.3` and Eden.Gameplay `1.0.0-preview.2`. Generated projects
reference that supported API without sibling checkouts. Client-only examples open a local mod window; Combined
examples additionally call their generated C# server command.

Automated validation: five focused project/headless tests passed without skips in three seconds; zero-warning
builds, formatting verification and Windows desktop/CLI publication passed. The generated-project tests compile
and load the actual C# output, verify deterministic packages and optional symbols, and cover offline history,
stale saves, prerequisites, client-only templates, retained drafts and explicit fixed/per-level bonus previews.
The complete cross-repository cutover passed 122 affected Eden tests and 62 affected Launcher tests as documented
in their repositories. The full Eden .NET suite was not requested or run.

Live acceptance: Not performed; agent client testing is disabled. Desktop and native-client rendering remain unverified.

Optional maintainer checks: inspect the SDK at preferred display scaling, then inspect the example's native menu/window
and hello command after host activation.
