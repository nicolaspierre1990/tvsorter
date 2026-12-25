<p align="center">
  <img src="src/TVSorter.Ui/Assets/logo-color.png" alt="TVSorter" width="480">
</p>

<p align="center">
  <a href="https://github.com/nicolaspierre1990/tvsorter/actions/workflows/ci.yml"><img src="https://github.com/nicolaspierre1990/tvsorter/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="https://github.com/nicolaspierre1990/tvsorter/releases/latest"><img src="https://img.shields.io/github/v/release/nicolaspierre1990/tvsorter" alt="Latest release"></a>
</p>

# <img src="src/TVSorter.Ui/Assets/icon.png" alt="" width="28"> TVSorter

TVSorter sorts the episode files of TV shows. It scans a folder for video files, works out which
show and episode each file is, and moves or copies it into your library under a name you choose.
The show and episode data comes from [TheTVDB](https://thetvdb.com).

```
Downloads\alpha.show.s01e02.720p.avi   →   TV\Alpha Show\Season 1\Alpha.Show.S01E02.Episode.Two.avi
```

## What it does

- **Sorting**: scan the source folder, check the matches, set the show or the episode by hand
  where a file was not recognised, and sort. A file that is already in the destination is marked,
  and replacing it asks for confirmation.
- **Shows**: search TheTVDB, add shows, update their episodes, lock the ones that have ended, and
  give a show alternate names, its own destination folder or its own file name format.
- **Missing and duplicate episodes**: lists the episodes you have no file for and the ones you
  have more than once.
- **Settings**: source and destination folders, file extensions, the regular expressions that find
  the episode in a file name, and the output format, with a builder that shows an example.
- **Logs**: what was scanned, moved, renamed and skipped.
- **Command line**: the same scan, move, copy and update without the window, for a scheduled task.

## Install

Download `TVSorterApp-win-Setup.exe` from the
[latest release](https://github.com/nicolaspierre1990/tvsorter/releases/latest) and run it.

- Windows, 64-bit. .NET is included, nothing else to install.
- Installs for the current user, no administrator rights needed.
- The installer is not code signed, so Windows SmartScreen warns about it on first run.
- An installed copy checks for a newer release when it starts and asks before it updates.

Your database, show images and logs are kept in `%LocalAppData%\TVSorter`, apart from the program
files, so an update or an uninstall leaves them alone. See [docs/installer.md](docs/installer.md)
for the details.

## The output format

The name and folder of a sorted file are built from format codes:

| Code | Gives | Example |
| --- | --- | --- |
| `{FName}` | The folder name of the show | `Alpha Show` |
| `{SName(.)}` | The show name, words joined by the character | `Alpha.Show` |
| `{EName(.)}` | The episode name, words joined by the character | `Episode.Two` |
| `{SNum(2)}` | The season number, with that many digits | `01` |
| `{ENum(2)}` | The episode number, with that many digits | `02` |
| `{Date(yyyy-MM-dd)}` | The date the episode first aired | `2012-01-02` |
| `{Ext}` | The extension of the file | `.avi` |

A file with several episodes gets all their numbers, such as `S01E01-02`.

## Command line

`TVSorterCmd.exe` is installed next to the application and uses the same settings and database.

```
TVSorterCmd scan                      Show what a sort would do, without touching any file
TVSorterCmd scan -s Downloads         Only scan that subdirectory of the source folder
TVSorterCmd move                      Move the files to the destination
TVSorterCmd copy                      Copy the files to the destination
TVSorterCmd update                    Update the episodes of all the unlocked shows
TVSorterCmd update "Show Name"        Update one show
```

Add `--verbose` to see every log message, and `--help` for the options of a command.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build TVSorter.slnx
dotnet run --project src/TVSorter.Ui
dotnet test
```

TheTVDB needs an API key, and it is not in the repository. Put your own in
`src/TVSorter.Ui/appsettings.Local.json`, which git ignores:

```json
{
  "tvdb": {
    "apiKey": "your key"
  }
}
```

Without it the application starts, but searching and updating shows fails. The tests don't need it.

Coverage of the two libraries, as the CI workflow measures it:

```powershell
dotnet test --coverlet --coverlet-output-format cobertura `
    --coverlet-include "[TVSorterLib]*" --coverlet-include "[TheTvdbDotNet]*" `
    --coverlet-exclude-by-file "**/Migrations/*.cs" --results-directory TestResults
.\build\coverage-summary.ps1 TestResults
```

The installer is built with `.\build\pack.ps1`; pushing a tag such as `v2.1.0` builds it on GitHub
and creates a draft release. Both are described in [docs/installer.md](docs/installer.md).

### Layout

| Folder | What is in it |
| --- | --- |
| `src/TVSorter.Ui` | The application, built with [Avalonia](https://avaloniaui.net) and ReactiveUI |
| `src/TVSorterCmd` | The command line tool |
| `src/TVSorterLib` | Scanning, matching, sorting and storage (SQLite) |
| `src/TheTvdbDotNet` | The client for the API of TheTVDB |
| `tests` | The tests of the two libraries |
| `build` | The scripts for the installer and the coverage summary |
| `docs` | The installer notes and the list of [features still to come](docs/nice-to-have.md) |

## Credits

The original TVSorter was written by Andrew Jackson, who has since archived
[his repository](https://github.com/a-jackson/tvsorter). Nicolas Pierre has
maintained and updated it from there: this repository is that continuation, now on .NET 10 and
Avalonia.
