using System.Runtime.Loader;
using System.Text.Json;
using Eden.Gameplay.Dogma;
using Eden.Gameplay.Skills;
using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools.Tests;

public sealed class ProjectTests : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("eden-sdk-").FullName;

    public static ModReference Reference() =>
        new(
            ModFormat.Version,
            ModFormat.ClientBuild,
            new string('A', 64),
            [
                new()
                {
                    TypeId = 3300,
                    Name = "Original skill",
                    GroupId = 1,
                    AlphaLimits = [new(1, 5), new(2, 5), new(4, 5), new(8, 5)],
                },
            ],
            new(
                [new(1, "Skill group")],
                [new(20, "Velocity bonus"), new(37, "Velocity")],
                [
                    new(1, "Velocity effect")
                    {
                        Modifiers =
                        [
                            new(20, 37, DogmaOperation.PostPercent, false, "Velocity")
                            {
                                AttributeName = "Velocity",
                                TargetName = "your ship",
                                UnitName = "%",
                            },
                        ],
                    },
                    new(2, "Level scaling") { Modifiers = [new(280, 20, DogmaOperation.PreMultiply, true, "Skill level scaling")] },
                ],
                [],
                []
            )
        );

    public ModProject Create(ProjectTemplate template = ProjectTemplate.Skills)
    {
        string reference = Path.Combine(Root, "reference.json");
        File.WriteAllText(reference, JsonSerializer.Serialize(Reference(), ModFormat.Json));
        return ProjectGenerator.Create(Path.Combine(Root, Guid.NewGuid().ToString("N")), "test.example", reference, template);
    }

    [Fact]
    public async Task GeneratedServerProjectCompilesPackagesAndLoadsAgainstThePublishedApi()
    {
        var project = Create(ProjectTemplate.Combined);
        Assert.True(File.Exists(Path.Combine(project.DirectoryPath, "Mod.slnx")));
        Assert.DoesNotContain("ProjectReference", File.ReadAllText(Path.Combine(project.DirectoryPath, "server", "GeneratedMod.csproj")));
        var result = await ProjectBuilder.Build(project, cancellation: TestContext.Current.CancellationToken);
        var package = ModPackages.Read(result.Archive);
        Assert.Contains("server/GeneratedMod.dll", package.Contents.Keys);
        Assert.DoesNotContain("server/Eden.Modding.dll", package.Contents.Keys);
        Assert.DoesNotContain(package.Contents.Keys, value => value.EndsWith(".pdb", StringComparison.Ordinal));
        Assert.Contains("client/main.py", package.Contents.Keys);
        var context = new AssemblyLoadContext("sdk-test", isCollectible: true);
        var assembly = context.LoadFromStream(new MemoryStream(package.Contents["server/GeneratedMod.dll"]));
        var instance = Assert.IsAssignableFrom<IServerMod>(Activator.CreateInstance(assembly.GetType("GeneratedMod.ExampleMod")!));
        var registration = new Registration();
        instance.Register(registration);
        Assert.NotNull(registration.Handler);
        var reply = registration.Handler(new(new(1, 2, 0, 60003760, 30000142), ""));
        Assert.True(reply.Success);
        Assert.Contains("Hello from your Eden mod", reply.Json);
        context.Unload();
        string hash = package.Hash;
        Assert.Equal(
            hash,
            ModPackages.Read((await ProjectBuilder.Build(project, cancellation: TestContext.Current.CancellationToken)).Archive).Hash
        );
        var debug = ModPackages.Read(
            (await ProjectBuilder.Build(project, debug: true, cancellation: TestContext.Current.CancellationToken)).Archive
        );
        Assert.Contains("server/GeneratedMod.pdb", debug.Contents.Keys);
    }

    [Fact]
    public async Task ClientOnlyTemplateBuildsWithoutRequiringAnAbsentServerCommand()
    {
        var project = Create(ProjectTemplate.Client);
        var package = ModPackages.Read((await ProjectBuilder.Build(project, cancellation: TestContext.Current.CancellationToken)).Archive);
        Assert.Null(package.Manifest.Server);
        string source = System.Text.Encoding.UTF8.GetString(package.Contents["client/main.py"]);
        Assert.Contains("api.window", source);
        Assert.DoesNotContain("api.command", source);
    }

    [Fact]
    public void DraftsReopenPreserveHistoryRejectStaleSavesAndRetainLogicalPrerequisites()
    {
        var project = Create();
        var definition = Reference().Skills[0] with { TypeId = 0, Name = "Custom" };
        var saved = project.SaveSkill(0, definition, create: true);
        var stale = ModProject.Open(project.DirectoryPath);
        project.SaveSkill(project.Document.Generation, saved.Definition with { Name = "Updated" });
        Assert.Throws<InvalidOperationException>(() => stale.SaveSkill(stale.Document.Generation, saved.Definition));
        var reopened = ModProject.Open(project.DirectoryPath);
        Assert.Equal(2, reopened.Document.History.Count);
        Assert.Equal("Updated", reopened.Snapshot().Skills.Single(value => value.UserCreated).Definition.Name);
        reopened.Restore(reopened.Document.Generation, saved.Definition.TypeId, 1);
        Assert.Equal("Custom", reopened.Snapshot().Skills.Single(value => value.UserCreated).Definition.Name);
        var dependent = reopened.SaveSkill(
            reopened.Document.Generation,
            definition with
            {
                Name = "Dependent",
                Prerequisites = [new(saved.Definition.TypeId, 2)],
            },
            create: true
        );
        Assert.Equal(
            "test.example:skill-" + saved.Definition.TypeId,
            reopened.Payload().Single(value => value.Definition.Name == "Dependent").Requirements.Single().Skill
        );
        Assert.Throws<InvalidDataException>(() => reopened.Retire(reopened.Document.Generation, saved.Definition.TypeId));
        Assert.Throws<InvalidDataException>(() => reopened.Retire(reopened.Document.Generation, 3300));
        reopened.Retire(reopened.Document.Generation, dependent.Definition.TypeId);
        reopened.SaveSkill(reopened.Document.Generation, dependent.Definition with { Prerequisites = [] });
        reopened.Retire(reopened.Document.Generation, saved.Definition.TypeId);
        Assert.True(
            ModProject
                .Open(project.DirectoryPath)
                .Snapshot()
                .Skills.Single(value => value.Definition.TypeId == saved.Definition.TypeId)
                .Deleted
        );
    }

    [Fact]
    public void FixedAndPerLevelBonusesHaveExplicitModesAndDifferentLevelPreviews()
    {
        var choices = Reference().Choices;
        var template = Assert.Single(SkillBonusBuilder.Templates(choices));
        var form = SkillForm.From(Reference().Skills[0]);
        SkillBonusBuilder.Add(form, choices, template, 25, false, false);
        var fixedBonus = Assert.Single(SkillBonusBuilder.Read(form, choices, [template]));
        Assert.Equal("+25%", fixedBonus.Preview(1));
        Assert.Equal("+25%", fixedBonus.Preview(5));
        SkillBonusBuilder.SetScaling(fixedBonus, true);
        Assert.Equal("+25%", fixedBonus.Preview(1));
        Assert.Equal("+125%", fixedBonus.Preview(5));
        Assert.Equal("Fixed bonus once learned", SkillEditorPanel.FixedMode);
        Assert.Equal("Bonus per skill level", SkillEditorPanel.PerLevelMode);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private sealed class Registration : IModRegistration
    {
        public Func<ModCommandContext, ModCommandReply>? Handler { get; private set; }
        public IModServices Services => throw new NotSupportedException();

        public void Command(string name, long requiredRoles, Func<ModCommandContext, ModCommandReply> handler) => Handler = handler;

        public void On(ModEventKind kind, Action<ModEvent> handler) { }
    }
}
