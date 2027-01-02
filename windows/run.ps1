# Builds AppHiLite for Windows and starts it.
#   .\run.ps1              Build and run
#   .\run.ps1 -Test        Run the unit tests and the runtime self-test first
#   .\run.ps1 -Diagnose    Build and write a diagnostic report
#   .\run.ps1 -Install     Build, copy to %LOCALAPPDATA%\Programs\AppHiLite, add a Start menu shortcut, and run
param([switch]$Test, [switch]$Diagnose, [switch]$Install)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$sdks = if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks } else { @() }
if (-not ($sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 })) {
    Write-Host 'AppHiLite needs the .NET 10 SDK. Install it, open a new terminal, and run this again:'
    Write-Host '  winget install Microsoft.DotNet.SDK.10'
    exit 1
}

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args -join ' ') failed" }
}

$project = 'src\AppHiLite.Windows\AppHiLite.Windows.csproj'
$rid = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
$out = Join-Path $PSScriptRoot 'publish'

if ($Test) { Invoke-Dotnet test 'AppHiLite.sln' -c Release }

if (-not $Diagnose) {
    Get-Process AppHiLite -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
}
Invoke-Dotnet publish $project -c Release -r $rid --self-contained false -o $out
$exe = Join-Path $out 'AppHiLite.exe'

function Invoke-Report($mode, $name) {
    $report = Join-Path $env:LOCALAPPDATA "AppHiLite\$name"
    $process = Start-Process $exe -ArgumentList $mode, "`"$report`"" -PassThru -Wait
    Get-Content $report | Write-Host
    Write-Host "Report saved to $report"
    return $process.ExitCode
}

if ($Diagnose) {
    exit (Invoke-Report '--diagnose' 'diagnostics.txt')
}
if ($Test) {
    if ((Invoke-Report '--self-test' 'selftest.txt') -ne 0) { throw 'Self-test failed' }
}

if ($Install) {
    $target = Join-Path $env:LOCALAPPDATA 'Programs\AppHiLite'
    New-Item -ItemType Directory -Force $target | Out-Null
    Copy-Item "$out\*" $target -Recurse -Force
    $exe = Join-Path $target 'AppHiLite.exe'
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'AppHiLite.lnk'))
    $link.TargetPath = $exe
    $link.WorkingDirectory = $target
    $link.Save()
    Write-Host "Installed to $target"
}

Start-Process $exe
Write-Host 'AppHiLite is running in the system tray. Rest the pointer on a taskbar icon.'
