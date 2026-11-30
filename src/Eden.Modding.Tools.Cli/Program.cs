using System.Text.Json;
using Eden.Modding;
using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools.Cli;

internal static class Program
{
    private const string ClientReferenceUsage = "client-reference ROUTES_JSON QUERY [--source EXPORT_DIR] [--eden EDEN_CHECKOUT]";

    private static async Task<int> Main(string[] args)
    {
        try
        {
            switch (args)
            {
                case ["new", var template, var id, var directory, var reference]:
                    ProjectGenerator.Create(directory, id, reference, Enum.Parse<ProjectTemplate>(template, ignoreCase: true));
                    Console.WriteLine(Path.Combine(Path.GetFullPath(directory), "project.json"));
                    break;
                case ["validate", var directory]:
                    ModProject.Open(directory).Validate();
                    Console.WriteLine("Project is valid.");
                    break;
                case ["build", var directory, .. var options]:
                    var result = await ProjectBuilder.Build(ModProject.Open(directory), options.Contains("--debug"));
                    foreach (string diagnostic in result.Diagnostics)
                    {
                        Console.WriteLine(diagnostic);
                    }
                    break;
                case ["inspect", var archive]:
                    Console.WriteLine(JsonSerializer.Serialize(ModPackages.Read(archive).Manifest, ModFormat.Json));
                    break;
                case ["decompile-client", var source, var output, .. var patterns] when patterns.Length <= 1:
                    return await ExportClientSource(source, output, patterns.FirstOrDefault());
                case ["client-reference", var inventory, var query, .. var options]:
                    return SearchClientReference(inventory, query, options);
                default:
                    Console.Error.WriteLine(
                        "new Skills|Server|Client|Combined ID FOLDER REFERENCE | validate FOLDER | build FOLDER [--debug] | inspect FILE"
                    );
                    Console.Error.WriteLine("decompile-client ARCHIVE_OR_CLIENT_FOLDER NEW_OUTPUT_FOLDER [MODULE_GLOB]");
                    Console.Error.WriteLine(ClientReferenceUsage);
                    return 2;
            }
            return 0;
        }
        catch (Exception error)
            when (error is IOException or InvalidDataException or JsonException or ArgumentException or InvalidOperationException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static int SearchClientReference(string inventory, string query, string[] options)
    {
        string? sourceRoot = null;
        string? edenRoot = null;
        for (int index = 0; index < options.Length; index += 2)
        {
            if (
                index + 1 == options.Length
                || string.IsNullOrWhiteSpace(options[index + 1])
                || options[index + 1].StartsWith("--", StringComparison.Ordinal)
            )
            {
                Console.Error.WriteLine(ClientReferenceUsage);
                return 2;
            }
            switch (options[index])
            {
                case "--source" when sourceRoot is null:
                    sourceRoot = options[index + 1];
                    break;
                case "--eden" when edenRoot is null:
                    edenRoot = options[index + 1];
                    break;
                default:
                    Console.Error.WriteLine(ClientReferenceUsage);
                    return 2;
            }
        }

        var reference = ClientReference.Load(inventory, sourceRoot, edenRoot);
        var routes = reference.Search(query);
        Console.WriteLine($"Client build {reference.ClientBuild} · Eden audit revision {reference.EdenRevision}");
        if (routes.Count == 0)
        {
            Console.WriteLine($"No routes match '{query}'.");
            return 0;
        }
        foreach (var route in routes)
        {
            Console.WriteLine($"{route.Name} [{route.Status}]");
            foreach (var site in route.ClientSites)
            {
                Console.WriteLine($"  Client {site.Module} · {site.Function} · bytecode offset {site.Offset}");
                if (reference.ResolveClientSource(site) is { } source)
                {
                    Console.WriteLine($"    Source {source}");
                }
                else if (reference.ResolveClientBytecode(site) is { } bytecode)
                {
                    Console.WriteLine($"    Bytecode {bytecode}");
                }
            }
            foreach (string candidate in route.ServerCandidates)
            {
                Console.WriteLine($"  Handler candidate {reference.ResolveEdenPath(candidate) ?? candidate}");
            }
            foreach (var test in reference.FindTestReferences(route))
            {
                string file = reference.ResolveEdenPath(test.RelativePath) ?? test.RelativePath;
                Console.WriteLine($"  Test source reference {file}:{test.Line}");
            }
        }
        return 0;
    }

    private static async Task<int> ExportClientSource(string source, string output, string? pattern)
    {
        using CancellationTokenSource cancellation = new();
        void Cancel(object? sender, ConsoleCancelEventArgs args)
        {
            args.Cancel = true;
            cancellation.Cancel();
        }
        Console.CancelKeyPress += Cancel;
        try
        {
            await ClientSourceExporter.Export(source, output, pattern, Console.WriteLine, cancellation.Token);
            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Export canceled. The output folder may contain a partial export.");
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= Cancel;
        }
    }
}
