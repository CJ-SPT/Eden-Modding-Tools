# SDK validation history

## Initial SDK validation

Automated validation: build with zero warnings/errors; four focused tests passed, covering generated C# project
compilation, API loading, reproducible packages, debug symbols, offline persistence/history, stale-save rejection,
logical prerequisites and explicit bonus modes. The Avalonia headless case checks bindings, draft retention and
mode explanations. The final focused run took four seconds; the preceding build took 1.54 seconds. Formatting passed.

Live acceptance: Not performed; agent client testing is disabled. Desktop and native-client rendering are unverified.

Optional maintainer checks: inspect the desktop forms at your preferred scaling and confirm the two bonus modes read clearly.

## Final SDK cutover

The bundled feed now uses Eden.Modding `1.0.0-preview.3` and Eden.Gameplay `1.0.0-preview.2`. Generated projects
reference that supported API without sibling checkouts. Client-only examples open a local mod window; Combined
examples additionally call their generated C# server command.

Automated validation: five focused project/headless tests passed without skips in three seconds; zero-warning
builds, formatting verification and Windows desktop/CLI publication passed. The generated-project tests compile
and load the actual C# output, verify deterministic packages and optional symbols, and cover offline history,
stale saves, prerequisites, client-only templates, retained drafts and explicit fixed/per-level bonus previews.
The complete cross-repository cutover passed 122 affected Eden tests and 62 affected Launcher tests as documented
in their repositories. The full Eden .NET suite was not requested or run.

Live acceptance: Not performed; agent client testing is disabled. Desktop and native-client rendering remain unverified.

Optional maintainer checks: inspect the SDK at preferred display scaling, then inspect the example's native menu/window
and hello command after host activation.

## Coordinated SDK icon

Icon automated validation (November 9, 2026): SVG/PNG/ICO exports, transparency, all nine ICO sizes and
copy equality passed; Windows extracted the embedded executable icon. Tool/solution restore, zero-warning
solution build (2.49 seconds) and formatting passed. The exact filter
`FullyQualifiedName=Eden.Modding.Tools.Tests.DesktopTests.MainWindowAndSkillEditorKeepDraftsAndExplainBonusModes`
passed (one case, 656-millisecond runner duration). The full suite was not run.

Icon live acceptance: Not performed; agent client testing is disabled.

Icon optional maintainer checks: inspect the rebuilt executable, taskbar and SDK header at your display scaling.
