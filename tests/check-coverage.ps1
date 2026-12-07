param([Parameter(Mandatory)][string] $Report)

$ErrorActionPreference = 'Stop'
[xml] $document = Get-Content -Raw -LiteralPath $Report
$coverage = $document.coverage
$packages = $coverage.packages.package.name
foreach ($assembly in 'Tequio.Api', 'Tequio.Domain', 'Tequio.Infrastructure') {
    if ($assembly -notin $packages) { throw "Missing assembly: $assembly" }
}
[long] $covered = $coverage.'lines-covered'
[long] $valid = $coverage.'lines-valid'
if ($valid -le 0 -or $covered -gt $valid) { throw 'Invalid line totals.' }

Write-Output ('Global lines {0}/{1} ({2:P2})' -f $covered, $valid, ($covered / $valid))
if (10 * $covered -lt 9 * $valid) { throw 'Global line coverage is below 90%.' }
