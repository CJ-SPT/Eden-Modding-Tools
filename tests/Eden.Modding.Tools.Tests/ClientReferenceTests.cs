using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools.Tests;

public sealed class ClientReferenceTests : IDisposable
{
    private const string ArchiveHash = "37fb2af4fa0ec5c8fa320f34cd28c8b7dbf4917418336b38cba20a7860db0368";
    private const string EdenRevision = "4054598f3087ea5f7a4384d09eadaa5d7171efc6";
    private const string Inventory = $$"""
        {
          "metadata": {
            "client_build": 3662168,
            "archive_sha256": "{{ArchiveHash}}",
            "eden_revision": "{{EdenRevision}}"
          },
          "routes": [
            {
              "service": "marketProxy",
              "method": "GetOrders",
              "status": "handler-candidate",
              "server_candidates": ["src/Eden.Protocol/Market/MarketHandler.cs"],
              "client_sites": [
                { "module": "eve/marketsvc.pyj", "function": "<module>.MarketSvc.GetOrders", "offset": 91 },
                { "module": "eve/marketwindow.pyj", "function": "<module>.MarketWindow.Refresh", "offset": 24 }
              ]
            },
            {
              "service": "marketProxy",
              "method": "GetHistory",
              "status": "compatibility-review",
              "server_candidates": ["src/Eden.Protocol/Market/Compatibility.cs"],
              "client_sites": [{ "module": "eve/marketsvc.pyj", "function": "<module>.GetHistory", "offset": 0 }]
            },
            {
              "service": "experimentalService",
              "method": "GetOrders",
              "status": "no-handler-found",
              "server_candidates": [],
              "client_sites": [{ "module": "eve/experimental.pyj", "function": "<module>.Refresh", "offset": 2 }]
            }
          ]
        }
        """;

    private readonly string root = Directory.CreateTempSubdirectory("eden-reference-").FullName;

    [Fact]
    public void ExactRouteSearchKeepsMultipleCallSitesAndAuditClassifications()
    {
        var reference = ClientReference.Load(Write("routes.json", Inventory));

        Assert.Equal(3662168, reference.ClientBuild);
        Assert.Equal(ArchiveHash, reference.ArchiveSha256);
        Assert.Equal(EdenRevision, reference.EdenRevision);
        var route = Assert.Single(reference.Search("MARKETPROXY.getorders"));
        Assert.Equal("marketProxy.GetOrders", route.Name);
        Assert.Equal("handler-candidate", route.Status);
        Assert.Equal("src/Eden.Protocol/Market/MarketHandler.cs", Assert.Single(route.ServerCandidates));
        Assert.Collection(
            route.ClientSites,
            site =>
            {
                Assert.Equal("eve/marketsvc.pyj", site.Module);
                Assert.Equal("<module>.MarketSvc.GetOrders", site.Function);
                Assert.Equal(91, site.Offset);
            },
            site =>
            {
                Assert.Equal("eve/marketwindow.pyj", site.Module);
                Assert.Equal(24, site.Offset);
            }
        );
        var compatibility = Assert.Single(reference.Search("marketProxy.GetHistory"));
        Assert.Equal("compatibility-review", compatibility.Status);
        Assert.Equal(0, Assert.Single(compatibility.ClientSites).Offset);
        var missing = Assert.Single(reference.Search("experimentalService.GetOrders"));
        Assert.Equal("no-handler-found", missing.Status);
        Assert.Empty(missing.ServerCandidates);
        Assert.Empty(reference.Search("nonexistent.Method"));
    }

