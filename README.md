# Eden Modding SDK

<img src="src/Eden.Modding.Tools/Assets/eden-sdk.png" width="80" align="right" alt="">

Eden Modding SDK is an offline desktop and command-line toolkit for the Eden server emulator. Author skill mods,
C# server plugins, and Python client extensions, then build `.edenmod` packages for your world.

**Target client** · EVE Online for Windows, build 3662168. Supply the matching client archive separately for Python
source export.

**[Set up the SDK](#start-here)** · [Create a mod](#create-a-mod) · [Client Reference](docs/client-reference.md) ·
[Documentation](docs/README.md) · [Discord](https://discord.gg/ZTxJrZKAXe)

## Start here

Install the .NET SDK version in [global.json](global.json). From the repository root, restore and open the desktop app.
[Download the .NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

```powershell
dotnet restore
dotnet run --project src/Eden.Modding.Tools
```

### Create a mod

From your Eden server checkout, export a catalog reference for the world the mod will target.

```powershell
dotnet run --project src/Eden.Server -- --export-modding-reference C:\Mods\reference.json
```

In the SDK, select the reference and an empty folder. Enter a mod ID and choose a project template. Edit the
project, then use **Validate** and **Build .edenmod**. The package lands in your project's `artifacts` folder.
[Author a mod](docs/mod-authoring.md) · [Skills and bonus modes](docs/mod-authoring.md#skills-and-bonus-modes)

## Export client Python source

Reconstruct Python modules from the original archive, then use **Client Reference** to look up callers and Eden
handler candidates. [Export instructions](docs/client-source.md) · [Search the client reference](docs/client-reference.md)

## Install and activate

Install the package on your Eden host, enable its printed hash, build the selected mod set, and restart Eden.
The matching launcher installs required client components when players connect.
[Install and activate mods](https://github.com/CJ-SPT/Eden/blob/main/docs/modding.md#host-commands) ·
[Get Eden Launcher](https://github.com/CJ-SPT/Eden-Launcher#run)

## Build and run

Use the commands under [Start here](#start-here) to run the SDK. For changes to the SDK, install Python 3 for the
line-width check and run the commands below from the repository root. Replace the sample filter with the affected tests.

```powershell
dotnet tool restore
dotnet restore
dotnet build --no-restore
dotnet test --no-build --filter 'FullyQualifiedName=Eden.Modding.Tools.Tests.ProjectTests.ClientOnlyTemplateBuildsWithoutRequiringAnAbsentServerCommand'
.\tools\Format.ps1 -Check
```

The bundled `packages` feed supplies Eden.Modding and Eden.Gameplay to generated projects and SDK builds.
[Contributor guide](AGENTS.md) · [Package provenance](docs/mod-authoring.md#sdk-package-feed)

## Formatting

After restoring tools and the solution, use `.\tools\Format.ps1` to format files or `.\tools\Format.ps1 -Check` to
verify them. The script runs .NET style rules, CSharpier 1.3.0, and line-width checks.
[EditorConfig](.editorconfig)

## Artwork

The SDK icon is part of Eden's MIT-licensed application icon family. The desktop backdrop is EVE Online artwork
owned by CCP Games and its rights holders. [Eden application icons](https://github.com/CJ-SPT/Eden/tree/main/assets/icons) ·
[Backdrop provenance](src/Eden.Modding.Tools/Assets/sources.json)
