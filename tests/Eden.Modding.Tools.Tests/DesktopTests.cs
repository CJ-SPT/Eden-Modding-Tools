using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Eden.Modding.Tools.Core;

[assembly: AvaloniaTestApplication(typeof(Eden.Modding.Tools.Tests.TestAppBuilder))]

namespace Eden.Modding.Tools.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new());
}

public sealed class DesktopTests
{
    [AvaloniaFact]
    public void WorkspaceRailOpensEveryPageAtMinimumWindowSize()
    {
        MainWindow window = new();
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        window.Show();
        try
        {
            var workspace = window.FindControl<TabControl>("Workspace")!;
            Assert.Equal(0, workspace.SelectedIndex);
            string[] headings =
            [
                "New project",
                "SKILL CATALOG",
                "C# server mod",
                "Python client extension",
                "Client reference",
                "Exact dependencies",
                "Validation & build",
            ];
            for (int index = 0; index < headings.Length; index++)
            {
                var page = Assert.IsType<TabItem>(workspace.Items[index]);
                var center = new Point(page.Bounds.Width / 2, page.Bounds.Height / 2);
                var position = page.TranslatePoint(center, window);
                Assert.NotNull(position);
                window.MouseDown(position.Value, MouseButton.Left);
                window.MouseUp(position.Value, MouseButton.Left);

                Assert.Equal(index, workspace.SelectedIndex);
                Assert.Contains(
                    window.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.IsEffectivelyVisible && text.Text == headings[index]
                );
                if (Equals(page.Header, "Client Code"))
                {
                    var export = window.FindControl<Button>("ExportClientSourceButton")!;
                    Assert.True(export.IsEffectivelyVisible);
                    export.RaiseEvent(new(Avalonia.Controls.Button.ClickEvent));
                    Assert.Contains("Choose an original client archive", window.Model.Message);
                    Assert.False(window.Model.Busy);
                    Assert.False(window.FindControl<Button>("CancelClientExportButton")!.IsVisible);
                }
            }

            window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
            Assert.Equal(headings.Length - 2, workspace.SelectedIndex);

            window.Model.Busy = true;
            Assert.False(workspace.IsEnabled);
            window.Model.Busy = false;
            Assert.True(workspace.IsEnabled);
        }
        finally
        {
            window.Model.Busy = false;
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ClientReferenceSearchShowsCallerOffsetAndSourceButton()
    {
        string root = Directory.CreateTempSubdirectory("eden-reference-panel-").FullName;
        MainWindow window = new();
        try
        {
            const string archiveHash = "37fb2af4fa0ec5c8fa320f34cd28c8b7dbf4917418336b38cba20a7860db0368";
            string export = Directory.CreateDirectory(Path.Combine(root, "export")).FullName;
            File.WriteAllText(Path.Combine(export, "report.json"), $$"""{"clientBuild":3662168,"archiveSha256":"{{archiveHash}}"}""");
            string source = Directory.CreateDirectory(Path.Combine(export, "source/eve/client/script/ui/services")).FullName;
            File.WriteAllText(Path.Combine(source, "marketsvc.py"), "# reconstructed source");

            window.Show();
            var workspace = window.FindControl<TabControl>("Workspace")!;
            workspace.SelectedItem = workspace.Items.OfType<TabItem>().Single(item => Equals(item.Header, "Client Reference"));
            var panel = Assert.IsType<ClientReferencePanel>(Assert.IsType<TabItem>(workspace.SelectedItem).Content);
            panel.FindControl<TextBox>("SourceRoot")!.Text = export;
            panel.FindControl<TextBox>("RouteQuery")!.Text = "MARKETPROXY.getorders";
            var details = panel.FindControl<StackPanel>("RouteDetails")!;
            var search = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            panel.FindControl<TextBlock>("ReferenceMessage")!.PropertyChanged += (_, args) =>
            {
                if (
                    args.Property == TextBlock.TextProperty
                    && args.NewValue is string value
                    && value != "Searching the client route inventory…"
                )
                {
                    search.TrySetResult();
                }
            };

            panel.FindControl<Button>("SearchRoutesButton")!.RaiseEvent(new(Button.ClickEvent));
            await search.Task.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal("marketProxy.GetOrders", panel.FindControl<ListBox>("MatchingRoutes")!.SelectedItem);
            Assert.Contains(details.Children.OfType<SelectableTextBlock>(), item => item.Text!.Contains("bytecode offset 91"));
            Assert.Contains(details.Children.OfType<Button>(), item => Equals(item.Content, "View reconstructed Python"));
        }
        finally
        {
            window.Close();
            Directory.Delete(root, recursive: true);
        }
    }

    [AvaloniaFact]
    public void MainWindowAndSkillEditorKeepDraftsAndExplainBonusModes()
    {
        using ProjectTests fixture = new();
        var project = fixture.Create(ProjectTemplate.Skills);
        MainWindow window = new();
        window.Show();
        window.Model.Load(project);
        window.Model.Select(3300);
        window.Model.NewSkill(true);
        window.Model.Draft!.Name = "Unsaved custom";
        Assert.Throws<InvalidOperationException>(() => window.Model.Select(3300));
        Assert.Equal("Unsaved custom", window.Model.Draft.Name);
        var panel = SkillEditorPanel.Build(window.Model.Draft, project, true, () => window.Model.Dirty = true);
        var text = string.Join(" ", panel.GetLogicalDescendants().OfType<TextBlock>().Select(value => value.Text));
        Assert.Contains("Fixed bonus once learned", text);
        Assert.Contains("Bonus per skill level", text);
        window.Model.Discard();
        window.Close();
    }
}
