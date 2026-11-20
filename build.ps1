[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $CompilerPath
)

$ErrorActionPreference = 'Stop'
$compiler = (Get-Item -LiteralPath $CompilerPath).FullName
$node = (Get-Command node.exe -CommandType Application).Source
$npm = (Get-Command npm.cmd -CommandType Application).Source
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$source = Join-Path $PSScriptRoot 'source'
$output = Join-Path $PSScriptRoot 'build'
$helperOutput = Join-Path $output 'auth-helper'

$null = New-Item -ItemType Directory -Path $helperOutput -Force
$assemblies = @(
    'System.dll', 'System.Core.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll',
    'System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Security.dll', 'System.Xaml.dll',
    'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\WindowsBase.dll'
)
$references = $assemblies | ForEach-Object { '/r:' + (Join-Path $framework $_) }
$files = Get-ChildItem -LiteralPath $source, (Join-Path $source 'Properties') -File -Filter '*.cs'
$exe = Join-Path $output 'SteamXiJiaYi.exe'
$icon = Join-Path $source 'app.ico'

& $compiler /nologo /target:winexe /langversion:11 /utf8output "/out:$exe" "/win32icon:$icon" $references $files.FullName
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed ($LASTEXITCODE)." }

Copy-Item -LiteralPath $node -Destination (Join-Path $output 'node.exe')
foreach ($name in 'main.js', 'epic.js', 'package.json', 'package-lock.json') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "auth-helper\$name") -Destination $helperOutput
}
& $npm ci --prefix $helperOutput --no-audit --no-fund
if ($LASTEXITCODE -ne 0) { throw "npm ci failed ($LASTEXITCODE)." }

Write-Output $exe
