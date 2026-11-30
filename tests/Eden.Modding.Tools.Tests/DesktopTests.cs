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
