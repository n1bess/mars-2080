# Writes the software bill of materials (SPDX 2.3, JSON) to sbom.spdx.json.
# Sources: the game version (BuildInfo.cs), the Unity version (ProjectVersion.txt), the resolved Unity packages
# (Packages\packages-lock.json) and the third-party runtime files Unity puts beside the game (Build\Windows).
# Run it after .\Tools\build.ps1, so the runtime file versions are those of the release.
. "$PSScriptRoot\common.ps1"

function Get-SpdxId([string]$name) { 'SPDXRef-' + ($name -replace '[^A-Za-z0-9.\-]', '-') }

$version = (Select-String -Path (Join-Path $Root 'Assets\Scripts\Core\BuildInfo.cs') -Pattern 'Version = "([^"]+)"').Matches[0].Groups[1].Value
$unity = ((Get-Content (Join-Path $Root 'ProjectSettings\ProjectVersion.txt') | Where-Object { $_ -like 'm_EditorVersion:*' }) -split ':')[1].Trim()
$lock = Get-Content (Join-Path $Root 'Packages\packages-lock.json') -Raw | ConvertFrom-Json
$release = Join-Path $Root 'Build\Windows'

$packages = New-Object System.Collections.ArrayList
$relationships = New-Object System.Collections.ArrayList
$game = 'SPDXRef-Package-Mars-2080'
[void]$relationships.Add([ordered]@{ spdxElementId = 'SPDXRef-DOCUMENT'; relationshipType = 'DESCRIBES'; relatedSpdxElement = $game })
[void]$packages.Add([ordered]@{
    SPDXID = $game; name = 'Mars 2080'; versionInfo = $version; supplier = 'Organization: Mars 2080 authors'
    downloadLocation = 'NOASSERTION'; filesAnalyzed = $false; primaryPackagePurpose = 'APPLICATION'
    licenseConcluded = 'GPL-3.0-only'; licenseDeclared = 'GPL-3.0-only'; copyrightText = 'NOASSERTION'
    licenseComments = 'GPL-3.0-only with an additional permission under section 7 for linking with the Unity engine, its packages and the libraries Unity ships with games (LICENSE-EXCEPTION.md)'
    description = 'Real-time strategy game on Mars in 2080, made with Unity; models made with Blender'
})

function Add-Dependency($package, [string]$relation = 'DEPENDS_ON', [bool]$fromGame = $true) {
    [void]$packages.Add($package)
    if ($relation -eq 'DEPENDS_ON') { [void]$relationships.Add([ordered]@{ spdxElementId = $game; relationshipType = $relation; relatedSpdxElement = $package.SPDXID }) }
    else { [void]$relationships.Add([ordered]@{ spdxElementId = $package.SPDXID; relationshipType = $relation; relatedSpdxElement = $game }) }
}

# The engine itself: the player runtime ships with the game
Add-Dependency ([ordered]@{
    SPDXID = 'SPDXRef-Package-Unity-Engine'; name = 'Unity Engine (player runtime)'; versionInfo = $unity
    supplier = 'Organization: Unity Technologies'; downloadLocation = 'https://unity.com/releases/editor/archive'
    filesAnalyzed = $false; primaryPackagePurpose = 'FRAMEWORK'
    licenseConcluded = 'LicenseRef-Unity-Terms-of-Service'; licenseDeclared = 'LicenseRef-Unity-Terms-of-Service'; copyrightText = 'NOASSERTION'
    comment = 'Shipped as UnityPlayer.dll in the Windows version and UnityPlayer.so in the Linux version'
})

# Unity packages as Unity resolved them; built-in engine modules are part of the engine and listed once above
foreach ($property in $lock.dependencies.PSObject.Properties) {
    $name = $property.Name
    if ($name -like 'com.unity.modules.*') { continue }
    $entry = $property.Value
    $url = if ($entry.source -eq 'registry') { "https://packages.unity.com/$name/-/$name-$($entry.version).tgz" } else { 'NOASSERTION' }
    Add-Dependency ([ordered]@{
        SPDXID = Get-SpdxId "Package-$name"; name = $name; versionInfo = $entry.version
        supplier = 'Organization: Unity Technologies'; downloadLocation = $url; filesAnalyzed = $false; primaryPackagePurpose = 'LIBRARY'
        licenseConcluded = 'LicenseRef-Unity-Companion-License'; licenseDeclared = 'LicenseRef-Unity-Companion-License'; copyrightText = 'NOASSERTION'
        comment = "Unity package, source: $($entry.source), depth $($entry.depth)"
        externalRefs = @([ordered]@{ referenceCategory = 'PACKAGE-MANAGER'; referenceType = 'purl'; referenceLocator = "pkg:generic/$name@$($entry.version)" })
    })
}

