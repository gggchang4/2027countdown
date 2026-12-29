# Windows PowerShell 5.1 or PowerShell 7, .NET Framework 4.8 (x64).
[CmdletBinding()]
param(
    [ValidateSet('claude', 'codex')]
    [string] $Edition = 'claude',
    [switch] $Run,
    [switch] $Test,
    [switch] $Surface,
    [switch] $Package,
    [switch] $Network,
    [string] $FontDirectory
)
$ErrorActionPreference = 'Stop'
$Edition = $Edition.ToLowerInvariant()
if ($Edition -eq 'codex' -and $FontDirectory) { throw 'Codex uses the Windows system UI font.' }
if ($Package -and $FontDirectory) { throw 'Release packages use system fonts.' }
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

if ($Test -or $Network -or $Surface -or $Package) {
    $testOutput = Join-Path $PSScriptRoot ".build\tests\$variant"
    New-Item -ItemType Directory -Path $testOutput -Force | Out-Null
    $checks = @(Get-ChildItem (Join-Path $PSScriptRoot 'shared\tests') -Filter '*Test.cs' -File)
    $checks += @(Get-ChildItem (Join-Path $editionPath 'tests') -Filter '*Test.cs' -File)
    foreach ($check in $checks) {
        $testPath = Join-Path $testOutput "$($check.BaseName).exe"
        $argsForTest = @('/target:exe', "/main:$($check.BaseName)", "/out:$testPath", $check.FullName)
        if ($check.BaseName -eq 'SurfaceTest') {
            if (!$Surface) { continue }
            $argsForTest += @("/win32icon:$editionPath\assets\dial.ico", "/win32manifest:$editionPath\widget.manifest")
        }
        Invoke-CountdownCompiler ($argsForTest + $resources + $shared + $sources)
        if ($Network -and $check.BaseName -eq 'TimeSyncTest') { & $testPath --network }
        elseif ($check.BaseName -eq 'SurfaceTest') { & $testPath --surface }
        else { & $testPath }
        if ($LASTEXITCODE -ne 0) { throw "$($check.BaseName) failed." }
    }
}

$appName = if ($Edition -eq 'codex') { '2027-Codex' } else { '2027' }
$packageName = if ($Edition -eq 'codex') { 'Countdown2027-Codex' } else { 'Countdown2027' }
$application = Join-Path $outputPath "$appName.exe"
if ($Run -and (Test-Path -LiteralPath $application)) {
    $running = Get-Process -Name $appName -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $application }
    if ($running) { Write-Output 'The widget is already running.'; return }
}
$appArgs = @('/target:winexe', "/out:$application", "/win32icon:$editionPath\assets\dial.ico",
             "/win32manifest:$editionPath\widget.manifest")
Invoke-CountdownCompiler ($appArgs + $resources + $shared + $sources)
Write-Output $application
if ($Package) {
    $zip = Join-Path $outputPath "$packageName-Windows-x64.zip"
    Compress-Archive -LiteralPath $application -DestinationPath $zip -Force
    Write-Output $zip
}
if ($Run) { Start-Process -FilePath $application -WindowStyle Hidden }
