using System.Text.Json;

namespace Eden.Modding.Tools.Core;

public static class ProjectGenerator
{
    public static ModProject Create(string directory, string id, string referencePath, ProjectTemplate template)
    {
        ModPackages.Identity(id);
        var reference =
            JsonSerializer.Deserialize<ModReference>(File.ReadAllText(referencePath), ModFormat.Json)
            ?? throw new InvalidDataException("Empty catalog reference.");
        if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
        {
            throw new IOException("Create a project in an empty folder.");
        }
        bool server = template is ProjectTemplate.Server or ProjectTemplate.Combined;
        bool client = template is ProjectTemplate.Client or ProjectTemplate.Combined;
        var manifest = new ModManifest
        {
            Id = id,
            Name = id,
            CatalogFingerprint = reference.CatalogFingerprint,
            Server = server ? new("server/GeneratedMod.dll", "GeneratedMod.ExampleMod") : null,
            ClientEntry = client ? "client/main.py" : null,
        };
        var project = new ModProject(directory, new() { Manifest = manifest }, reference);
        ModPackages.Validate(manifest);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "reference.json"), JsonSerializer.Serialize(reference, ModFormat.Json));
        File.WriteAllText(Path.Combine(directory, "global.json"), "{\"sdk\":{\"version\":\"10.0.403\",\"rollForward\":\"disable\"}}\n");
        File.WriteAllText(Path.Combine(directory, ".gitignore"), "**/bin/\n**/obj/\nartifacts/\n*.user\n");
        File.WriteAllText(Path.Combine(directory, "configuration.json"), "{\n  \"greeting\": \"Hello from your Eden mod\"\n}\n");
        if (server)
        {
            CopyApiPackages(directory);
            Directory.CreateDirectory(Path.Combine(directory, "server"));
            File.WriteAllText(
                Path.Combine(directory, "Mod.slnx"),
                "<Solution>\n  <Project Path=\"server/GeneratedMod.csproj\" />\n</Solution>\n"
            );
            File.WriteAllText(
                Path.Combine(directory, "NuGet.config"),
                """
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="Eden SDK" value="sdk-packages" />
                    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                </configuration>
                """ + "\n"
            );
            File.WriteAllText(
                Path.Combine(directory, "server", "GeneratedMod.csproj"),
                """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <Nullable>enable</Nullable>
                    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
                    <EnableDynamicLoading>true</EnableDynamicLoading>
                    <Deterministic>true</Deterministic>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="Eden.Modding" Version="1.0.0-preview.3" />
                  </ItemGroup>
                </Project>
                """ + "\n"
            );
            File.WriteAllText(
                Path.Combine(directory, "server", "ExampleMod.cs"),
                """
                using System.Text.Json;
                using Eden.Modding;

                namespace GeneratedMod;

                public sealed record GreetingReply(string Message, long PilotId);

                public sealed class ExampleMod : IServerMod
                {
                    public void Register(IModRegistration registration)
                    {
                        registration.On(ModEventKind.Started, _ => registration.Services.Log("Mod started."));
                        registration.Command("hello", 0, context => ModCommandReply.Ok(
                            JsonSerializer.Serialize(new GreetingReply("Hello from your Eden mod", context.Pilot.PilotId))));
                    }
                }
                """ + "\n"
            );
        }
        if (client)
        {
            Directory.CreateDirectory(Path.Combine(directory, "client"));
            File.WriteAllText(
                Path.Combine(directory, "client", "main.py"),
                """
                # Python 2.7, client build 3662168. Game UI work runs through the supported Eden adapter.
                def register(api):
                    def show():
                        reply = EDEN_SAMPLE_REPLY
                        api.window('Example mod', reply)
                    api.menu('Example mod', show)
                    api.on_session_changed(lambda change: api.log('Session changed'))
                """.Replace(
                    "EDEN_SAMPLE_REPLY",
                    server ? "api.command('hello', '')" : "{'message': 'Hello from your client mod'}",
                    StringComparison.Ordinal
                ) + "\n"
            );
        }
        File.WriteAllText(
            Path.Combine(directory, "README.md"),
            $$"""
            # {{id}}

            Open this folder in Eden Modding SDK. Edit metadata, skill definitions and dependencies there.
            {{(
                server
                    ? "Open Mod.slnx in your C# editor. Implement IServerMod using the pinned Eden.Modding package."
                    : "This template has no server code."
            )}}
            {{(
                client
                    ? "Client Python uses register(api) and the supported menu/window/session/command adapter."
                    : "This template has no client code."
            )}}

            Build through the SDK or `eden-modding build PATH`. Install the resulting `.edenmod` on the host,
            enable its package hash, build the combined set, and restart. Server commands are namespaced to this mod.
            Code mods are trusted software. Changes to configuration.json are included in exported packages.
            Fixed skill bonuses apply once learned and stay the same at levels I–V; per-level bonuses scale with trained level.
            """
                + "\n"
        );
        project.Save();
        return project;
    }

    private static void CopyApiPackages(string directory)
    {
        string source = Path.Combine(AppContext.BaseDirectory, "sdk-packages");
        if (!Directory.Exists(source))
        {
            throw new IOException("The SDK distribution is missing its versioned API packages.");
        }
        string target = Path.Combine(directory, "sdk-packages");
        Directory.CreateDirectory(target);
        foreach (string package in Directory.GetFiles(source, "*.nupkg"))
        {
            File.Copy(package, Path.Combine(target, Path.GetFileName(package)));
        }
    }
}
