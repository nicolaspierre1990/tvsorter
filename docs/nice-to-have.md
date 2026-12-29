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

## Elsewhere

### Set Show: browse without typing

The show box of the Set Show dialog filters as you type, but its list only opens once something
is typed. Opening the full list on focus or with a dropdown button would allow browsing.
