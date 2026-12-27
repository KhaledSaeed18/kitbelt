# Installs Kitbelt, starts it, updates and removes it while it runs, to see that a release works.
#   powershell -ExecutionPolicy Bypass -File installer/test.ps1
# Run build.ps1 first. It stops when this PC already has a Kitbelt of its own.
# Only on GitHub, it also updates the version that people have now, and tries the changes that need an administrator.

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

if (-not $env:GITHUB_ACTIONS) { return }

# What people do with a new version: update the one they have, with their settings.
gh release download --repo KhaledSaeed18/kitbelt --pattern '*-setup.exe' --dir "$work\older"
if ($LASTEXITCODE) { throw 'The version that is out could not be downloaded.' }
$older = (Get-Item "$work\older\*-setup.exe").FullName
$settings = "$work\settings\settings.json"
[IO.File]::WriteAllText($settings, '{ "shortcut": "Ctrl+Alt+F9", "pinned": ["regex", "json"], "names": { "json": "My JSON" } }')
$before = (Get-FileHash $settings).Hash

Assert-That ((Invoke-Setup $older "/DIR=`"$app`"") -eq 0) "it installs $(Split-Path $older -Leaf)"
$running = Start-Kitbelt 10
Assert-That (-not $running.HasExited) 'the older version runs'
Assert-That ((Invoke-Setup $setup) -eq 0) 'it updates the older version while that runs'
Assert-That $running.WaitForExit(1000) 'the older version was closed first'
$new = Get-ChildItem "$root\artifacts\release-app\Kitbelt" -Recurse -File
$wrong = $new | Where-Object {
    $there = $_.FullName.Replace("$root\artifacts\release-app\Kitbelt", $app)
    -not (Test-Path $there) -or (Get-FileHash $there).Hash -ne (Get-FileHash $_.FullName).Hash
}
Assert-That (-not $wrong) "all $(@($new).Count) files are those of the new version"
$running = Start-Kitbelt 10
Assert-That (-not $running.HasExited) 'the new version runs with the settings of the older one'
Assert-That ((Get-FileHash $settings).Hash -eq $before) 'the settings are as they were'

# The second Kitbelt that makes one change to the whole PC, started the way the app does it.
function Invoke-Change([string[]] $words) {
    $quoted = $words | ForEach-Object { "`"$_`"" }
    (Start-Process "$app\Kitbelt.exe" (@('--change') + $quoted) -Verb RunAs -Wait -PassThru).ExitCode
}
function Get-OfPc([string] $name) { [Environment]::GetEnvironmentVariable($name, 'Machine') }

$hosts = "$env:SystemRoot\System32\drivers\etc\hosts"
$old = [IO.File]::ReadAllText($hosts)
$line = '127.0.0.1 kitbelt.test # Kitbelt'
Assert-That ((Invoke-Change 'hosts', '-', '', $line) -eq 0) 'it adds a line to the hosts file'
$number = [array]::IndexOf([IO.File]::ReadAllLines($hosts), $line)
Assert-That ($number -ge 0) 'the line is there'
Assert-That ([Net.Dns]::GetHostAddresses('kitbelt.test')[0].ToString() -eq '127.0.0.1') 'Windows knows the name'
Assert-That ((Invoke-Change 'hosts', "$number", 'something else', '') -eq 2) 'it leaves a line that is another by now'
Assert-That ((Invoke-Change 'hosts', "$number", $line, '') -eq 0) 'it deletes the line'
Assert-That ([IO.File]::ReadAllText($hosts).TrimEnd() -ceq $old.TrimEnd()) 'the hosts file is as it was'

# As long as a PATH can get, because it goes there as one word.
$first = 'C:\first;' * 800 + 'end'
$second = 'C:\second;' * 800 + 'end'
Assert-That ((Invoke-Change 'variable', 'KITBELT_TEST', '-', "=$first") -eq 0) 'it adds a variable'
Assert-That ((Get-OfPc 'KITBELT_TEST') -ceq $first) 'all of its value is there'
Assert-That ((Invoke-Change 'variable', 'KITBELT_TEST', "=$first", "=$second") -eq 0) 'it changes the variable'
Assert-That ((Get-OfPc 'KITBELT_TEST') -ceq $second) 'all of its new value is there'
Assert-That ((Invoke-Change 'variable', 'KITBELT_TEST', "=$first", '-') -eq 2) 'it leaves a variable that is another by now'
Assert-That ((Invoke-Change 'variable', 'KITBELT_TEST', "=$second", '-') -eq 0) 'it deletes the variable'
Assert-That ($null -eq (Get-OfPc 'KITBELT_TEST')) 'the variable is gone'

$switches = 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
Assert-That ((Invoke-Change 'startup', 'Run', 'KitbeltTest', 'off') -eq 0) 'it switches off what starts with Windows'
Assert-That ((Get-ItemProperty $switches).KitbeltTest[0] -eq 3) 'Windows sees that it is off'
Remove-ItemProperty $switches KitbeltTest
Assert-That ((Invoke-Change 'nothing') -eq 1) 'it does nothing else'

Assert-That ((Invoke-Setup "$app\unins000.exe") -eq 0) 'the updated version can be removed'
Assert-That $running.WaitForExit(1000) 'it was closed first'
Assert-That (-not (Test-Path $app)) 'no file of either version is left'
