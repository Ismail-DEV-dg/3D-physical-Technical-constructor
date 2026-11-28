[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $WorkDirectory,
    [Parameter(Mandatory)] [string] $ClangLibrary,
    [Parameter(Mandatory)] [string] $ClangResources,
    [Parameter(Mandatory)] [string] $Gcc,
    [Parameter(Mandatory)] [string] $Core,
    [Parameter(Mandatory)] [string] $Sdk,
    [Parameter(Mandatory)] [string] $CoreArchive,
    [Parameter(Mandatory)] [string] $SdkArchive,
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [ValidateSet('Core', 'FreeRTOS', 'Sdk')] [string] $Mode = 'Core'
)

$ErrorActionPreference = 'Stop'
$WorkDirectory = (Resolve-Path -LiteralPath $WorkDirectory).Path
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$Core = (Resolve-Path -LiteralPath $Core).Path
$Sdk = (Resolve-Path -LiteralPath $Sdk).Path
$env:TEMP = $WorkDirectory
$env:TMP = $WorkDirectory
$workspace = Join-Path $WorkDirectory "esp32-catalog-$Mode"
$null = New-Item -ItemType Directory -Path $workspace -Force
$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'esp32-sources.json') -Raw | ConvertFrom-Json
if ((Get-FileHash -LiteralPath $CoreArchive -Algorithm SHA256).Hash -ne $config.core.sha256 -or
    (Get-FileHash -LiteralPath $SdkArchive -Algorithm SHA256).Hash -ne $config.sdk.sha256) {
    throw 'ESP32 archives do not match the pinned Board Manager profile.'
}

function Read-Flags([string] $Name) {
    $flags = Get-Content -LiteralPath (Join-Path $Sdk "flags/$Name") -Raw
    $flags.Trim().Split([char[]]' ', [StringSplitOptions]::RemoveEmptyEntries) |
        ForEach-Object { $_ -replace '\\"', '"' }
}

$profile = @(
    '-DF_CPU=240000000L', '-DARDUINO=10607', '-DARDUINO_ESP32_DEV', '-DARDUINO_ARCH_ESP32',
    '-DARDUINO_BOARD="ESP32_DEV"', '-DARDUINO_VARIANT="esp32"', '-DARDUINO_PARTITION_default',
    '-DARDUINO_HOST_OS="windows"', '-DARDUINO_FQBN="esp32:esp32:esp32"', '-DESP32=ESP32',
    '-DCORE_DEBUG_LEVEL=0', '-DARDUINO_RUNNING_CORE=1', '-DARDUINO_EVENT_RUNNING_CORE=1',
    '-DARDUINO_USB_CDC_ON_BOOT=0'
)
$nativeFlags = @(Read-Flags 'cpp_flags')
$standard = $nativeFlags | Where-Object { $_.StartsWith('-std=') } | Select-Object -Last 1
$flags = @('-x','c++','--target=xtensa-esp-elf','-mcpu=esp32','-resource-dir',$ClangResources,$standard,
    '-fexceptions','-fno-rtti')
$flags += @($nativeFlags | Where-Object { $_.StartsWith('-D') })
$flags += $profile + @(Read-Flags 'defines')
$sdkFlags = @(Read-Flags 'includes')
for ($i = 0; $i -lt $sdkFlags.Count; $i += 2) {
    if ($sdkFlags[$i] -ne '-iwithprefixbefore') { throw "Unknown SDK include flag $($sdkFlags[$i])." }
    $flags += '-I' + (Join-Path $Sdk "include/$($sdkFlags[$i + 1])")
}
$flags += @(
    '-I' + (Join-Path $Sdk 'dio_qspi/include')
    '-I' + (Join-Path $Core 'cores/esp32')
    '-I' + (Join-Path $Core 'variants/esp32')
)
$libraryDirectories = @(Get-ChildItem -LiteralPath (Join-Path $Core 'libraries') -Directory | Sort-Object Name)
foreach ($library in $libraryDirectories) {
    $src = Join-Path $library.FullName 'src'
    if (Test-Path -LiteralPath $src) { $flags += '-I' + $src }
}
$nativeOutput = "" | & $Gcc -E -v -x c++ - 2>&1
if ($LASTEXITCODE -ne 0) { throw 'Could not get the target C and C++ headers from GCC.' }
$reading = $false
foreach ($line in $nativeOutput) {
    $value = [string]$line
    if ($value -eq 'End of search list.') { break }
    if ($reading) {
        $path = (Resolve-Path -LiteralPath $value.Trim()).Path
        if ($path -notmatch '[/\\]lib[/\\]gcc[/\\]') {
            $flags += '-isystem', $path
        }
    }
    if ($value -eq '#include <...> search starts here:') { $reading = $true }
}
if (!$reading) { throw 'The GCC include list was not recognized.' }

$source = if ($Mode -eq 'Core') { $config.core } else { $config.sdk }
$package = $config.packages | Where-Object mode -eq $Mode | Select-Object -First 1
$inputs = @(
    foreach ($group in $package.translationGroups) {
        $cpp = Join-Path $workspace "$($group.name).cpp"
        @('#include <Arduino.h>') + @($group.include | ForEach-Object { "#include <$_>" }) |
            Set-Content -LiteralPath $cpp -Encoding ascii
        @{
            board = 'Esp32'
            source = $cpp
            arguments = $flags
            expectedWarnings = @('empty struct has size 0 in C, size 1 in C++',
                'anonymous non-C-compatible type given name for linkage purposes',
                'overrides a member function but is not marked')
        }
    }
)
$roots = @(
    foreach ($root in $package.roots) {
        $directory = if ($Mode -eq 'Core') { $Core } else { $Sdk }
        $item = @{
            directory = Join-Path $directory $root.path
            sourcePrefix = $root.sourcePrefix
        }
        if ($root.library) { $item.library = $root.library }
        if ($root.publicHeaders) { $item.publicHeaders = @($root.publicHeaders) }
        if ($root.includeAs) { $item.includeAs = $root.includeAs }
        if ($root.requiresInclude) { $item.requiresInclude = $true }
        $item
    }
)
$input = @{
    compilerLibrary = $ClangLibrary
    packageId = $package.id
    source = $source
    generatedOn = $config.generatedOn
    roots = $roots
    translationUnits = $inputs
}
if ($package.compatibility) {
    $notes = @{}
    foreach ($property in $package.compatibility.PSObject.Properties) {
        $notes[$property.Name] = $property.Value
    }
    $input.compatibility = $notes
}
$manifest = Join-Path $workspace 'input.json'
$input | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $manifest -Encoding utf8
dotnet build (Join-Path $PSScriptRoot 'ApiCatalogGenerator.csproj') -c Release --nologo | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Could not build the API catalog generator.' }
dotnet (Join-Path $PSScriptRoot 'bin/Release/net8.0/ApiCatalogGenerator.dll') $manifest (Join-Path $OutputDirectory "$($package.id).json.gz")
if ($LASTEXITCODE -ne 0) { throw "Catalog generation failed for $Mode." }
