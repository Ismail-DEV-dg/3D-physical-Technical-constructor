[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $WorkDirectory,
    [Parameter(Mandatory)] [string] $ClangLibrary,
    [Parameter(Mandatory)] [string] $ClangResources,
    [Parameter(Mandatory)] [string] $ArduinoCli,
    [Parameter(Mandatory)] [string] $CliConfig,
    [Parameter(Mandatory)] [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
$WorkDirectory = (Resolve-Path -LiteralPath $WorkDirectory).Path
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$root = Split-Path -Parent $CliConfig
$env:TEMP = $WorkDirectory
$env:TMP = $WorkDirectory
$catalog = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'avr-sources.json') -Raw | ConvertFrom-Json
$sourceDirectory = Join-Path $WorkDirectory 'catalog-headers'
$null = New-Item -ItemType Directory -Path $sourceDirectory -Force
$sketch = Join-Path $sourceDirectory 'catalog-headers.ino'

# The build recipe resolves library and variant paths for each FQBN.
$includes = @(
    'Arduino.h', 'WCharacter.h', 'Wire.h', 'SPI.h', 'EEPROM.h', 'SoftwareSerial.h',
    'Servo.h', 'Stepper.h', 'LiquidCrystal.h', 'SD.h', 'Ethernet.h',
    'avr/io.h', 'avr/interrupt.h', 'avr/pgmspace.h', 'avr/sleep.h', 'avr/wdt.h',
    'avr/eeprom.h', 'util/delay.h', 'util/atomic.h', 'util/twi.h',
    'stddef.h', 'stdint.h', 'inttypes.h', 'stdlib.h', 'string.h', 'stdio.h',
    'math.h', 'ctype.h', 'time.h', 'stdbool.h', 'limits.h', 'assert.h'
)
$sourceLines = @($includes | ForEach-Object { "#include <$_>" })
$sourceLines += 'void setup() {}', 'void loop() {}'
$sourceLines | Set-Content -LiteralPath $sketch -Encoding ascii

$units = @(
    foreach ($board in @('Uno', 'Nano')) {
        $fqbn = if ($board -eq 'Uno') { 'arduino:avr:uno' } else { 'arduino:avr:nano:cpu=atmega328' }
        $build = Join-Path $sourceDirectory $board
        $compileArgs = @('--config-file', $CliConfig, 'compile', '--fqbn', $fqbn, '--build-path', $build,
            '--only-compilation-database', $sourceDirectory)
        & $ArduinoCli @compileArgs | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Arduino CLI could not resolve the compilation flags for $board." }
        $commands = Get-Content -LiteralPath (Join-Path $build 'compile_commands.json') -Raw | ConvertFrom-Json
        $recipe = $commands | Where-Object file -like '*catalog-headers.ino.cpp' | Select-Object -First 1
        if (!$recipe) { throw "The Arduino CLI compilation database is missing the $board sketch." }
        $gcc = Split-Path -Parent (Split-Path -Parent $recipe.arguments[0])
        $flags = @($recipe.arguments | Where-Object { $_ -match '^-I|^-D|^-std=|^-mmcu=' })
        @{
            board = $board
            source = (Join-Path $build 'sketch/catalog-headers.ino.cpp')
            arguments = $flags + @('-x', 'c++', '--target=avr', '-resource-dir', $ClangResources,
                '-isystem', (Join-Path $gcc 'avr/include'), '-Os', '-fno-exceptions')
            expectedWarnings = @("unknown attribute '__progmem__'", "unknown attribute 'externally_visible'")
        }
    }
)

dotnet build (Join-Path $PSScriptRoot 'ApiCatalogGenerator.csproj') -c Release --nologo | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Could not build the API catalog generator.' }

foreach ($package in $catalog.packages) {
    $archive = Get-ChildItem -LiteralPath (Join-Path $root 'downloads') -Recurse -Filter $package.archive |
        Select-Object -First 1
    if (!$archive -or (Get-FileHash -LiteralPath $archive.FullName -Algorithm SHA256).Hash -ne $package.source.sha256) {
        throw "The pinned archive for $($package.id) is missing or its SHA-256 differs."
    }

    $input = @{
        compilerLibrary = $ClangLibrary
        packageId = $package.id
        source = $package.source
        generatedOn = $catalog.generatedOn
        translationUnits = $units
        roots = @(
            foreach ($item in $package.roots) {
                $headerRoot = @{directory = (Join-Path $root $item.path); sourcePrefix = $item.sourcePrefix}
                if ($item.library) { $headerRoot.library = $item.library }
                if ($item.requiresInclude) { $headerRoot.requiresInclude = $true }
                if ($item.publicHeaders) { $headerRoot.publicHeaders = @($item.publicHeaders) }
                $headerRoot
            }
        )
    }
    $manifest = Join-Path $sourceDirectory "$($package.id).json"
    $input | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $manifest -Encoding utf8
    $output = Join-Path $OutputDirectory "$($package.id).json.gz"
    dotnet (Join-Path $PSScriptRoot 'bin/Release/net8.0/ApiCatalogGenerator.dll') $manifest $output
    if ($LASTEXITCODE -ne 0) { throw "Could not generate $($package.id)." }
}
