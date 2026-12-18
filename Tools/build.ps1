# Builds the game with the Unity editor in batch mode.
#   .\Tools\build.ps1              Windows and Linux release versions -> Build\Windows, Build\Linux (one build stamp,
#                                  so both can play LAN games together)
#   .\Tools\build.ps1 -Windows     only the Windows version
#   .\Tools\build.ps1 -Linux       only the Linux version (needs the Unity module "Linux Build Support (Mono)")
#   .\Tools\build.ps1 -Development test version -> Build\Test (Windows, with the automated test modes)
param([switch]$Windows, [switch]$Linux, [switch]$Development)
. "$PSScriptRoot\common.ps1"
$method = if ($Development) { 'BuildDevelopment' }
    elseif ($Windows -and -not $Linux) { 'BuildRelease' }
    elseif ($Linux -and -not $Windows) { 'BuildLinux' }
    else { 'BuildReleases' }
$code = Invoke-Unity $method
exit $code
