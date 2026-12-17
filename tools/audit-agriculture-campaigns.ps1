param([string]$Build = 'harvest-49', [string]$Seeds = '73421,713', [string]$Scenarios = 'resident,return', [string]$Practices = 'defer,tending,mixed,fields', [string]$Label = '', [switch]$CompileDesktop)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
if ($Label -notmatch '^[a-zA-Z0-9-]*$') { throw 'Use a simple alphanumeric audit label.' }
$reviewPath = Join-Path $projectPath ('artifacts\agriculture-campaign-audit' + $(if ($Label) { '-' + $Label } else { '' }))
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.exe'), (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $reviewPath -Force
if ($CompileDesktop) {
    $desktopPath = Join-Path $projectPath 'src\Clio.Desktop'
    $desktopSources = @(Get-ChildItem -LiteralPath $desktopPath -Filter '*.cs' | ForEach-Object { $_.FullName })
    $portraitPath = Join-Path $desktopPath 'Assets\Advisers'
    $resources = @('sula', 'tavo', 'yara', 'lian', 'first-adviser') | ForEach-Object {
        "/resource:$portraitPath\$_.png,Clio.Advisers.$_.png"
        "/resource:$portraitPath\Expressions\$_.png,Clio.Advisers.Expressions.$_.png"
    }
    $resources += @('opening', 'influence') | ForEach-Object { "/resource:$portraitPath\Voice\$_.wav,Clio.Voice.$_.wav" }
    Add-Type -AssemblyName System.Speech
    $speechAssembly = [System.Speech.Synthesis.SpeechSynthesizer].Assembly.Location
    & $compilerPath /nologo /target:winexe /optimize+ /warn:4 "/out:$reviewPath\Clio.exe" "/win32icon:$desktopPath\Clio.ico" "/reference:$reviewPath\Clio.Simulation.dll" "/reference:$speechAssembly" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/resource:$desktopPath\Assets\Terrain\atlas-v2.png,Clio.Terrain.atlas.png" $resources $desktopSources
    if ($LASTEXITCODE -ne 0) { throw 'Isolated desktop compilation failed.' }
}
Get-FileHash -LiteralPath (Join-Path $reviewPath 'Clio.exe'), (Join-Path $reviewPath 'Clio.Simulation.dll') | Select-Object Algorithm,Hash,Path | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $reviewPath 'build-hashes.json') -Encoding UTF8
$auditPath = Join-Path $reviewPath 'AgricultureCampaignAudit.exe'
& $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$auditPath" "/reference:$reviewPath\Clio.exe" "/reference:$reviewPath\Clio.Simulation.dll" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectPath 'tests\desktop\AgricultureCampaignAudit.cs')
if ($LASTEXITCODE -ne 0) { throw 'Agriculture campaign audit compilation failed.' }
& $auditPath $reviewPath $Seeds $Scenarios $Practices
if ($LASTEXITCODE -ne 0) { throw 'Agriculture campaign audit found a critical failure; inspect the artifacts.' }
