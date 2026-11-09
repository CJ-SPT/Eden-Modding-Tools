using System.Collections.Immutable;
using System.Text.Json;
using Eden.Gameplay.Skills;

namespace Eden.Modding.Tools.Core;

public sealed class ModProject
{
    public string DirectoryPath { get; }
    public ModProjectDocument Document { get; }
    public ModReference Reference { get; }
    private readonly IReadOnlyDictionary<int, SkillDefinition> _originals;
    private long _loadedGeneration;

    public ModProject(string directory, ModProjectDocument document, ModReference reference)
    {
        DirectoryPath = Path.GetFullPath(directory);
        Document = document;
        _loadedGeneration = document.Generation;
        Reference = reference;
        if (
            document.FormatVersion != ModFormat.Version
            || reference.FormatVersion != ModFormat.Version
            || reference.ClientBuild != ModFormat.ClientBuild
            || document.Manifest.CatalogFingerprint != reference.CatalogFingerprint
        )
        {
            throw new InvalidDataException("The project requires its matching versioned catalog reference.");
        }
        _originals = reference.Skills.ToDictionary(value => value.TypeId);
    }

    public static ModProject Open(string directory)
    {
        var document =
            JsonSerializer.Deserialize<ModProjectDocument>(File.ReadAllText(Path.Combine(directory, "project.json")), ModFormat.Json)
            ?? throw new InvalidDataException("Empty project.");
        var reference =
            JsonSerializer.Deserialize<ModReference>(File.ReadAllText(Path.Combine(directory, "reference.json")), ModFormat.Json)
            ?? throw new InvalidDataException("Empty catalog reference.");
        return new(directory, document, reference);
    }

