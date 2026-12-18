# Builds the game with the Unity editor in batch mode.
#   .\Tools\build.ps1              release version  -> Build\Windows
#   .\Tools\build.ps1 -Development test version     -> Build\Test (with the automated test modes)
param([switch]$Development)
. "$PSScriptRoot\common.ps1"
$code = Invoke-Unity $(if ($Development) { 'BuildDevelopment' } else { 'BuildRelease' })
exit $code
