[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $WorkDirectory,
    [Parameter(Mandatory)] [string] $LibrariesDirectory,
    [Parameter(Mandatory)] [string] $AvrProfile,
    [Parameter(Mandatory)] [string] $Esp32Profile,
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [string[]] $Only
)

$ErrorActionPreference = 'Stop'
$WorkDirectory = (Resolve-Path -LiteralPath $WorkDirectory).Path
$LibrariesDirectory = (Resolve-Path -LiteralPath $LibrariesDirectory).Path
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$stage = Join-Path $WorkDirectory 'library-catalog'
$null = New-Item -ItemType Directory -Path $stage -Force
$env:TEMP = $WorkDirectory
$env:TMP = $WorkDirectory
$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'library-sources.json') -Raw | ConvertFrom-Json
$sourceProfiles = @{
    avr = Get-Content -LiteralPath $AvrProfile -Raw | ConvertFrom-Json
    esp32 = Get-Content -LiteralPath $Esp32Profile -Raw | ConvertFrom-Json
}
$compiler = Join-Path $PSScriptRoot 'bin/Release/net8.0/ApiCatalogGenerator.dll'
dotnet build (Join-Path $PSScriptRoot 'ApiCatalogGenerator.csproj') -c Release --nologo | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Could not build the API catalog generator.' }

function Library-Directory($Library) {
    $base = Join-Path $LibrariesDirectory ([IO.Path]::GetFileNameWithoutExtension($Library.archive))
    if ($Library.subdirectory) { Join-Path $base $Library.subdirectory } else { $base }
}

function Read-Package([string] $Path) {
    $file = [IO.File]::OpenRead($Path)
    try {
        $gzip = [IO.Compression.GZipStream]::new($file, [IO.Compression.CompressionMode]::Decompress)
        try {
            $reader = [IO.StreamReader]::new($gzip)
            try { $reader.ReadToEnd() | ConvertFrom-Json }
            finally { $reader.Dispose() }
        }
        finally { $gzip.Dispose() }
    }
    finally { $file.Dispose() }
}

function Write-Package([string] $Path, $Package) {
    $bytes = [Text.Encoding]::UTF8.GetBytes(($Package | ConvertTo-Json -Depth 20 -Compress))
    $file = [IO.File]::Create($Path)
    try {
        $gzip = [IO.Compression.GZipStream]::new($file, [IO.Compression.CompressionLevel]::SmallestSize)
        try { $gzip.Write($bytes, 0, $bytes.Length) }
        finally { $gzip.Dispose() }
    }
    finally { $file.Dispose() }
}

$archives = @{}
foreach ($library in $config.packages) {
    $archive = Join-Path $LibrariesDirectory $library.archive
    if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive).Hash -ne $library.source.sha256) {
        throw "The pinned archive $($library.archive) is missing or has the wrong SHA-256."
    }
    $archives[$library.id] = Library-Directory $library
}

$results = @(
    foreach ($library in $config.packages) {
        if ($Only -and $library.id -notin $Only) { continue }
        $sourceFile = Join-Path $stage "$($library.id).cpp"
        @('#include <Arduino.h>') + @($library.headers | ForEach-Object { "#include <$_>" }) |
            Set-Content -LiteralPath $sourceFile -Encoding ascii
        $entries = [Collections.Generic.List[object]]::new()
        $directory = $archives[$library.id]
        $includes = @("-I$directory") + @($library.dependencies | ForEach-Object { "-I$($archives[$_])" })
        foreach ($target in $library.targets) {
            $profiles = $sourceProfiles[$target]
            $units = if ($target -eq 'esp32') { @($profiles.translationUnits[0]) } else { @($profiles.translationUnits) }
            $inputFile = Join-Path $stage "$($library.id)-$target.json"
            $packFile = Join-Path $stage "$($library.id)-$target.json.gz"
            $logFile = Join-Path $stage "$($library.id)-$target.log"
            $targetFlags = if ($target -eq 'avr') { @($library.avrFlags | Where-Object { $_ }) } else { @() }
            @{
                compilerLibrary = $profiles.compilerLibrary
                packageId = "$($library.id)-$target"
                source = $library.source
                generatedOn = $config.generatedOn
                roots = @(@{
                    directory = $directory
                    sourcePrefix = $library.subdirectory
                    library = $library.source.id
                    includeAs = $library.headers[0]
                    requiresInclude = $true
                })
                translationUnits = @(
                    foreach ($unit in $units) {
                        @{
                            board = $unit.board
                            source = $sourceFile
                            arguments = $includes + @($targetFlags | Where-Object { $_ }) + @($unit.arguments)
                            expectedWarnings = @($unit.expectedWarnings) + @(
                                $library.expectedWarnings | Where-Object { $_ }
                            )
                        }
                    }
                )
            } | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $inputFile -Encoding utf8
            & dotnet $compiler $inputFile $packFile *> $logFile
            if ($LASTEXITCODE -eq 0) {
                $part = Read-Package $packFile
                $entries.AddRange([object[]]$part.entries)
                [pscustomobject]@{id=$library.id; target=$target; count=$part.entries.Count; diagnostic=$null}
            } else {
                $diagnostic = (Get-Content -LiteralPath $logFile | Select-Object -Skip 1 -First 1)
                Write-Warning "$($library.id) ($target) failed. $diagnostic"
                [pscustomobject]@{id=$library.id; target=$target; count=0; diagnostic=$diagnostic}
            }
        }
        if ($entries.Count -gt 0) {
            Write-Package (Join-Path $OutputDirectory "$($library.id).json.gz") ([ordered]@{
                schemaVersion = 1
                id = $library.id
                source = $library.source
                generatedOn = $config.generatedOn
                entries = $entries.ToArray()
            })
        }
    }
)
$results | Format-Table id,target,count -AutoSize
$results | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $stage 'results.json') -Encoding utf8
