param([string]$Build = 'counsel-39')
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$reviewPath = Join-Path $projectPath 'artifacts\counsel-review'
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.exe'), (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $reviewPath -Force
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach ($checkName in @('AdviserExpressionChecks', 'GuidedPointerChecks', 'GuidedContactDesktopChecks', 'CounselAudioArtChecks', 'AdviserVoiceConcurrencyChecks')) {
    $testPath = Join-Path $reviewPath ($checkName + '.exe')
    & $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$testPath" "/reference:$reviewPath\Clio.exe" "/reference:$reviewPath\Clio.Simulation.dll" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectPath ('tests\desktop\' + $checkName + '.cs'))
    if ($LASTEXITCODE -ne 0) { throw "$checkName compilation failed." }
    & $testPath
    if ($LASTEXITCODE -ne 0) { throw "$checkName failed." }
}
