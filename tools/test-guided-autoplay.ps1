param([string]$Build = 'autoplay-51')
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$reviewPath = Join-Path $projectPath 'artifacts\guided-autoplay-review'
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.exe'), (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $reviewPath -Force
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach ($name in @('GuidedAutoplayChecks', 'GuidedAutoplayUiChecks')) {
    $testPath = Join-Path $reviewPath ($name + '.exe')
    & $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$testPath" "/reference:$reviewPath\Clio.exe" "/reference:$reviewPath\Clio.Simulation.dll" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectPath ('tests\desktop\' + $name + '.cs'))
    if ($LASTEXITCODE -ne 0) { throw ($name + ' compilation failed.') }
    & $testPath $reviewPath
    if ($LASTEXITCODE -ne 0) { throw ($name + ' failed.') }
}
