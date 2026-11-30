using System.Diagnostics;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools;

public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? clientExportCancellation;

    public MainViewModel Model { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = Model;
        RenderSkill();
        Closing += (_, args) =>
        {
            if (Model.Dirty || Model.Busy)
            {
                args.Cancel = true;
                Model.Message = "Save or discard the skill draft and wait for active work before closing.";
            }
        };
    }

    private void DragWindow(object? sender, PointerPressedEventArgs args)
    {
        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (args.ClickCount == 2)
        {
            ToggleMaximize(sender, args);
            return;
        }

        BeginMoveDrag(args);
    }

    private void Minimize(object? sender, RoutedEventArgs args) => WindowState = WindowState.Minimized;

    private void ToggleMaximize(object? sender, RoutedEventArgs args) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseWindow(object? sender, RoutedEventArgs args) => Close();

    private void Act(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
            when (error is IOException or InvalidDataException or InvalidOperationException or JsonException or ArgumentException)
        {
            Model.Message = error.Message;
            Model.Diagnostics = error.ToString();
        }
    }

    private async void ChooseProjectFolder(object? sender, RoutedEventArgs args)
    {
        var selected = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Project folder", AllowMultiple = false });
        if (selected.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            Model.ProjectDirectory = path;
        }
    }

    private async void ChooseReference(object? sender, RoutedEventArgs args)
    {
        var selected = await StorageProvider.OpenFilePickerAsync(new() { Title = "Eden catalog reference", AllowMultiple = false });
        if (selected.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            Model.ReferencePath = path;
        }
    }

    private void CreateProject(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.EnsureSavedDraft();
            var project = ProjectGenerator.Create(
                Model.ProjectDirectory,
                Model.ModId,
                Model.ReferencePath,
                (ProjectTemplate)ProjectTemplateChoice.SelectedIndex
            );
            Model.Load(project);
            RenderSkill();
        });

    private async void OpenProject(object? sender, RoutedEventArgs args)
    {
        if (Model.Dirty)
        {
            Model.Message = "Save or discard the current skill draft before opening another project.";
            return;
        }
        var selected = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Open mod project folder", AllowMultiple = false });
        if (selected.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            Act(() =>
            {
                Model.Load(ModProject.Open(path));
                RenderSkill();
            });
        }
    }

    private void SaveProject(object? sender, RoutedEventArgs args) => Act(ApplyMetadata);

    private void ApplyMetadata()
    {
        var project = Model.Project ?? throw new InvalidOperationException("Open a project first.");
        var manifest = project.Document.Manifest with
        {
            Name = Model.ModName,
            Version = Model.ModVersion,
            Dependencies = JsonSerializer.Deserialize<ModDependency[]>(Model.Dependencies, ModFormat.Json) ?? [],
            Overrides = JsonSerializer.Deserialize<string[]>(Model.Overrides, ModFormat.Json) ?? [],
        };
        ModPackages.Validate(manifest);
        project.Document.Manifest = manifest;
        project.Save();
        Model.Message = "Project saved.";
    }

    private void ValidateProject(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.EnsureSavedDraft();
            ApplyMetadata();
            Model.Project!.Validate();
            Model.Message = "Project validation passed.";
            Model.Diagnostics = "Project metadata and skill rules are valid. Build checks C# compilation and archive contents.";
        });

    private async void BuildProject(object? sender, RoutedEventArgs args)
    {
        if (Model.Busy)
        {
            return;
        }
        bool ready = false;
        Act(() =>
        {
            Model.EnsureSavedDraft();
            ApplyMetadata();
            ready = true;
        });
        if (!ready || Model.Project is null || Model.Dirty)
        {
            return;
        }
        Model.Busy = true;
        try
        {
            var result = await ProjectBuilder.Build(Model.Project, Model.DebugSymbols);
            Model.Diagnostics = string.Join(Environment.NewLine, result.Diagnostics);
            Model.Message = "Built " + result.Archive;
        }
        catch (Exception error)
        {
            Model.Diagnostics = error.ToString();
            Model.Message = "Build failed: " + error.Message;
        }
        finally
        {
            Model.Busy = false;
        }
    }

    private void SkillSelected(object? sender, SelectionChangedEventArgs args)
    {
        if (SkillList.SelectedItem is SkillBrowserItem selected)
        {
            Act(() =>
            {
                Model.Select(selected.TypeId);
                RenderSkill();
            });
        }
    }

    private void NewSkill(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.NewSkill(false);
            RenderSkill();
        });

    private void CopySkill(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.NewSkill(true);
            RenderSkill();
        });

    private void SaveSkill(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.SaveSkill();
            RenderSkill();
        });

    private void DiscardSkill(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.Discard();
            RenderSkill();
        });

    private void RestoreSkill(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.EnsureSavedDraft();
            if (Model.Project is { } project && Model.Selected is { } selected)
            {
                project.Restore(project.Document.Generation, selected.Definition.TypeId, null);
                Model.Select(selected.Definition.TypeId);
                Model.RefreshSkills();
                RenderSkill();
            }
        });

    private void RetireSkill(object? sender, RoutedEventArgs args) =>
        Act(() =>
        {
            Model.EnsureSavedDraft();
            if (Model.Project is { } project && Model.Selected is { UserCreated: true } selected)
            {
                project.Retire(project.Document.Generation, selected.Definition.TypeId);
                Model.Select(selected.Definition.TypeId);
                Model.RefreshSkills();
                RenderSkill();
            }
            else
            {
                Model.Message = "Only custom skills can be retired.";
            }
        });

    private void RenderSkill()
    {
        SkillEditor.Children.Clear();
        if (Model.Draft is not { } form || Model.Project is not { } project)
        {
            SkillEditor.Children.Add(
                new TextBlock
                {
                    Classes = { "muted" },
                    Text = "Select a skill or create a new one.",
                    TextWrapping = TextWrapping.Wrap,
                }
            );
            return;
        }
        SkillEditor.Children.Add(SkillEditorPanel.Build(form, project, Model.Selected?.CanEditBonuses ?? true, () => Model.Dirty = true));
        var history = project.Document.History.Where(value => value.TypeId == form.TypeId).OrderByDescending(value => value.Id).ToArray();
        if (history.Length > 0)
        {
            SkillEditor.Children.Add(new TextBlock { Text = "Revision history", Classes = { "heading" } });
            foreach (var revision in history)
            {
                var button = new Button
                {
                    Content = new TextBlock
                    {
                        Text = $"Restore #{revision.Id} — {revision.Operation} — {revision.CreatedAt:g}",
                        TextWrapping = TextWrapping.Wrap,
                    },
                };
                button.Click += (_, _) =>
                    Act(() =>
                    {
                        Model.EnsureSavedDraft();
                        project.Restore(project.Document.Generation, form.TypeId, revision.Id);
                        Model.Select(form.TypeId);
                        Model.RefreshSkills();
                        RenderSkill();
                    });
                SkillEditor.Children.Add(button);
            }
        }
    }

    private void OpenSolution(object? sender, RoutedEventArgs args) => OpenExternal("Mod.slnx");

    private void OpenFolder(object? sender, RoutedEventArgs args) => OpenExternal("");

    private void OpenClientFolder(object? sender, RoutedEventArgs args) => OpenExternal("client");

    private async void ChooseClientArchive(object? sender, RoutedEventArgs args)
    {
        var files = await StorageProvider.OpenFilePickerAsync(
            new() { Title = "Original client archive", FileTypeFilter = [new("CCP archive") { Patterns = ["*.ccp"] }] }
        );
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            ClientArchivePath.Text = path;
        }
    }

    private async void ChooseClientSourceParent(object? sender, RoutedEventArgs args)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Parent folder for the client source export" });
        if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            ClientSourceOutput.Text = Path.Combine(path, "client-source-3662168");
        }
    }

    private async void ExportClientSource(object? sender, RoutedEventArgs args)
    {
        if (Model.Busy)
        {
            return;
        }
        Model.Busy = true;
        using CancellationTokenSource cancellation = new();
        clientExportCancellation = cancellation;
        CancelClientExportButton.IsVisible = true;
        Model.Message = "Opening the original client archive…";
        try
        {
            string output = ClientSourceOutput.Text?.Trim() ?? "";
            await ClientSourceExporter.Export(
                ClientArchivePath.Text?.Trim() ?? "",
                output,
                ClientModuleGlob.Text?.Trim(),
                line => Model.Message = line,
                cancellation.Token
            );
            Model.Diagnostics = Model.Message;
            ClientReferenceView.UseExport(output);
            Workspace.SelectedItem = ClientReferenceTab;
        }
        catch (OperationCanceledException)
        {
            Model.Message = "Export canceled. The output folder may contain a partial export.";
            Model.Diagnostics = Model.Message;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException)
        {
            Model.Message = error.Message;
            Model.Diagnostics = error.ToString();
        }
        finally
        {
            clientExportCancellation = null;
            CancelClientExportButton.IsVisible = false;
            Model.Busy = false;
        }
    }

    private void CancelClientExport(object? sender, RoutedEventArgs args) => clientExportCancellation?.Cancel();

    private void OpenExternal(string relative) =>
        Act(() =>
        {
            string directory = Model.Project?.DirectoryPath ?? throw new InvalidOperationException("Open a project first.");
            string path = Path.Combine(directory, relative);
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                throw new IOException("This project does not contain " + relative);
            }
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        });
}
