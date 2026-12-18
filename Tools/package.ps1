# Packs the release versions for handing out, each with a "Mars 2080" folder inside:
#   Build\Windows -> "Build\Mars 2080 <version> Windows.zip"
#   Build\Linux   -> "Build\Mars 2080 <version> Linux.tar.gz" (tar keeps the program's executable flag)
# The version comes from Assets\Scripts\Core\BuildInfo.cs, e.g. 0.9.0-rc3 -> "0.9.0 RC3".
# Without switches it packs every version that has been built.
param([switch]$Windows, [switch]$Linux)
. "$PSScriptRoot\common.ps1"
if (-not $Windows -and -not $Linux) { $Windows = $true; $Linux = $true; $quiet = $true }
$line = Select-String -Path (Join-Path $Root 'Assets\Scripts\Core\BuildInfo.cs') -Pattern 'Version = "([^"]+)"' | Select-Object -First 1
$version = $line.Matches[0].Groups[1].Value.Replace('-rc', ' RC')

# Files that go into the package: everything except the debug files Unity leaves beside the game
function Get-ShippedFiles([string]$source) {
    Get-ChildItem $source -Recurse -File | Where-Object {
        $_.FullName -notlike '*DontShip*' -and $_.FullName -notlike '*DoNotShip*' -and $_.Name -notlike '*_s.debug'
    }
}

function New-WindowsZip {
    $source = Join-Path $Root 'Build\Windows'
    if (-not (Test-Path "$source\Mars 2080.exe")) { if (-not $quiet) { 'No Windows version yet: run .\Tools\build.ps1 first' }; return }
    $zip = Join-Path $Root "Build\Mars 2080 $version Windows.zip"
    Remove-Item $zip -Force -ErrorAction SilentlyContinue
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
    foreach ($file in Get-ShippedFiles $source) {
        $relative = $file.FullName.Substring($source.Length + 1).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, "Mars 2080/$relative", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    $archive.Dispose()
    "Created $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"
}

# ---- A small tar writer (ustar with GNU long names), so no Linux tools are needed ----

function Write-Octal([byte[]]$header, [int]$offset, [int]$length, [long]$value) {
    $text = [Convert]::ToString($value, 8).PadLeft($length - 1, '0')
    [System.Text.Encoding]::ASCII.GetBytes($text).CopyTo($header, $offset)
}

function Write-TarHeader($stream, [string]$name, [long]$size, [int]$mode, [long]$mtime, [char]$type) {
    $header = New-Object byte[] 512
    $nameBytes = [System.Text.Encoding]::UTF8.GetBytes($name)
    [Array]::Copy($nameBytes, $header, [Math]::Min($nameBytes.Length, 100))
    Write-Octal $header 100 8 $mode
    Write-Octal $header 108 8 0
    Write-Octal $header 116 8 0
    Write-Octal $header 124 12 $size
    Write-Octal $header 136 12 $mtime
    $header[156] = [byte]$type
    [System.Text.Encoding]::ASCII.GetBytes("ustar  `0").CopyTo($header, 257)
    for ($i = 148; $i -lt 156; $i++) { $header[$i] = 32 }
    $sum = 0; foreach ($b in $header) { $sum += $b }
    [System.Text.Encoding]::ASCII.GetBytes([Convert]::ToString($sum, 8).PadLeft(6, '0') + "`0 ").CopyTo($header, 148)
    $stream.Write($header, 0, 512)
}

function Write-TarPadding($stream, [long]$size) {
    $rest = (512 - ($size % 512)) % 512
    if ($rest -gt 0) { $stream.Write((New-Object byte[] $rest), 0, $rest) }
}

function Add-TarFile($stream, [string]$name, [string]$path, [int]$mode) {
    $nameBytes = [System.Text.Encoding]::UTF8.GetBytes($name)
    if ($nameBytes.Length -gt 99) {
        # GNU long name: a pseudo entry holding the full path
        $long = $nameBytes + [byte[]](0)
        Write-TarHeader $stream '././@LongLink' $long.Length 420 0 'L'
        $stream.Write($long, 0, $long.Length)
        Write-TarPadding $stream $long.Length
    }
    $item = Get-Item -LiteralPath $path
    $mtime = [long]($item.LastWriteTimeUtc - [DateTime]'1970-01-01').TotalSeconds
    Write-TarHeader $stream $name $item.Length $mode $mtime '0'
    $reader = [System.IO.File]::OpenRead($path)
    try { $reader.CopyTo($stream) } finally { $reader.Dispose() }
    Write-TarPadding $stream $item.Length
}

function New-LinuxTarball {
    $source = Join-Path $Root 'Build\Linux'
    if (-not (Test-Path "$source\Mars 2080.x86_64")) { if (-not $quiet) { 'No Linux version yet: run .\Tools\build.ps1 -Linux first' }; return }
    $tarball = Join-Path $Root "Build\Mars 2080 $version Linux.tar.gz"
    Remove-Item $tarball -Force -ErrorAction SilentlyContinue
    $file = [System.IO.File]::Create($tarball)
    $gzip = New-Object System.IO.Compression.GZipStream($file, [System.IO.Compression.CompressionLevel]::Optimal)
    try {
        foreach ($item in Get-ShippedFiles $source) {
            $relative = $item.FullName.Substring($source.Length + 1).Replace('\', '/')
            # The program and the libraries are executable (rwxr-xr-x), everything else rw-r--r--
            $mode = if ($item.Name -like '*.x86_64' -or $item.Name -like '*.so' -or $item.Name -like '*.so.*') { 493 } else { 420 }
            Add-TarFile $gzip "Mars 2080/$relative" $item.FullName $mode
        }
        $end = New-Object byte[] 1024
        $gzip.Write($end, 0, 1024)
    }
    finally { $gzip.Dispose(); $file.Dispose() }
    "Created $tarball ($([math]::Round((Get-Item $tarball).Length / 1MB, 1)) MB)"
}

if ($Windows) { New-WindowsZip }
if ($Linux) { New-LinuxTarball }
