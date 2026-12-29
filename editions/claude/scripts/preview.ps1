# Recreate the Windows stills using the same sources and assets as the public build.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$edition = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent (Split-Path -Parent $edition)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $root '.build\previews\claude'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$preview = Join-Path $output 'Preview.exe'
$shared = @(Get-ChildItem (Join-Path $root 'shared') -Filter '*.cs' -File | ForEach-Object FullName)
$sources = @(Get-ChildItem $edition -Filter '*.cs' -File | ForEach-Object FullName)
$assets = @(Get-ChildItem (Join-Path $edition 'assets') -File |
    Where-Object { $_.Extension -in '.png', '.txt' } |
    ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
& $compiler /nologo /codepage:65001 /platform:x64 /warnaserror+ /main:Preview "/out:$preview" @shared @sources @assets "$PSScriptRoot\Preview.cs"
if ($LASTEXITCODE) { throw 'Preview compilation failed.' }
& $preview (Join-Path $edition 'preview')
if ($LASTEXITCODE) { throw 'Rendering the Windows previews failed.' }
