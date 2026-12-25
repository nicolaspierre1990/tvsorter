# Installer and updates

TVSorter is installed and updated with [Velopack](https://velopack.io).

## Building the installer

```powershell
.\build\pack.ps1                  # version from TVSorter.Ui.csproj
.\build\pack.ps1 -Version 2.1.0   # an explicit version
.\build\pack.ps1 -Clean           # empty artifacts\releases first, to pack a version again
```

The script restores the `vpk` tool (pinned in `dotnet-tools.json`), publishes the application and
the command line tool as self-contained win-x64 builds, and packs them into `artifacts\releases`:

| File | What it is |
| --- | --- |
| `TVSorterApp-win-Setup.exe` | The installer. |
| `TVSorterApp-win-Portable.zip` | The same files without an installer. |
| `TVSorterApp-<version>-full.nupkg`, `RELEASES`, `releases.win.json`, `assets.win.json` | What an installed copy reads to update itself. |

The installer is not code signed, so Windows SmartScreen warns about it on first run.

### The TheTVDB API key

The key is not in the repository, the script writes it into the published `appsettings.json`. It
takes it from, in this order:

1. the parameter `-TvdbApiKey`,
2. the environment variable `TVDB_API_KEY`,
3. `src\TVSorter.Ui\appsettings.Local.json`, the file a developer keeps their own key in.

Without a key the script stops. The release job sets the environment variable from the
repository secret `TVDB_API_KEY` (GitHub: Settings, Secrets and variables, Actions).

The key is still inside the installer, in a readable file: the application needs it to talk to
TheTVDB. The secret keeps it out of the source, not out of the hands of who installs it.

## What the installer does

- Installs for the current user into `%LocalAppData%\TVSorterApp`, no administrator rights needed.
- Adds a Start Menu and a Desktop shortcut, and an entry in Apps & features to uninstall.
- Includes .NET, the target machine needs nothing installed.
- Installs `TVSorterCmd.exe` next to the application, in `%LocalAppData%\TVSorterApp\current`.

## Where the data is

The database, the show images and the logs are in `%LocalAppData%\TVSorter`, in `Data`, `Images`
and `logs`. That is a different folder from the one with the program files, so an update and an
uninstall leave the data alone. Delete the folder by hand to remove it.

A version from before the installer kept its database and images next to the executable. The first
time a copy starts and finds no database in the data folder, it copies those over. The old files
are left where they were.

Set the environment variable `TVSORTER_DATA_DIR` to use another folder, for a portable copy or to
try something without touching the real data.

## Publishing an update

An installed copy checks the GitHub releases of the repository in `updates:repositoryUrl` of
`appsettings.json` when it starts. If there is a newer version it asks before it downloads it and
restarts. A copy that was not installed by the installer, such as a debug build, doesn't check.

Help, Check for Updates does the same check on request, and also says when there is no update or
why the check failed.

Push a tag such as `2.1.0`. The release job of the CI workflow (`.github/workflows/ci.yml`) waits for the tests,
runs `build\pack.ps1` for version 2.1.0 and creates a draft GitHub release with the files attached.
Publish the draft to make it the update. The workflow builds full packages only, no delta against
the previous version.

By hand:

1. Run `.\build\pack.ps1 -Version 2.1.0`. Keep the previous files in `artifacts\releases`, so a
   delta package is made as well.
2. Create a GitHub release tagged `2.1.0` and attach every file in `artifacts\releases`.
