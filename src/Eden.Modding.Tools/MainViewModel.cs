using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Eden.Gameplay.Skills;
using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools;

public sealed record SkillBrowserItem(int TypeId, string Name, bool Retired)
{
    public override string ToString() => Name + (Retired ? " (retired)" : "");
}

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    private string _projectDirectory = "";

    [ObservableProperty]
    private string _referencePath = "";

    [ObservableProperty]
    private string _modId = "author.example";

    [ObservableProperty]
    private string _modName = "My Eden mod";

    [ObservableProperty]
    private string _modVersion = "1.0.0";

    [ObservableProperty]
    private string _message = "Create a project or open an existing project.json folder.";

    [ObservableProperty]
    private string _diagnostics = "";

    [ObservableProperty]
    private bool _busy;

    [ObservableProperty]
    private bool _dirty;

    [ObservableProperty]
    private bool _debugSymbols;

    [ObservableProperty]
    private string _search = "";

    [ObservableProperty]
    private string _dependencies = "[]";

    [ObservableProperty]
    private string _overrides = "[]";
    public ObservableCollection<SkillBrowserItem> Skills { get; } = [];
    public ModProject? Project { get; private set; }
    public SkillForm? Draft { get; private set; }
    public SkillEditorEntry? Selected { get; private set; }
    public bool Creating { get; private set; }
    public string DraftStatus => Dirty ? "Unsaved skill draft" : "Saved project — build and deploy to activate";

    partial void OnDirtyChanged(bool value) => OnPropertyChanged(nameof(DraftStatus));

    partial void OnSearchChanged(string value) => RefreshSkills();

    public void Load(ModProject project)
    {
        EnsureSavedDraft();
        Project = project;
        ProjectDirectory = project.DirectoryPath;
        ModId = project.Document.Manifest.Id;
        ModName = project.Document.Manifest.Name;
        ModVersion = project.Document.Manifest.Version;
        Dependencies = System.Text.Json.JsonSerializer.Serialize(project.Document.Manifest.Dependencies, ModFormat.Json);
        Overrides = System.Text.Json.JsonSerializer.Serialize(project.Document.Manifest.Overrides, ModFormat.Json);
        Selected = null;
        Draft = null;
        RefreshSkills();
        Message = "Opened " + ModName;
    }

    public void Select(int typeId)
    {
        EnsureSavedDraft();
        Selected = Project!.Snapshot().Skills.Single(value => value.Definition.TypeId == typeId);
        Draft = SkillForm.From(Selected.Definition);
        Creating = false;
        Dirty = false;
    }

    public void NewSkill(bool copy)
    {
        EnsureSavedDraft();
        var source = copy ? Selected?.Definition : Project?.Reference.Skills.FirstOrDefault();
        if (source is null)
        {
            throw new InvalidOperationException("Import a reference and select a skill first.");
        }
        Draft = SkillForm.From(
            source with
            {
                TypeId = 0,
                Name = copy ? source.Name + " copy" : "New skill",
                Effects = copy ? source.Effects : [],
                Attributes = copy ? source.Attributes : [],
            }
        );
        Selected = null;
        Creating = true;
        Dirty = true;
    }

    public void SaveSkill()
    {
        if (Project is null || Draft is null)
        {
            return;
        }
        Selected = Project.SaveSkill(Project.Document.Generation, Draft.Build(), Creating);
        Draft = SkillForm.From(Selected.Definition);
        Creating = false;
        Dirty = false;
        Overrides = System.Text.Json.JsonSerializer.Serialize(Project.Document.Manifest.Overrides, ModFormat.Json);
        RefreshSkills();
        Message = "Skill saved to the offline project. Build and deploy to activate it.";
    }

    public void Discard()
    {
        Draft = Selected is null ? null : SkillForm.From(Selected.Definition);
        Dirty = false;
        Creating = false;
    }

    public void RefreshSkills()
    {
        Skills.Clear();
        if (Project is null)
        {
            return;
        }
        var choices = Project
            .Snapshot()
            .Skills.Select(value => new SkillEditorOption(value.Definition.TypeId, value.Definition.Name, value.Definition.Description))
            .ToArray();
        var matches = SkillChoiceSearch.Find(choices, Search, null, resultLimit: null).Select(value => value.Id).ToHashSet();
        foreach (var skill in Project.Snapshot().Skills.Where(value => matches.Contains(value.Definition.TypeId)))
        {
            Skills.Add(new(skill.Definition.TypeId, skill.Definition.Name, skill.Deleted));
        }
    }

    public void EnsureSavedDraft()
    {
        if (Dirty)
        {
            throw new InvalidOperationException("Save or discard the current skill draft first. Your edits have been kept.");
        }
    }
}
