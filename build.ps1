# Windows PowerShell 5.1 or PowerShell 7, .NET Framework 4.8 (x64).
[CmdletBinding()]
param(
    [ValidateSet('claude')]
    [string] $Edition = 'claude',
    [switch] $Run,
    [switch] $Test,
    [switch] $Network,
    [string] $FontDirectory
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 on Windows x64.' }

$editionPath = Join-Path $PSScriptRoot "editions\$Edition"
$variant = if ($FontDirectory) { "$Edition-local" } else { $Edition }
$outputPath = Join-Path $PSScriptRoot "dist\$variant"
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
$shared = @(Get-ChildItem (Join-Path $PSScriptRoot 'shared') -Filter '*.cs' -File | ForEach-Object FullName)
$sources = @(Get-ChildItem $editionPath -Filter '*.cs' -File | ForEach-Object FullName)
$options = @('/nologo', '/optimize+', '/platform:x64', '/codepage:65001', '/warnaserror+')
$resources = @(Get-ChildItem (Join-Path $editionPath 'assets') -File |
    Where-Object { $_.Extension -in '.png', '.txt' } |
    ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
if ($FontDirectory) {
    foreach ($name in 'AnthropicMono.ttf', 'AnthropicMono600.ttf') {
        $font = Get-Item -LiteralPath (Join-Path $FontDirectory $name)
        $resources += "/resource:$($font.FullName),$name"
    }
}

function Invoke-CountdownCompiler([string[]] $Arguments) {
    & $compiler @options @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
}

if ($Test -or $Network) {
    $testOutput = Join-Path $PSScriptRoot ".build\tests\$variant"
    New-Item -ItemType Directory -Path $testOutput -Force | Out-Null
    $checks = @(Get-ChildItem (Join-Path $PSScriptRoot 'shared\tests') -Filter '*Test.cs' -File)
    $checks += @(Get-ChildItem (Join-Path $editionPath 'tests') -Filter '*Test.cs' -File)
    foreach ($check in $checks) {
        $testPath = Join-Path $testOutput "$($check.BaseName).exe"
        $argsForTest = @('/target:exe', "/main:$($check.BaseName)", "/out:$testPath", $check.FullName)
        Invoke-CountdownCompiler ($argsForTest + $resources + $shared + $sources)
        if ($Network -and $check.BaseName -eq 'TimeSyncTest') { & $testPath --network }
        else { & $testPath }
        if ($LASTEXITCODE -ne 0) { throw "$($check.BaseName) failed." }
    }
}

$application = Join-Path $outputPath '2027.exe'
if ($Run -and (Test-Path -LiteralPath $application)) {
    $running = Get-Process -Name '2027' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $application }
    if ($running) { Write-Output 'The widget is already running.'; return }
}
$appArgs = @('/target:winexe', "/out:$application", "/win32icon:$editionPath\assets\dial.ico",
             "/win32manifest:$editionPath\widget.manifest")
Invoke-CountdownCompiler ($appArgs + $resources + $shared + $sources)
Write-Output $application
if ($Run) { Start-Process -FilePath $application -WindowStyle Hidden }
