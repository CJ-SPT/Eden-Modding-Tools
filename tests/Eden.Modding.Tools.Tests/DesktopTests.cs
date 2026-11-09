using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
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
