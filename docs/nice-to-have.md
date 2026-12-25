# Nice to have

Features that the application (`TVSorter.Ui`) doesn't have yet. None of them block normal use:
scanning, setting a show or episode, sorting, managing shows, the missing / duplicate search, the
settings, the log, the updates and the About dialog all work.

## Sorting tab

### Copy to destination

"Sort Shows" moves the checked files. There is no way to copy them instead and leave the source
files in place. The command line tool has it, as `copy`.

- The library already supports it: `IFileManager.CopyFileAsync`, with the same overwrite flag as
  `MoveFileAsync`.
- Needs a second button next to "Sort Shows", enabled like it when a file is checked, with the
  same question before a destination file is overwritten.

### Subdirectory filter for the scan

A scan always covers the whole source directory. A dropdown with the subdirectories of the source
directory would allow scanning only one of them.

- The library already supports it: `IFileSearch.SearchAsync(subDirectory, ...)`. The view model
  passes an empty string today.
- Needs a dropdown that lists the subdirectories of the source directory and is reloaded when the
  settings are saved.

## Shows tab

### Alternate names editing

The alternate names of a show are listed, but the `+` and `-` buttons next to the list have no
commands, so names can't be added or removed.

- Needs add and remove commands in `ShowsViewModel`, stored with the show on Save. The existing
  `InputDialog` can ask for the name, as the settings view does for extensions and keywords.

### Reset Last Updated

There is no way to reset a show's Last Updated timestamp, which would make the next update
download all of its data again.

- Needs a button next to "Update" that clears the timestamp of the selected show and saves it.

### Revert a show

There is Save, but nothing to drop unsaved changes to the selected show. Because the fields are
bound straight to the show, an unsaved change stays visible until the application is restarted.

- Needs the show to be reloaded from storage, or the edits to be made on a copy that is applied on
  Save.

### Custom destination picker

"Use Custom Destination" can be switched on, but the directory itself is shown in a read-only
text box, so it can't be chosen.

- Needs a dropdown with the destination directories of the settings in place of the text box,
  reloaded when the settings are saved.

### Search all destination directories for new shows

"Import Shows from Destination" only looks in the default destination directory, not in the other
destination directories of the settings.

- The library already supports it: `IScanManager.SearchNewShowsAsync`.

## Elsewhere

### Set Show: browse without typing

The show box of the Set Show dialog filters as you type, but its list only opens once something
is typed. Opening the full list on focus or with a dropdown button would allow browsing.
