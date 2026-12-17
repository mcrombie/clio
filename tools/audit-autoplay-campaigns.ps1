param([string]$Build = 'autoplay-51', [string]$Styles = 'Balanced,Aggressive,Defensive,Exploratory,Diplomatic', [string]$Label = '')
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
if ($Label -notmatch '^[a-zA-Z0-9-]*$') { throw 'Use a simple alphanumeric audit label.' }
$reviewPath = Join-Path $projectPath ('artifacts\autoplay-campaign-audit' + $(if ($Label) { '-' + $Label } else { '' }))
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.exe'), (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $reviewPath -Force
$auditPath = Join-Path $reviewPath 'AutoplayCampaignAudit.exe'
& $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$auditPath" "/reference:$reviewPath\Clio.exe" "/reference:$reviewPath\Clio.Simulation.dll" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectPath 'tests\desktop\AutoplayCampaignAudit.cs')
if ($LASTEXITCODE -ne 0) { throw 'Autoplay campaign audit compilation failed.' }
& $auditPath $reviewPath $Styles
if ($LASTEXITCODE -ne 0) { throw 'Autoplay campaign audit failed.' }
