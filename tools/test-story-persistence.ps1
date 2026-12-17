param([string]$Build = 'autoplay-51', [string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$reviewPath = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $projectPath 'artifacts\story-persistence-review' }
$buildPath = Join-Path $projectPath ('build\' + $Build)
New-Item -ItemType Directory -Path $reviewPath -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $buildPath 'Clio.Simulation.dll') -Destination $reviewPath -Force
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testPath = Join-Path $reviewPath 'StoryPersistenceChecks.exe'
$sources = @('StoryHeader.cs', 'StoryFile.cs', 'StoryCommands.cs', 'GatheringCommands.cs') | ForEach-Object { Join-Path $projectPath ('src\Clio.Desktop\' + $_) }
$sources += Join-Path $projectPath 'tests\desktop\StoryPersistenceChecks.cs'
& $compilerPath /nologo /target:exe /optimize+ /warn:4 "/out:$testPath" "/reference:$reviewPath\Clio.Simulation.dll" $sources
if ($LASTEXITCODE -ne 0) { throw 'Story persistence compilation failed.' }
& $testPath $reviewPath
if ($LASTEXITCODE -ne 0) { throw 'Story persistence checks failed.' }
