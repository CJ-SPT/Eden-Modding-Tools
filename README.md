# Eden Modding SDK

Offline Avalonia authoring tools for Eden skills, C# server plugins and Python client extensions.
The solution is at the repository root: **Eden.Modding.Tools.slnx**.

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
[Eden 3e30ecf0](https://github.com/CJ-SPT/Eden/commit/3e30ecf0f294f00671f14749b6794f61a242f0bd).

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
