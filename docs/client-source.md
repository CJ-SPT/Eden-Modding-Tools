# Export client Python source

Install Python 3.11 or later and [uncompyle6](https://github.com/rocky/python-uncompyle6) in the interpreter the
SDK will use. The SDK uses `python` on Windows and `python3` elsewhere. Set `EDEN_PYTHON` to the interpreter
executable before launching the SDK to use a virtual environment or a different installation.

```powershell
python -m pip install uncompyle6==3.9.3
dotnet run --project src/Eden.Modding.Tools.Cli -- decompile-client E:\EdenDev\3662168 C:\Mods\ClientSource 'eve/client/script/ui/services/marketsvc.pyj'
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

Each completed export includes the SDK's bundled `routes.json` for [Client Reference](client-reference.md).
The desktop app opens that tab with your export selected. When you export only one module, the full route
inventory remains searchable and local source links are available for the module you exported.
