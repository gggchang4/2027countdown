# Editions

Each edition has its own folder, executable, settings file and version tag. Keep the clock, calendar math and time sync in [shared](../shared/) so all editions count down to the same instant.

| Edition | Build and test | Tag pattern |
| --- | --- | --- |
| [Claude](claude/) | `.\build.ps1 -Edition claude -Test` | `claude-vX.Y.Z` |

For a new edition, add a folder under `editions/` with its source, assets, manifest, preview and tests. Add its name to the build script, use a distinct application mutex and settings path, and tag releases separately.
