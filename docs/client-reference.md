# Client Reference

Open **Client Reference** and search for a service and method such as `marketProxy.GetOrders`. Results show the
audit classification, client callers, and Eden handler candidates. Each client site shows its module, function
and bytecode offset. The header identifies the client build and the Eden revision used by the audit.

The SDK includes the Eden route inventory for offline search. A successful desktop
[Python source export](client-source.md) opens Client Reference with the export folder and its `routes.json`
selected. You can also select an existing export folder. The SDK verifies the build and archive hash in
`report.json` and locates the reconstructed module or its bytecode fallback under `source/`.

To use a different audit revision, select `docs/client-routes/routes.json` from an Eden checkout. When the
inventory is in that standard location, the SDK finds the checkout for opening handler candidates and locating
test source references. With a bundled or exported inventory, supply the Eden checkout explicitly to enable
those links. Use the audit's Eden revision when you need the source to match the inventory exactly.
[Route inventory guide](https://github.com/CJ-SPT/Eden/tree/main/docs/client-routes)

For CLI search, use the `routes.json` in a completed export. The example also supplies the local export
and an Eden checkout to resolve source files.

```powershell
$eden = 'F:\Git Repos\Eden'
$export = 'C:\Mods\ClientSource'
$routes = Join-Path $export 'routes.json'
dotnet run --project src/Eden.Modding.Tools.Cli -- client-reference $routes marketProxy.GetOrders --source $export --eden $eden
```

To search an Eden checkout's inventory directly, pass its `docs/client-routes/routes.json` as the first argument.

The bytecode offset identifies a position in the recorded function. Reconstructed Python can have different
line numbers. Handler candidates and test references come from static source matches. Validate behavior by
running the relevant tests.
