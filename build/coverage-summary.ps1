<#
.SYNOPSIS
    Writes a table of the line and branch coverage per assembly, from the Cobertura reports that
    dotnet test --coverlet leaves in a folder.

.PARAMETER ResultsDirectory
    The folder with the coverage.cobertura.*.xml files.

.EXAMPLE
    dotnet test --coverlet --coverlet-output-format cobertura --results-directory TestResults
    .\build\coverage-summary.ps1 TestResults
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$ResultsDirectory
)

$ErrorActionPreference = 'Stop'

$reports = @(Get-ChildItem $ResultsDirectory -Filter 'coverage.cobertura*.xml' -Recurse)
if ($reports.Count -eq 0) {
    throw "No coverage report found in $ResultsDirectory."
}

$culture = [cultureinfo]::InvariantCulture

# Each test project writes a report of its own and an assembly can be in more than one of them.
# The report of the tests that cover it has the highest rate, that is the one to show.
$packages = foreach ($report in $reports) {
    foreach ($package in ([xml](Get-Content $report.FullName)).coverage.packages.package) {
        [pscustomobject]@{
            Name     = $package.name
            Lines    = [double]::Parse($package.'line-rate', $culture)
            Branches = [double]::Parse($package.'branch-rate', $culture)
        }
    }
}

'| Assembly | Lines | Branches |'
'| --- | ---: | ---: |'
foreach ($group in $packages | Group-Object Name | Sort-Object Name) {
    $best = $group.Group | Sort-Object Lines -Descending | Select-Object -First 1
    '| {0} | {1} | {2} |' -f $best.Name, $best.Lines.ToString('P1', $culture), $best.Branches.ToString('P1', $culture)
}
