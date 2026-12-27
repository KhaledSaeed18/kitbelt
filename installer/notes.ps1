# Writes the text of a release: the downloads, and what the changelog says about the version.
#   powershell -ExecutionPolicy Bypass -File installer/notes.ps1 -Version 0.4.0

param([Parameter(Mandatory)] [string] $Version)

$ErrorActionPreference = 'Stop'
$repository = 'https://github.com/KhaledSaeed18/kitbelt'
$files = "$repository/releases/download/v$Version"

$changelog = [IO.File]::ReadAllText((Join-Path (Split-Path $PSScriptRoot) 'CHANGELOG.md')) -replace "`r`n", "`n"
$found = [regex]::Match($changelog, "(?ms)^## $([regex]::Escape($Version))( [^\n]*)?\n(.*?)(?=^## |\z)")
if (-not $found.Success) { throw "CHANGELOG.md has no part for $Version." }

# Links to files only work inside the repository, so they get its address.
$changes = $found.Groups[2].Value.Trim() -replace '\]\((?!https?://|#)', "]($repository/blob/v$Version/"

# A release shows every line break, so the lines of a paragraph become one.
$changes = $changes -replace '(?<=[^\n])\n(?![\n|#>]| *[-*] | *\d+\. )\s*', ' '

@"
## Download

| File | What it is |
|---|---|
| **[Kitbelt-$Version-setup.exe]($files/Kitbelt-$Version-setup.exe)** | The installer, for most people. It also updates an older version, and needs no administrator |
| [Kitbelt-$Version.zip]($files/Kitbelt-$Version.zip) | The same without installing. Unpack it and open ``Kitbelt.exe`` |
| [SHA256SUMS.txt]($files/SHA256SUMS.txt) | The hashes of both files, to compare |

For Windows 10 (version 2004) or later on a 64-bit PC. Nothing else has to be installed.

> [!IMPORTANT]
> Windows shows **Windows protected your PC**, because Kitbelt isn't signed yet. Choose **More info**, then **Run anyway**. [Why it appears, and how to check your download]($repository#the-warning-of-windows)

## What is new

$changes

---

Something doesn't work? [Report it]($repository/issues/new?template=bug_report.yml).
"@
