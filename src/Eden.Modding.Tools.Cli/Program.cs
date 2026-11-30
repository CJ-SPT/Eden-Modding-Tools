using System.Text.Json;
using Eden.Modding;
using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools.Cli;

internal static class Program
{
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
                default:
                    Console.Error.WriteLine(
                        "new Skills|Server|Client|Combined ID FOLDER REFERENCE | validate FOLDER | build FOLDER [--debug] | inspect FILE"
                    );
                    Console.Error.WriteLine("decompile-client ARCHIVE_OR_CLIENT_FOLDER NEW_OUTPUT_FOLDER [MODULE_GLOB]");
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
