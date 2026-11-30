using System.Text.Json;

namespace Eden.Modding.Tools.Core;

public sealed record ClientReferenceSite(string Module, string Function, int Offset);

public sealed record ClientReferenceRoute(
    string Service,
    string Method,
    string Status,
    IReadOnlyList<string> ServerCandidates,
    IReadOnlyList<ClientReferenceSite> ClientSites
)
{
    public string Name => Service + "." + Method;
}

public sealed class ClientReference
{
    public const string InventoryFileName = "routes.json";

    public static string BundledInventoryPath => Path.Combine(AppContext.BaseDirectory, "ClientSource", InventoryFileName);

    private sealed record InventoryMetadata(int ClientBuild, string ArchiveSha256, string EdenRevision);

    private sealed record Inventory(InventoryMetadata Metadata, IReadOnlyList<ClientReferenceRoute> Routes);

    private sealed record SourceIdentity(int ClientBuild, string ArchiveSha256);

    private static readonly JsonSerializerOptions InventoryJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    private static readonly JsonSerializerOptions SourceJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    private readonly string? sourceRoot;
    private readonly string? edenRoot;
    private readonly Lazy<ClientReferenceTestIndex> testIndex;

    private ClientReference(Inventory inventory, string? sourceRoot, string? edenRoot)
    {
        ClientBuild = inventory.Metadata.ClientBuild;
        ArchiveSha256 = inventory.Metadata.ArchiveSha256;
        EdenRevision = inventory.Metadata.EdenRevision;
        Routes = inventory.Routes;
        this.sourceRoot = sourceRoot;
        this.edenRoot = edenRoot;
        testIndex = new(() => ClientReferenceTestIndex.Load(edenRoot, Routes));
    }

    public int ClientBuild { get; }

    public string ArchiveSha256 { get; }

    public string EdenRevision { get; }

    public IReadOnlyList<ClientReferenceRoute> Routes { get; }

    public static ClientReference Load(string inventoryPath, string? sourceRoot = null, string? edenRoot = null)
    {
        inventoryPath = Path.GetFullPath(inventoryPath);
        using var stream = File.OpenRead(inventoryPath);
        var inventory =
            JsonSerializer.Deserialize<Inventory>(stream, InventoryJson) ?? throw new InvalidDataException("The route inventory is empty.");
        Validate(inventory);

        sourceRoot = OptionalFullPath(sourceRoot);
        if (sourceRoot is not null)
        {
            string reportPath = Path.Combine(sourceRoot, "report.json");
            if (!File.Exists(reportPath))
            {
                throw new InvalidDataException("Choose a completed SDK source export containing report.json.");
            }
            using var report = File.OpenRead(reportPath);
            var identity = JsonSerializer.Deserialize<SourceIdentity>(report, SourceJson);
            if (
                identity?.ClientBuild != inventory.Metadata.ClientBuild
                || !string.Equals(identity.ArchiveSha256, inventory.Metadata.ArchiveSha256, StringComparison.OrdinalIgnoreCase)
            )
            {
                throw new InvalidDataException("The source export's build or archive hash differs from the route inventory.");
            }
            sourceRoot = Path.Combine(sourceRoot, "source");
        }

        edenRoot = OptionalFullPath(edenRoot) ?? InferEdenRoot(inventoryPath);
        if (edenRoot is not null && !Directory.Exists(edenRoot))
        {
            throw new DirectoryNotFoundException("The Eden checkout folder could not be found.");
        }
        return new(inventory, sourceRoot, edenRoot);
    }

    public IReadOnlyList<ClientReferenceRoute> Search(string query)
    {
        string term = query.Trim().Replace('\\', '/');
        if (term.Length == 0)
        {
            return Routes;
        }
        return Routes
            .Where(route =>
                Contains(route.Name, term) || route.ClientSites.Any(site => Contains(site.Module, term) || Contains(site.Function, term))
            )
            .OrderByDescending(route => route.Name.Equals(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    public string? ResolveClientSource(ClientReferenceSite site) => ResolveFile(sourceRoot, Path.ChangeExtension(site.Module, ".py"));

    public string? ResolveClientBytecode(ClientReferenceSite site) => ResolveFile(sourceRoot, Path.ChangeExtension(site.Module, ".pyc"));

    public string? ResolveEdenPath(string relativePath) => ResolveFile(edenRoot, relativePath);

    public IReadOnlyList<ClientReferenceTest> FindTestReferences(ClientReferenceRoute route) =>
        testIndex.Value.Find(route.Service, route.Method);

    private static void Validate(Inventory inventory)
    {
        if (
            inventory.Metadata.ClientBuild <= 0
            || inventory.Metadata.ArchiveSha256.Length != 64
            || !inventory.Metadata.ArchiveSha256.All(Uri.IsHexDigit)
            || string.IsNullOrWhiteSpace(inventory.Metadata.EdenRevision)
        )
        {
            throw new InvalidDataException("The route inventory has invalid build provenance.");
        }
        foreach (var route in inventory.Routes)
        {
            if (
                route is null
                || string.IsNullOrWhiteSpace(route.Service)
                || string.IsNullOrWhiteSpace(route.Method)
                || string.IsNullOrWhiteSpace(route.Status)
                || route.ServerCandidates.Any(path => !IsSafeRelativePath(path, ".cs"))
                || route.ClientSites.Any(site =>
                    site is null || !IsSafeRelativePath(site.Module, ".pyj") || string.IsNullOrWhiteSpace(site.Function) || site.Offset < 0
                )
            )
            {
                throw new InvalidDataException("The route inventory contains an invalid route, caller, or source path.");
            }
        }
    }

    private static bool Contains(string value, string term) => value.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string? OptionalFullPath(string? path) => string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);

    private static string? InferEdenRoot(string inventoryPath)
    {
        var routesFolder = Directory.GetParent(inventoryPath);
        var docsFolder = routesFolder?.Parent;
        var checkout = docsFolder?.Parent;
        if (
            routesFolder?.Name == "client-routes"
            && docsFolder?.Name == "docs"
            && checkout is not null
            && File.Exists(Path.Combine(checkout.FullName, "Eden.slnx"))
        )
        {
            return checkout.FullName;
        }
        return null;
    }

    private static string? ResolveFile(string? root, string relativePath)
    {
        if (root is null || !IsSafeRelativePath(relativePath))
        {
            return null;
        }
        string fullPath = Path.Combine(root, relativePath.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(fullPath) ? fullPath : null;
    }

    private static bool IsSafeRelativePath(string? path, string? extension = null) =>
        !string.IsNullOrWhiteSpace(path)
        && !path.Contains(':')
        && !path.Any(char.IsControl)
        && (extension is null || path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        && path.Split('/', '\\').All(segment => segment.Length > 0 && !segment.EndsWith('.') && !segment.EndsWith(' '));
}
