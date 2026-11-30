using System.Text.RegularExpressions;

namespace Eden.Modding.Tools.Core;

public sealed record ClientReferenceTest(string RelativePath, int Line);

internal sealed partial class ClientReferenceTestIndex(Dictionary<(string Service, string Method), List<ClientReferenceTest>> references)
{
    internal static ClientReferenceTestIndex Load(string? edenRoot, IReadOnlyList<ClientReferenceRoute> routes)
    {
        Dictionary<(string Service, string Method), List<ClientReferenceTest>> references = [];
        string? testRoot = edenRoot is null ? null : Path.Combine(edenRoot, "tests", "Eden.Protocol.Tests");
        if (testRoot is null || !Directory.Exists(testRoot))
        {
            return new(references);
        }

        var knownRoutes = routes.Select(route => (route.Service, route.Method)).ToHashSet();
        EnumerationOptions enumeration = new() { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (string file in Directory.EnumerateFiles(testRoot, "*.cs", enumeration).Order(StringComparer.Ordinal))
        {
            if (Path.GetRelativePath(testRoot, file).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"))
            {
                continue;
            }
            string relative = Path.GetRelativePath(edenRoot!, file).Replace('\\', '/');
            string source = File.ReadAllText(file);
            int line = 1;
            int position = 0;
            foreach (Match match in LiteralRoute().Matches(source))
            {
                var key = (match.Groups[1].Value, match.Groups[2].Value);
                if (!knownRoutes.Contains(key))
                {
                    continue;
                }
                while (position < match.Index)
                {
                    if (source[position++] == '\n')
                    {
                        line++;
                    }
                }
                if (!references.TryGetValue(key, out var matches))
                {
                    matches = [];
                    references.Add(key, matches);
                }
                ClientReferenceTest reference = new(relative, line);
                if (matches.Count == 0 || matches[^1] != reference)
                {
                    matches.Add(reference);
                }
            }
        }
        return new(references);
    }

    internal IReadOnlyList<ClientReferenceTest> Find(string service, string method) =>
        references.TryGetValue((service, method), out var matches) ? matches : [];

    // Direct calls with literal service and method arguments provide source references for review.
    [GeneratedRegex(
        """
            \b(?:Call|CallWire|CallService)\s*\(\s*(?:\w+\s*,\s*)?"([@a-zA-Z_][@a-zA-Z_0-9.]*)"\s*,\s*"([a-zA-Z_][a-zA-Z_0-9.]*)"
            """
    )]
    private static partial Regex LiteralRoute();
}
