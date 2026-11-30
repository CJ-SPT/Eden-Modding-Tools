using System.ComponentModel;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools;

public sealed partial class ClientReferencePanel : UserControl
{
    private ClientReference? reference;
    private IReadOnlyList<ClientReferenceRoute> routes = [];
    private int selectionVersion;

    public ClientReferencePanel() => InitializeComponent();

    internal void UseExport(string path)
    {
        string export = Path.GetFullPath(path);
        SourceRoot.Text = export;
        string inventory = Path.Combine(export, ClientReference.InventoryFileName);
        InventoryPath.Text = File.Exists(inventory) ? inventory : null;
        ClearResults();
        ReferenceMessage.Text = "Export selected. Enter a service or method to find its callers.";
    }

    private async void ChooseInventory(object? sender, RoutedEventArgs args)
    {
        var files = await TopLevel
            .GetTopLevel(this)!
            .StorageProvider.OpenFilePickerAsync(
                new() { Title = "Eden route inventory", FileTypeFilter = [new("JSON inventory") { Patterns = ["*.json"] }] }
            );
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            InventoryPath.Text = path;
        }
    }

    private async void ChooseSourceRoot(object? sender, RoutedEventArgs args)
    {
        if (await ChooseFolder("Client Python source export") is { } path)
        {
            UseExport(path);
        }
    }

    private async void ChooseEdenRoot(object? sender, RoutedEventArgs args)
    {
        if (await ChooseFolder("Eden checkout") is { } path)
        {
            EdenRoot.Text = path;
            if (string.IsNullOrWhiteSpace(InventoryPath.Text))
            {
                InventoryPath.Text = Path.Combine(path, "docs", "client-routes", "routes.json");
            }
        }
    }

    private async Task<string?> ChooseFolder(string title)
    {
        var folders = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFolderPickerAsync(new() { Title = title });
        return folders.FirstOrDefault()?.TryGetLocalPath();
    }

    private async void SearchClicked(object? sender, RoutedEventArgs args) => await Search();

    private async void SearchOnEnter(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter)
        {
            args.Handled = true;
            await Search();
        }
    }

    private async Task Search()
    {
        if (!SearchControls.IsEnabled)
        {
            return;
        }
        ClearResults();
        string query = RouteQuery.Text?.Trim() ?? "";
        if (query.Length == 0)
        {
            ReferenceMessage.Text = "Enter a service, method, or service.method.";
            return;
        }

        string? inventory = InventoryPath.Text?.Trim();
        string? export = SourceRoot.Text?.Trim();
        string? eden = EdenRoot.Text?.Trim();
        SearchControls.IsEnabled = false;
        ReferenceMessage.Text = "Searching the client route inventory…";
        try
        {
            reference = await Task.Run(() =>
            {
                if (string.IsNullOrEmpty(inventory))
                {
                    string? exported = string.IsNullOrEmpty(export) ? null : Path.Combine(export, ClientReference.InventoryFileName);
                    inventory = exported is not null && File.Exists(exported) ? exported : ClientReference.BundledInventoryPath;
                }
                return ClientReference.Load(inventory, export, eden);
            });
            routes = reference.Search(query);
            string revision = reference.EdenRevision[..Math.Min(reference.EdenRevision.Length, 7)];
            ToolTip.SetTip(ReferenceMessage, $"Eden audit revision {reference.EdenRevision}\nArchive SHA-256 {reference.ArchiveSha256}");
            ReferenceMessage.Text =
                routes.Count == 0
                    ? $"No matching routes in build {reference.ClientBuild}. The inventory includes statically detected calls."
                    : $"{routes.Count:N0} matching · Client build {reference.ClientBuild} · Eden audit {revision}";
            MatchingRoutes.ItemsSource = routes.Select(route => route.Name).ToArray();
            MatchingRoutes.SelectedIndex = routes.Count > 0 ? 0 : -1;
        }
        catch (Exception error)
            when (error is IOException or InvalidDataException or JsonException or ArgumentException or UnauthorizedAccessException)
        {
            ReferenceMessage.Text = error.Message;
        }
        finally
        {
            SearchControls.IsEnabled = true;
        }
    }

    private void ClearResults()
    {
        routes = [];
        MatchingRoutes.SelectedIndex = -1;
        MatchingRoutes.ItemsSource = null;
        RouteDetails.Children.Clear();
    }

    private async void ShowSelectedRoute(object? sender, SelectionChangedEventArgs args)
    {
        int version = ++selectionVersion;
        RouteDetails.Children.Clear();
        int index = MatchingRoutes.SelectedIndex;
        if (reference is not { } current || index < 0 || index >= routes.Count)
        {
            return;
        }

        var route = routes[index];
        AddHeading(route.Name);
        RouteDetails.Children.Add(
            Label(
                route.Status switch
                {
                    "handler-candidate" => "Handler candidate · static match",
                    "compatibility-review" => "Compatibility route · review needed",
                    "no-handler-found" => "No handler found in the static audit",
                    _ => route.Status,
                }
            )
        );

        AddHeading("Client callers");
        foreach (var site in route.ClientSites)
        {
            RouteDetails.Children.Add(Label($"{site.Module}\n{site.Function} · bytecode offset {site.Offset}"));
            if (current.ResolveClientSource(site) is { } path)
            {
                AddSourceButton("View reconstructed Python", path);
            }
            else if (current.ResolveClientBytecode(site) is { } bytecode)
            {
                RouteDetails.Children.Add(Label($"Bytecode fallback · {bytecode}"));
            }
        }

        if (route.ServerCandidates.Count > 0)
        {
            AddHeading("Eden candidates");
            foreach (string candidate in route.ServerCandidates)
            {
                RouteDetails.Children.Add(Label(candidate));
                if (current.ResolveEdenPath(candidate) is { } path)
                {
                    AddSourceButton("View Eden source", path);
                }
            }
        }

        try
        {
            var tests = await Task.Run(() => current.FindTestReferences(route));
            if (version != selectionVersion || tests.Count == 0)
            {
                return;
            }
            AddHeading("Literal test references");
            foreach (var test in tests)
            {
                RouteDetails.Children.Add(Label($"{test.RelativePath}:{test.Line}"));
                if (current.ResolveEdenPath(test.RelativePath) is { } path)
                {
                    AddSourceButton("View test call", path, test.Line);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (version == selectionVersion)
            {
                RouteDetails.Children.Add(Label("Could not read Eden test references. " + error.Message));
            }
        }
    }

    private void AddHeading(string text) => RouteDetails.Children.Add(new TextBlock { Text = text, FontWeight = FontWeight.SemiBold });

    private static SelectableTextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    private void AddSourceButton(string label, string path, int? line = null)
    {
        var button = new Button { Content = label };
        ToolTip.SetTip(button, path);
        button.Click += async (_, _) => await Preview(path, line);
        RouteDetails.Children.Add(button);
    }

    private async Task Preview(string path, int? line)
    {
        try
        {
            string text = await File.ReadAllTextAsync(path);
            if (TopLevel.GetTopLevel(this) is not Window owner)
            {
                return;
            }
            if (line is int targetLine)
            {
                string[] lines = text.ReplaceLineEndings("\n").Split('\n');
                int start = Math.Max(1, targetLine - 10);
                text = string.Join(
                    Environment.NewLine,
                    lines.Skip(start - 1).Take(21).Select((value, index) => $"{start + index, 5}  {value}")
                );
            }
            var preview = new TextBox
            {
                Text = text,
                IsReadOnly = true,
                AcceptsReturn = true,
                FontFamily = FontFamily.Parse("Cascadia Mono, Consolas, monospace"),
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(preview, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
            new Window
            {
                Title = line is int number ? $"{path}:{number}" : path,
                Width = 880,
                Height = 620,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = preview,
            }.Show(owner);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ReferenceMessage.Text = error.Message;
        }
    }
}
