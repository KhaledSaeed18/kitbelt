# Installs Kitbelt, starts it, updates and removes it while it runs, to see that a release works.
#   powershell -ExecutionPolicy Bypass -File installer/test.ps1
# Run build.ps1 first. It stops when this PC already has a Kitbelt of its own.

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$setup = (Get-Item "$root\artifacts\release\Kitbelt-*-setup.exe").FullName
$work = Join-Path $root 'artifacts\release-test'
$app = "$work\Kitbelt"
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Kitbelt.lnk'
$start = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Get-Start { (Get-ItemProperty $start -ErrorAction SilentlyContinue).Kitbelt }
function Invoke-Setup([string] $file, [string[]] $more = @()) {
    $silent = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') + @($more | Where-Object { $_ })
    (Start-Process $file $silent -Wait -PassThru).ExitCode
}
function Start-Kitbelt([int] $seconds) {
    $started = Start-Process "$app\Kitbelt.exe" '--hidden', '--settings', "`"$work\settings`"" -PassThru
    # Keeping the handle makes sure that its end is noticed.
    $null = $started.Handle
    $null = $started.WaitForExit($seconds * 1000)
    $started
}
function Assert-That($isTrue, [string] $what) {
    if (-not $isTrue) { throw "Not true: $what" }
    "ok  $what"
}

if ((Test-Path $shortcut) -or (Get-Start) -or (Get-Process Kitbelt -ErrorAction SilentlyContinue)) {
    throw 'This PC already has a Kitbelt. Quit it, and remove it first.'
}
if (Test-Path $work) { Remove-Item $work -Recurse -Force }

Assert-That ((Invoke-Setup $setup "/DIR=`"$app`"") -eq 0) 'it installs without an administrator'
Assert-That (Test-Path $shortcut) 'it is in the start menu'

$running = Start-Kitbelt 10
Assert-That (-not $running.HasExited) 'the installed app starts and keeps running'
Assert-That ((Invoke-Setup $setup) -eq 0) 'it installs over a Kitbelt that runs'
Assert-That $running.WaitForExit(1000) 'that one was closed first'
Assert-That (-not (Test-Path "$app\unins001.exe")) 'it knows the older one, and the folder it is in'

# What Start with Windows writes. Removing Kitbelt also has to remove that.
if (-not (Test-Path $start)) { New-Item $start | Out-Null }
Set-ItemProperty $start Kitbelt "`"$app\Kitbelt.exe`" --hidden"
$running = Start-Kitbelt 5
Assert-That ((Invoke-Setup "$app\unins000.exe") -eq 0) 'it can be removed while it runs'
Assert-That $running.WaitForExit(1000) 'that one was closed first, too'
Assert-That (-not (Test-Path $app)) 'no file is left'
Assert-That (-not (Test-Path $shortcut)) 'the start menu is clean'
Assert-That (-not (Get-Start)) 'Windows no longer starts it'
Assert-That (Test-Path "$work\settings") 'the settings stay'
