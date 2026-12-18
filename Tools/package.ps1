# Packs the release version (Build\Windows) into "Build\Mars 2080 <version>.zip" with a "Mars 2080" folder inside.
# The version comes from Assets\Scripts\Core\BuildInfo.cs, e.g. 0.9.0-rc2 -> "0.9.0 RC2".
. "$PSScriptRoot\common.ps1"
$source = Join-Path $Root 'Build\Windows'
if (-not (Test-Path "$source\Mars 2080.exe")) { 'No release version yet: run .\Tools\build.ps1 first'; exit 1 }
$line = Select-String -Path (Join-Path $Root 'Assets\Scripts\Core\BuildInfo.cs') -Pattern 'Version = "([^"]+)"' | Select-Object -First 1
$version = $line.Matches[0].Groups[1].Value.Replace('-rc', ' RC')
$zip = Join-Path $Root "Build\Mars 2080 $version.zip"
Remove-Item $zip -Force -ErrorAction SilentlyContinue
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
foreach ($file in Get-ChildItem $source -Recurse -File) {
    # Debug files Unity leaves beside the game for crash reports stay out
    if ($file.FullName -like '*DontShip*' -or $file.FullName -like '*DoNotShip*') { continue }
    $relative = $file.FullName.Substring($source.Length + 1).Replace('\', '/')
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, "Mars 2080/$relative", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
}
$archive.Dispose()
"Created $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"
