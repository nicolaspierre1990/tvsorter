# Nice to have

Features of the old WinForms app that the Avalonia app (`TVSorter.Ui`) doesn't have yet. None of
them block normal use: scanning, setting a show or episode, sorting, managing shows, the
missing / duplicate search, the settings and the log all work.

The WinForms app was removed from the repository. Its code is the reference for how these
features behaved and is still in the git history: the last commit that contains it is `4f89452`
(for example `git show 4f89452:TVSorter/View/SortEpisodes.cs`).

## Sorting tab

### Copy to destination

WinForms had both "Move to Dest." and "Copy to Dest.". The Avalonia app only has "Sort Shows",
which moves the checked files.

- The library already supports it: `IFileManager.CopyFile`.
- Needs a second button next to "Sort Shows", enabled like it when a file is checked.
- Reference: `TVSorter/Controller/SortEpisodesController.cs`, `CopyEpisodes`.

### Subdirectory filter for the scan

WinForms had a dropdown with the subdirectories of the source directory, to scan only one of
them. The Avalonia app always scans the whole source directory.

- The library already supports it: `IFileSearch.SearchAsync(subDirectory, ...)`. The view model
  passes an empty string today.
- Needs a dropdown that lists the subdirectories of the source directory and is reloaded when the
  settings are saved.
- Reference: `TVSorter/Controller/SortEpisodesController.cs`, `LoadSubDirectories`.

## Shows tab

### Alternate names editing

The alternate names of a show are listed, but the `+` and `-` buttons next to the list have no
commands, and the list's selected item is bound to a property that doesn't exist on the show, so
names can't be added or removed.

- WinForms edited them in a list dialog (add, remove) and stored them on Save.
- Needs add and remove commands in `ShowsViewModel`. The existing `InputDialog` can ask for the
  name, as the settings view does for extensions and keywords.
- Reference: `TVSorter/View/TvShows.cs`, `AlternateNamesButtonClick`, and `TVSorter/View/ListDialog.cs`.

### Reset Last Updated

WinForms had a button that resets a show's Last Updated timestamp, so all of its data is
downloaded again on the next update. The Avalonia app has no equivalent.

- Reference: `TVSorter/Controller/TvShowsController.cs`, `ResetLastUpdated`.

### Revert a show

WinForms had Revert next to Save, to drop unsaved changes to the selected show. The Avalonia app
only has Save, and because the fields are bound straight to the show, an unsaved change stays
visible until the application is restarted.

- Needs the show to be reloaded from storage, or the edits to be made on a copy that is applied on
  Save.

### Custom destination picker

"Use Custom Destination" can be switched on, but the directory itself is shown in a read-only
text box, so it can't be chosen.

- WinForms offered a dropdown with the destination directories of the settings.
- Needs that dropdown in place of the text box, reloaded when the settings are saved.
- Reference: `TVSorter/View/TvShows.cs`, `customDestination`.

### Search all destination directories for new shows

"Import Shows from Destination" only looks in the default destination directory. The WinForms
"Search for Shows" looked in all of the destination directories.

- Reference: `TVSorter/Controller/TvShowsController.cs`, `SearchShows`, which used
  `IScanManager.SearchNewShows`.

## Elsewhere

### Help menu

The Settings, Check for Updates and About items of the menu are bound to commands that don't
exist, so they do nothing. They are new in the Avalonia app, the WinForms app didn't have them.

- Either implement them or remove the items. Settings could select the Settings tab.

### Set Show: browse without typing

The show box of the Set Show dialog filters as you type, but its list only opens once something
is typed. Opening the full list on focus or with a dropdown button would allow browsing.