# Third-party runtime files Unity places beside the game
$runtime = @(
    @('Microsoft Visual C++ Runtime', 'vcruntime140.dll', 'Microsoft Corporation', 'LicenseRef-Microsoft-Visual-CPP-Redistributable'),
    @('Microsoft DirectStorage', 'dstorage.dll', 'Microsoft Corporation', 'LicenseRef-Microsoft-DirectStorage'),
    @('Microsoft DirectX 12 Agility SDK', 'D3D12\D3D12Core.dll', 'Microsoft Corporation', 'LicenseRef-Microsoft-DirectX-Agility-SDK'),
    @('Mono runtime (Unity MonoBleedingEdge)', 'MonoBleedingEdge\EmbedRuntime\mono-2.0-bdwgc.dll', 'Unity Technologies', 'MIT'),
    @('Unity Crash Handler', 'UnityCrashHandler64.exe', 'Unity Technologies', 'LicenseRef-Unity-Terms-of-Service')
)
foreach ($item in $runtime) {
    $path = Join-Path $release $item[1]
    $fileVersion = if (Test-Path $path) { (Get-Item $path).VersionInfo.FileVersion } else { $null }
    if (-not $fileVersion) { $fileVersion = if ($item[0] -like 'Mono*' -or $item[0] -like 'Unity*') { $unity } else { 'NOASSERTION' } }
    Add-Dependency ([ordered]@{
        SPDXID = Get-SpdxId "Package-$($item[0])"; name = $item[0]; versionInfo = $fileVersion
        supplier = "Organization: $($item[2])"; downloadLocation = 'NOASSERTION'; filesAnalyzed = $false; primaryPackagePurpose = 'LIBRARY'
        licenseConcluded = $item[3]; licenseDeclared = $item[3]; copyrightText = 'NOASSERTION'
        comment = if ($item[0] -like 'Mono*') { 'Shipped in both versions (Windows: MonoBleedingEdge/EmbedRuntime, Linux: Mars 2080_Data/MonoBleedingEdge)' } else { "Shipped in the Windows version as $($item[1].Replace('\', '/'))" }
    })
}

# Only in the Linux version: window decorations on Wayland desktops
Add-Dependency ([ordered]@{
    SPDXID = 'SPDXRef-Package-libdecor'; name = 'libdecor'; versionInfo = '0'; supplier = 'Organization: libdecor project'
    downloadLocation = 'https://gitlab.freedesktop.org/libdecor/libdecor'; filesAnalyzed = $false; primaryPackagePurpose = 'LIBRARY'
    licenseConcluded = 'MIT'; licenseDeclared = 'MIT'; copyrightText = 'NOASSERTION'
    comment = 'Shipped in the Linux version as libdecor-0.so.0 and libdecor-cairo.so'
})

# Tools used to make the game, not shipped with it
Add-Dependency ([ordered]@{
    SPDXID = 'SPDXRef-Package-Unity-Editor'; name = 'Unity Editor'; versionInfo = $unity; supplier = 'Organization: Unity Technologies'
    downloadLocation = 'https://unity.com/releases/editor/archive'; filesAnalyzed = $false; primaryPackagePurpose = 'APPLICATION'
    licenseConcluded = 'LicenseRef-Unity-Terms-of-Service'; licenseDeclared = 'LicenseRef-Unity-Terms-of-Service'; copyrightText = 'NOASSERTION'
}) 'BUILD_TOOL_OF'
Add-Dependency ([ordered]@{
    SPDXID = 'SPDXRef-Package-Blender'; name = 'Blender'; versionInfo = '5.3'; supplier = 'Organization: Blender Foundation'
    downloadLocation = 'https://www.blender.org/download/'; filesAnalyzed = $false; primaryPackagePurpose = 'APPLICATION'
    licenseConcluded = 'GPL-2.0-or-later'; licenseDeclared = 'GPL-2.0-or-later'; copyrightText = 'NOASSERTION'
    comment = 'Runs the scripts in Art/ that build the models (FBX in Assets/Art)'
}) 'DEV_TOOL_OF'

$licenses = @(
    @('LicenseRef-Unity-Terms-of-Service', 'Unity Terms of Service', 'https://unity.com/legal/terms-of-service'),
    @('LicenseRef-Unity-Companion-License', 'Unity Companion License', 'https://unity.com/legal/licenses/unity-companion-license'),
    @('LicenseRef-Microsoft-Visual-CPP-Redistributable', 'Microsoft Visual C++ Redistributable licence terms', 'https://visualstudio.microsoft.com/license-terms/'),
    @('LicenseRef-Microsoft-DirectStorage', 'Microsoft DirectStorage licence terms', 'https://www.nuget.org/packages/Microsoft.Direct3D.DirectStorage'),
    @('LicenseRef-Microsoft-DirectX-Agility-SDK', 'Microsoft DirectX 12 Agility SDK licence terms', 'https://www.nuget.org/packages/Microsoft.Direct3D.D3D12')
) | ForEach-Object { [ordered]@{ licenseId = $_[0]; name = $_[1]; extractedText = "See $($_[2])"; seeAlsos = @($_[2]) } }

$document = [ordered]@{
    spdxVersion = 'SPDX-2.3'; dataLicense = 'CC0-1.0'; SPDXID = 'SPDXRef-DOCUMENT'
    name = "Mars 2080 $version"
    documentNamespace = "https://github.com/n1bess/mars-2080/spdx/$version"
    creationInfo = [ordered]@{ created = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"); creators = @('Tool: Tools/sbom.ps1') }
    packages = $packages; relationships = $relationships; hasExtractedLicensingInfos = $licenses
}
$json = $document | ConvertTo-Json -Depth 8
$out = Join-Path $Root 'sbom.spdx.json'
[System.IO.File]::WriteAllText($out, $json.Replace("`r`n", "`n") + "`n", (New-Object System.Text.UTF8Encoding $false))
"Wrote $out with $($packages.Count) packages"
