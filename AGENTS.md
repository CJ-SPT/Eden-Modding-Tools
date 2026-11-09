# Eden Modding Tools contributor guide

Keep the solution at this repository root. Use the pinned .NET SDK and match Eden's four-space C#,
two-space project/XAML/JSON, file-scoped namespace and 140-character authored code conventions.
CSharpier 1.3.0 owns formatting. Keep portable project/build logic in Core, the desktop app in
Eden.Modding.Tools and command-line orchestration in Cli. Consume versioned Eden packages from
the bundled local feed; never add sibling-checkout project references.

Perform automated testing only, including Avalonia headless tests. Do not launch the game or use
Computer Use unless explicitly requested. Restore tools, restore/build the solution, run affected
tests, then run tools/Format.ps1 -Check. Keep client files, catalogs, credentials and user projects
outside version control. Commit verified code and documentation together and verify pushed commits.
