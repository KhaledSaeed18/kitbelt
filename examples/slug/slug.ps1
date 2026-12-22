# The text comes on the standard input, and what is written here is the result.
$separator = $env:KITBELT_SEPARATOR
$titles = [Console]::In.ReadToEnd().TrimEnd() -split '\r?\n'

if (-not ($titles -join '').Trim()) {
    # With another exit code than 0, this shows as the mistake.
    [Console]::Error.WriteLine('There is no title yet.')
    exit 1
}

foreach ($title in $titles) {
    # Splits a letter with an accent into both, so that the accent can go.
    $plain = $title.ToLowerInvariant().Normalize('FormD') -replace '\p{Mn}', ''
    ($plain -replace '[^a-z0-9]+', $separator).Trim($separator)
}
