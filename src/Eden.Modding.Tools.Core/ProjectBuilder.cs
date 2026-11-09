using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Eden.Modding.Tools.Core;

public sealed record ProjectBuildResult(string Archive, IReadOnlyList<string> Diagnostics);

public static class ProjectBuilder
{
    public static async Task<ProjectBuildResult> Build(ModProject project, bool debug = false, CancellationToken cancellation = default)
    {
        project.Validate();
        string artifacts = Path.Combine(project.DirectoryPath, "artifacts");
        Directory.CreateDirectory(artifacts);
        List<string> diagnostics = [];
        Dictionary<string, byte[]> contents = new(StringComparer.Ordinal);
        contents["skills.json"] = JsonSerializer.SerializeToUtf8Bytes(project.Payload(), ModFormat.Json);
        if (project.Document.LegacyIdentities is { } identities)
        {
            contents["legacy-identities.json"] = JsonSerializer.SerializeToUtf8Bytes(identities, ModFormat.Json);
        }
        string configuration = Path.Combine(project.DirectoryPath, "configuration.json");
        if (File.Exists(configuration))
        {
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(configuration, cancellation));
            contents["configuration.json"] = JsonSerializer.SerializeToUtf8Bytes(document.RootElement, ModFormat.Json);
        }
        if (project.Document.Manifest.Server is not null)
        {
            string output = Path.Combine(artifacts, ".server-" + Guid.NewGuid().ToString("N"));
            try
            {
                ProcessStartInfo start = new("dotnet")
                {
                    WorkingDirectory = project.DirectoryPath,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                foreach (
                    string argument in new[]
                    {
                        "publish",
                        "server/GeneratedMod.csproj",
                        "-c",
                        debug ? "Debug" : "Release",
                        "-o",
                        output,
                        "--no-self-contained",
                        "--verbosity",
                        "minimal",
                        "-p:ContinuousIntegrationBuild=true",
                        "-p:PathMap=" + project.DirectoryPath + "=/_/mod",
                    }
                )
                {
                    start.ArgumentList.Add(argument);
                }
                using var process = Process.Start(start) ?? throw new IOException("The .NET SDK could not start.");
                var stdout = process.StandardOutput.ReadToEndAsync(cancellation);
                var stderr = process.StandardError.ReadToEndAsync(cancellation);
                try
                {
                    await process.WaitForExitAsync(cancellation);
                }
                catch
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    throw;
                }
                diagnostics.AddRange((await stdout + "\n" + await stderr).Split('\n', StringSplitOptions.RemoveEmptyEntries));
                if (process.ExitCode != 0)
                {
                    throw new InvalidDataException("C# build failed:\n" + string.Join("\n", diagnostics));
                }
                foreach (string file in Directory.GetFiles(output, "*", SearchOption.AllDirectories).Order())
                {
                    string name = Path.GetFileName(file);
                    if (name is "Eden.Modding.dll" or "Eden.Gameplay.dll" || !debug && name.EndsWith(".pdb", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    contents["server/" + Path.GetRelativePath(output, file).Replace('\\', '/')] = await File.ReadAllBytesAsync(
                        file,
                        cancellation
                    );
                }
            }
            finally
            {
                if (Directory.Exists(output))
                {
                    Directory.Delete(output, recursive: true);
                }
            }
        }
        string client = Path.Combine(project.DirectoryPath, "client");
        if (Directory.Exists(client))
        {
            foreach (string file in Directory.GetFiles(client, "*.py", SearchOption.AllDirectories).Order())
            {
                contents["client/" + Path.GetRelativePath(client, file).Replace('\\', '/')] = await File.ReadAllBytesAsync(
                    file,
                    cancellation
                );
            }
        }
        string archive = Path.Combine(artifacts, project.Document.Manifest.Id + "-" + project.Document.Manifest.Version + ".edenmod");
        string temporary = archive + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            ModPackages.Write(temporary, project.Document.Manifest, contents);
            _ = ModPackages.Read(temporary);
            File.Move(temporary, archive, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
        diagnostics.Add("Built " + archive);
        return new(archive, diagnostics);
    }
}
