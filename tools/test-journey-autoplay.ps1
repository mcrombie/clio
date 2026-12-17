param([string]$Build = 'autoplay-51')
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$reviewPath = Join-Path $projectPath 'artifacts\journey-autoplay-review'
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.exe'), (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $reviewPath -Force
$testPath = Join-Path $reviewPath 'JourneyAutoplayChecks.exe'
& $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$testPath" "/reference:$reviewPath\Clio.exe" "/reference:$reviewPath\Clio.Simulation.dll" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectPath 'tests\desktop\JourneyAutoplayChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Journey autoplay check compilation failed.' }
& $testPath $reviewPath
if ($LASTEXITCODE -ne 0) { throw 'Journey autoplay checks failed.' }
