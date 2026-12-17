param([string]$Build = 'learning-50', [switch]$LegacyOnly)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$outputPath = Join-Path $projectPath 'artifacts\harvest-legacy-audit'
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.exe'), (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $outputPath -Force
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$auditPath = Join-Path $outputPath 'HarvestLegacyCampaignAudit.exe'
& $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$auditPath" "/reference:$outputPath\Clio.exe" "/reference:$outputPath\Clio.Simulation.dll" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectPath 'tests\desktop\HarvestLegacyCampaignAudit.cs')
if ($LASTEXITCODE -ne 0) { throw 'Harvest legacy campaign audit compilation failed.' }
Get-FileHash -LiteralPath (Join-Path $outputPath 'Clio.exe'), (Join-Path $outputPath 'Clio.Simulation.dll') | Select-Object Algorithm,Hash,Path | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $outputPath 'build-hashes.json') -Encoding UTF8
if (-not $LegacyOnly) {
    & $auditPath $outputPath $projectPath
    if ($LASTEXITCODE -ne 0) { throw 'Harvest legacy audit found a failure; inspect its artifacts.' }
}
$legacyStory = Join-Path $projectPath 'artifacts\agriculture-campaign-audit-travel-policy\73421-governor-fields-turn40.clio'
$snapshotPaths = @()
foreach ($comparisonBuild in @('harvest-49', $Build)) {
    $comparisonPath = Join-Path $outputPath ('compat-' + $comparisonBuild)
    New-Item -ItemType Directory -Path $comparisonPath -Force | Out-Null
    $comparisonSource = Join-Path $projectPath ('build\' + $comparisonBuild)
    Copy-Item -LiteralPath (Join-Path $comparisonSource 'Clio.exe'), (Join-Path $comparisonSource 'Clio.Simulation.dll'), $auditPath -Destination $comparisonPath -Force
    $snapshotPath = Join-Path $comparisonPath 'unchanged-v22.txt'
    & (Join-Path $comparisonPath 'HarvestLegacyCampaignAudit.exe') --legacy-snapshot $legacyStory $snapshotPath
    if ($LASTEXITCODE -ne 0) { throw "Unchanged V22 snapshot failed in $comparisonBuild." }
    $snapshotPaths += $snapshotPath
}
if ([System.IO.File]::ReadAllText($snapshotPaths[0]) -cne [System.IO.File]::ReadAllText($snapshotPaths[1])) { throw 'Published V22 and new-build replay snapshots differ.' }
'PASS: unchanged V22 story has identical exact turn, influence, all band resources/positions/populations, crop sites and commands in separate harvest-49 / learning-50 processes; new flag remains false.' | Set-Content -LiteralPath (Join-Path $outputPath 'legacy-compatibility.txt') -Encoding UTF8
Get-Content -LiteralPath (Join-Path $outputPath 'legacy-compatibility.txt')
