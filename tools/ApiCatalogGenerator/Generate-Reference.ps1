[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Archive,
    [Parameter(Mandatory)] [string] $WorkDirectory,
    [Parameter(Mandatory)] [string] $Output
)

$ErrorActionPreference = 'Stop'
$commit = 'b367b025a1eba4c78ec9ebe0f5766349f6d11c1c'
$digest = 'a07d2e9d5552aa4ba27274fd74e17995047094eff7d40de39da7276cec4846d5'
if ((Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -ne $digest) {
    throw 'The Arduino reference archive does not match the pinned snapshot.'
}

$root = Join-Path $WorkDirectory 'reference-catalog'
$env:TEMP = $WorkDirectory
$env:TMP = $WorkDirectory
Expand-Archive -LiteralPath $Archive -DestinationPath $root -Force
$snapshot = Join-Path $root "reference-en-$commit"
$source = "https://github.com/arduino/reference-en/blob/$commit"
$reference = @(
    Get-ChildItem -LiteralPath (Join-Path $snapshot 'Language') -Recurse -File -Filter '*.adoc' |
        Sort-Object -Property FullName |
        ForEach-Object {
            $relative = $_.FullName.Substring($snapshot.Length + 1).Split([char]'\')
            $title = Get-Content -LiteralPath $_.FullName -TotalCount 8 | Where-Object { $_.StartsWith('title: ') } |
                Select-Object -First 1
            if ($title) { $title = $title.Substring(7).Trim().Trim('"').Trim("'") }
            else { $title = $_.BaseName }
            $section = $relative[1..($relative.Length - 2)] -join '/'
            $url = ($relative | ForEach-Object { [uri]::EscapeDataString($_) }) -join '/'
            [ordered]@{title = $title; section = $section; url = "$source/$url"}
        }
)

$package = [ordered]@{
    schemaVersion = 1
    id = 'arduino-reference'
    source = [ordered]@{id = 'Arduino Language Reference'; version = $commit; sha256 = $digest; url = $source; license = 'CC-BY-SA-3.0'}
    generatedOn = '2026-11-28'
    entries = @()
    referencePages = $reference
}
$bytes = [Text.Encoding]::UTF8.GetBytes(($package | ConvertTo-Json -Depth 8 -Compress))
$file = [IO.File]::Create($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output))
try {
    $gzip = [IO.Compression.GZipStream]::new($file, [IO.Compression.CompressionLevel]::SmallestSize)
    try { $gzip.Write($bytes, 0, $bytes.Length) }
    finally { $gzip.Dispose() }
}
finally { $file.Dispose() }
"Arduino reference articles: $($reference.Count)"
