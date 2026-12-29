# Editions

Each edition keeps its UI, assets and preferences together. The clock code in [shared](../shared/) uses the same local New Year target on both platforms.

| Edition | Windows | macOS | Tag pattern |
| --- | --- | --- | --- |
| [Claude](claude/) | `.\build.ps1 -Edition claude -Package -Surface` | `bash build-macos.sh --test` | `claude-vX.Y.Z` |

For another edition, add a folder under `editions/`, keep the app identifier and settings separate, and use an edition-specific tag. Update the download links and screenshots when publishing a new version.

The [desktop workflow](../.github/workflows/claude.yml) builds the ZIPs and tests the extracted applications. The Apple silicon and Intel jobs run the same universal binary. Publish the tested ZIPs alongside their SHA-256 checksums in a GitHub release.
