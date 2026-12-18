# Plays a LAN match with several copies of the test version on this computer.
#   .\Tools\lan.ps1          host and one guest
#   .\Tools\lan.ps1 -Four    four seats: host, two guests and an AI
# Windows may ask once to let the game through the firewall.
param([switch]$Four, [switch]$NoBuild)
. "$PSScriptRoot\common.ps1"
if (-not (Build-TestVersion -Skip:$NoBuild)) { 'Build failed, no test'; exit 1 }
$roles = if ($Four) { @('host', 'g1', 'g2') } else { @('host', 'guest') }
$processes = @{}
foreach ($role in $roles) {
    $name = "lan_$role"
    $kind = if ($role -eq 'host') { 'host' } else { 'guest' }
    $arguments = @('-lantest', $kind, "`"$(Join-Path $Results $name)`"")
    if ($Four) { $arguments += '-lan4' }
    $processes[$role] = Start-TestGame $name $arguments 1280 720
    "started $role, process $($processes[$role].Id)"
    Start-Sleep -Seconds $(if ($Four) { 8 } else { 4 })
}
foreach ($role in ($roles | Sort-Object { $_ -eq 'host' })) { Wait-TestGame "lan_$role" $processes[$role] 540 }