    [Fact]
    public void MatchingExportProvidesSourceAndBytecodeFallbackLinks()
    {
        string inventory = Write("routes.json", Inventory);
        string exported = Path.Combine(root, "export");
        WriteExportReport("export", ArchiveHash);
        string source = Write("export/source/eve/marketsvc.py", "# reconstructed source");
        string bytecode = Write("export/source/eve/marketwindow.pyc", "synthetic bytecode");
        string handler = Write("checkout/src/Eden.Protocol/Market/MarketHandler.cs", "// candidate");
        string checkout = Path.Combine(root, "checkout");
        Write("checkout/Eden.slnx", "<Solution />");
        var reference = ClientReference.Load(inventory, exported, checkout);
        var route = Assert.Single(reference.Search("marketProxy.GetOrders"));

        Assert.Equal(source, reference.ResolveClientSource(route.ClientSites[0]));
        Assert.Null(reference.ResolveClientBytecode(route.ClientSites[0]));
        Assert.Null(reference.ResolveClientSource(route.ClientSites[1]));
        Assert.Equal(bytecode, reference.ResolveClientBytecode(route.ClientSites[1]));
        Assert.Equal(handler, reference.ResolveEdenPath(Assert.Single(route.ServerCandidates)));

        reference = ClientReference.Load(inventory);
        Assert.Null(reference.ResolveClientSource(route.ClientSites[0]));
        Assert.Null(reference.ResolveClientBytecode(route.ClientSites[1]));
        Assert.Null(reference.ResolveEdenPath(Assert.Single(route.ServerCandidates)));
    }

    [Fact]
    public void MissingOrMismatchedSourceReportRejectsLinkingTheExport()
    {
        string inventory = Write("routes.json", Inventory);
        string export = Path.Combine(root, "export");
        Write("export/source/eve/marketsvc.py", "# unverified source");

        Assert.Throws<InvalidDataException>(() => ClientReference.Load(inventory, export));

        WriteExportReport("export", new string('a', 64));
        Assert.Throws<InvalidDataException>(() => ClientReference.Load(inventory, export));

        WriteExportReport("export", ArchiveHash, clientBuild: 3662169);
        Assert.Throws<InvalidDataException>(() => ClientReference.Load(inventory, export));
    }

    [Theory]
    [InlineData("eve/marketsvc.pyj", "../../outside.pyj")]
    [InlineData("eve/marketsvc.pyj", "C:/outside.pyj")]
    [InlineData("src/Eden.Protocol/Market/MarketHandler.cs", "../outside.cs")]
    public void InventoryRejectsUntrustedPaths(string original, string replacement)
    {
        string inventory = Write("routes.json", Inventory.Replace(original, replacement, StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ClientReference.Load(inventory));
    }

    [Fact]
    public void LocalTestReferencesMatchLiteralServiceAndMethodPairs()
    {
        string inventory = Write("checkout/docs/client-routes/routes.json", Inventory);
        Write("checkout/Eden.slnx", "<Solution />");
        const string testPath = "tests/Eden.Protocol.Tests/Market/MarketTests.cs";
        Write(
            "checkout/" + testPath,
            """
            namespace Test;
            public class MarketTests
            {
                void Test() => router.Call(context, "marketProxy", "GetOrders", args);
                void DifferentRoute() => router.Call(context, "experimentalService", "GetHistory", args);
                void Unrelated() => Write("marketProxy", "GetOrders");
            }
            """
        );
        var reference = ClientReference.Load(inventory);
        var route = Assert.Single(reference.Search("marketProxy.GetOrders"));
        var link = Assert.Single(reference.FindTestReferences(route));

        Assert.Equal(testPath, link.RelativePath);
        Assert.Equal(4, link.Line);
        Assert.Empty(reference.FindTestReferences(Assert.Single(reference.Search("experimentalService.GetOrders"))));
    }

    private string Write(string path, string content)
    {
        string fullPath = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);
        return fullPath;
    }

    private void WriteExportReport(string directory, string hash, int clientBuild = 3662168) =>
        Write(directory + "/report.json", $$"""{"clientBuild":{{clientBuild}},"archiveSha256":"{{hash}}"}""");

    public void Dispose() => Directory.Delete(root, recursive: true);
}