    public void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        string path = Path.Combine(DirectoryPath, "project.json");
        if (File.Exists(path))
        {
            long saved = JsonSerializer.Deserialize<ModProjectDocument>(File.ReadAllText(path), ModFormat.Json)!.Generation;
            if (saved != _loadedGeneration)
            {
                throw new InvalidOperationException("The project changed in another editor. Reopen it; your draft has been kept.");
            }
            if (Document.Generation == _loadedGeneration)
            {
                Document.Generation++;
            }
        }
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(Document, ModFormat.Json));
        File.Move(path + ".tmp", path, overwrite: true);
        _loadedGeneration = Document.Generation;
    }

    public SkillEditorSnapshot Snapshot()
    {
        var edits = Document.Skills.ToDictionary(value => value.Definition.TypeId);
        return new(
            Document.Generation,
            Reference.CatalogFingerprint,
            _originals
                .Keys.Union(edits.Keys)
                .Order()
                .Select(id =>
                {
                    var original = _originals.GetValueOrDefault(id);
                    var edit = edits.GetValueOrDefault(id);
                    return new SkillEditorEntry(
                        edit?.Definition ?? original!,
                        original,
                        original is null,
                        edit?.Retired ?? false,
                        Document.History.LastOrDefault(value => value.TypeId == id)?.Id ?? 0
                    );
                })
                .ToImmutableArray()
        );
    }

    public SkillEditorEntry SaveSkill(long generation, SkillDefinition definition, bool create = false)
    {
        CheckGeneration(generation);
        definition = SkillDefinitionValidation.Normalize(definition);
        if (create)
        {
            definition = definition with { TypeId = Document.NextTypeId };
        }
        var snapshot = Snapshot();
        if (!create && !snapshot.Skills.Any(value => value.Definition.TypeId == definition.TypeId))
        {
            throw new InvalidDataException("Unknown skill.");
        }
        var definitions = snapshot
            .Skills.Where(value => !value.Deleted)
            .ToDictionary(value => value.Definition.TypeId, value => value.Definition);
        definitions[definition.TypeId] = definition;
        SkillDefinitionValidation.Validate(definition, definitions, _originals, Reference.Choices);
        string id =
            Document.Skills.FirstOrDefault(value => value.Definition.TypeId == definition.TypeId)?.Id ?? "skill-" + definition.TypeId;
        string? replaces = _originals.ContainsKey(definition.TypeId) ? "catalog:" + definition.TypeId : null;
        var changed = new ModSkill(id, definition) { Replaces = replaces };
        Document.Skills.RemoveAll(value => value.Definition.TypeId == definition.TypeId);
        Document.Skills.Add(changed);
        if (create)
        {
            Document.NextTypeId = checked(definition.TypeId + 1);
        }
        if (replaces is not null && !Document.Manifest.Overrides.Contains(replaces))
        {
            Document.Manifest = Document.Manifest with { Overrides = [.. Document.Manifest.Overrides, replaces] };
        }
        Record(definition, create ? "Created" : "Saved");
        Save();
        return Snapshot().Skills.Single(value => value.Definition.TypeId == definition.TypeId);
    }

    public void Retire(long generation, int typeId)
    {
        CheckGeneration(generation);
        if (_originals.ContainsKey(typeId))
        {
            throw new InvalidDataException("Only custom skills can be removed.");
        }
        var skill = Document.Skills.Single(value => value.Definition.TypeId == typeId);
        if (Snapshot().Skills.Any(value => !value.Deleted && value.Definition.Prerequisites.Any(required => required.TypeId == typeId)))
        {
            throw new InvalidDataException("Another current skill requires this skill.");
        }
        Document.Skills[Document.Skills.IndexOf(skill)] = skill with { Retired = true };
        Record(skill.Definition, "Deleted");
        Save();
    }

    public SkillEditorEntry Restore(long generation, int typeId, long? revision)
    {
        CheckGeneration(generation);
        var definition = revision is { } id
            ? Document.History.Single(value => value.Id == id && value.TypeId == typeId).Definition
            : _originals.GetValueOrDefault(typeId) ?? throw new InvalidDataException("Custom skills have no original definition.");
        return SaveSkill(generation, definition);
    }

    public IReadOnlyList<ModSkill> Payload()
    {
        var custom = Document.Skills.Where(value => value.Replaces is null).ToDictionary(value => value.Definition.TypeId);
        return Document
            .Skills.Select(skill =>
                skill with
                {
                    Definition = skill.Definition with
                    {
                        TypeId = skill.Replaces is null ? 0 : skill.Definition.TypeId,
                        Prerequisites = skill.Definition.Prerequisites.Where(value => !custom.ContainsKey(value.TypeId)).ToImmutableArray(),
                    },
                    Requirements = skill
                        .Definition.Prerequisites.Where(value => custom.ContainsKey(value.TypeId))
                        .Select(value => new ModPrerequisite(Document.Manifest.Id + ":" + custom[value.TypeId].Id, value.Level))
                        .ToArray(),
                }
            )
            .ToArray();
    }

    public void Validate()
    {
        ModPackages.Validate(Document.Manifest);
        var snapshot = Snapshot();
        var definitions = snapshot.Skills.ToDictionary(value => value.Definition.TypeId, value => value.Definition);
        foreach (var skill in Document.Skills.Where(value => !value.Retired))
        {
            SkillDefinitionValidation.Validate(skill.Definition, definitions, _originals, Reference.Choices);
            if (
                skill.Definition.Prerequisites.Any(value =>
                    Document.Skills.Any(other => other.Retired && other.Definition.TypeId == value.TypeId)
                )
            )
            {
                throw new InvalidDataException("A current skill requires a retired skill.");
            }
        }
    }

    private void CheckGeneration(long generation)
    {
        var path = Path.Combine(DirectoryPath, "project.json");
        long saved = File.Exists(path)
            ? JsonSerializer.Deserialize<ModProjectDocument>(File.ReadAllText(path), ModFormat.Json)!.Generation
            : Document.Generation;
        if (generation != Document.Generation || generation != saved)
        {
            throw new InvalidOperationException("This project changed in another editor. Reopen it; your draft has been kept.");
        }
    }

    private void Record(SkillDefinition definition, string operation)
    {
        Document.Generation++;
        Document.History.Add(
            new(Document.Generation, definition.TypeId, Environment.UserName, DateTimeOffset.UtcNow, operation, definition)
        );
    }
}
