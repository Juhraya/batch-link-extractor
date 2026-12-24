param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$outputDirectory = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $projectRoot 'bin' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework compiler was not found.' }
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
$output = Join-Path $outputDirectory '批量链接提取.exe'
$sources = @('Program.cs', 'ArchivePanel.cs', 'Extraction.cs', 'UiTheme.cs', 'HelpIcon.cs' | ForEach-Object { Join-Path $projectRoot $_ })
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /utf8output /codepage:65001 `
    "/out:$output" /reference:System.dll /reference:System.Core.dll `
    /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Output $output
