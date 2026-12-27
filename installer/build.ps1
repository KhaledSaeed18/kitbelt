# Makes everything that a release offers, in artifacts/release: the installer, the zip and their hashes.
#   powershell -ExecutionPolicy Bypass -File installer/build.ps1
# It needs Inno Setup 6: winget install --id JRSoftware.InnoSetup --exact

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$app = Join-Path $root 'artifacts\release-app\Kitbelt'
$output = Join-Path $root 'artifacts\release'

$compiler = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $compiler) { throw 'Inno Setup 6 is missing. Install it with: winget install --id JRSoftware.InnoSetup --exact' }

foreach ($folder in $app, $output) {
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    New-Item -ItemType Directory $folder | Out-Null
}

# With .NET inside, so nothing else has to be installed.
dotnet publish "$root\src\Kitbelt.App" -c Release -r win-x64 --self-contained true -p:DebugType=none -o $app --nologo -v quiet
if ($LASTEXITCODE) { throw 'The app could not be published.' }

# The licenses of what Microsoft adds to the app. Those of the libraries are in THIRD-PARTY-NOTICES.md.
$packages = (dotnet nuget locals global-packages --list) -replace '^global-packages: ', ''
$parts = (Get-Content "$app\Kitbelt.deps.json" -Raw | ConvertFrom-Json).libraries.PSObject.Properties.Name
New-Item -ItemType Directory "$app\licenses" | Out-Null
Copy-Item "$root\LICENSE" "$app\licenses\Kitbelt.txt"
foreach ($part in $parts | Where-Object { $_ -match '^(runtimepack\.)?Microsoft\.' }) {
    $name, $number = ($part -replace '^runtimepack\.', '') -split '/'
    Get-ChildItem (Join-Path $packages "$name\$number") -File -ErrorAction SilentlyContinue |
        Where-Object Name -match '^(license|notice|third-party-notices)\.txt$' |
        ForEach-Object { Copy-Item $_.FullName "$app\licenses\$name $($_.Name.ToLowerInvariant())" }
}

# Without the runtime of .NET the app would only start where .NET is installed.
foreach ($needed in 'coreclr.dll', 'Kitbelt.pri', 'licenses\Microsoft.NETCore.App.Runtime.win-x64 license.txt') {
    if (-not (Test-Path "$app\$needed")) { throw "$needed is missing in the app." }
}

$numbers = (Get-Item "$app\Kitbelt.exe").VersionInfo.FileVersion
$version = (Get-Item "$app\Kitbelt.exe").VersionInfo.ProductVersion -replace '\+.*', ''

& $compiler /Q "/DVersion=$version" "/DNumbers=$numbers" "/DSource=$app" "/DOutput=$output" "$PSScriptRoot\Kitbelt.iss"
if ($LASTEXITCODE) { throw 'The installer could not be made.' }

# The zip holds one folder, so unpacking it doesn't spread hundreds of files.
# The tar of Windows writes paths that every program can unpack, which older versions of .NET don't.
& "$env:SystemRoot\System32\tar.exe" -a -c -f "$output\Kitbelt-$version.zip" -C (Split-Path $app) (Split-Path $app -Leaf)
if ($LASTEXITCODE) { throw 'The zip could not be made.' }

$hashes = Get-ChildItem $output -File | Sort-Object Name | ForEach-Object {
    "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)"
}
[IO.File]::WriteAllText("$output\SHA256SUMS.txt", ($hashes -join "`n") + "`n")

Get-ChildItem $output -File | ForEach-Object { '{0}  {1:n1} MB' -f $_.Name, ($_.Length / 1MB) }
