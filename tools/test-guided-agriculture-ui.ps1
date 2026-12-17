param([string]$Build = 'harvest-49', [switch]$RebuildDesktop)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$reviewPath = Join-Path $projectPath 'artifacts\guided-agriculture-ui-review'
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.exe'), (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $reviewPath -Force
if ($RebuildDesktop) {
    $desktopSources = @(Get-ChildItem -LiteralPath (Join-Path $projectPath 'src\Clio.Desktop') -Filter '*.cs' | ForEach-Object { $_.FullName })
    $portraitPath = Join-Path $projectPath 'src\Clio.Desktop\Assets\Advisers'
    $resources = @('sula', 'tavo', 'yara', 'lian', 'first-adviser') | ForEach-Object {
        '/resource:' + (Join-Path $portraitPath ($_ + '.png')) + ',Clio.Advisers.' + $_ + '.png'
        '/resource:' + (Join-Path $portraitPath ('Expressions\' + $_ + '.png')) + ',Clio.Advisers.Expressions.' + $_ + '.png'
    }
    $resources += @('opening', 'influence') | ForEach-Object {
        '/resource:' + (Join-Path $portraitPath ('Voice\' + $_ + '.wav')) + ',Clio.Voice.' + $_ + '.wav'
    }
    $resources += '/resource:' + (Join-Path $projectPath 'src\Clio.Desktop\Assets\Terrain\atlas-v2.png') + ',Clio.Terrain.atlas.png'
    Add-Type -AssemblyName System.Speech
    $speechAssembly = [System.Speech.Synthesis.SpeechSynthesizer].Assembly.Location
    & $compilerPath /nologo /target:winexe /optimize+ /warn:4 "/out:$reviewPath\Clio.exe" "/reference:$reviewPath\Clio.Simulation.dll" "/reference:$speechAssembly" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $resources $desktopSources
    if ($LASTEXITCODE -ne 0) { throw 'Isolated Farming desktop compilation failed.' }
}
$testPath = Join-Path $reviewPath 'GuidedAgricultureUiChecks.exe'
& $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$testPath" "/reference:$reviewPath\Clio.exe" "/reference:$reviewPath\Clio.Simulation.dll" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectPath 'tests\desktop\GuidedAgricultureUiChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Farming desktop check compilation failed.' }
& $testPath $reviewPath
if ($LASTEXITCODE -ne 0) { throw 'Farming desktop checks failed.' }
