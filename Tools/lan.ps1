# Plays a LAN match with several copies of the test version on this computer.
#   .\Tools\lan.ps1          host and one guest
#   .\Tools\lan.ps1 -Four    four seats: host, two guests and an AI
#   .\Tools\lan.ps1 -Eight   eight seats on the huge map: host and seven guests (needs a strong computer)
# Windows may ask once to let the game through the firewall.
param([switch]$Four, [switch]$Eight, [switch]$NoBuild)
. "$PSScriptRoot\common.ps1"
if (-not (Build-TestVersion -Skip:$NoBuild)) { 'Build failed, no test'; exit 1 }
$roles = if ($Eight) { @('host', 'g1', 'g2', 'g3', 'g4', 'g5', 'g6', 'g7') } elseif ($Four) { @('host', 'g1', 'g2') } else { @('host', 'guest') }
$processes = @{}
foreach ($role in $roles) {
    $name = "lan_$role"
    $kind = if ($role -eq 'host') { 'host' } else { 'guest' }
    $arguments = @('-lantest', $kind, "`"$(Join-Path $Results $name)`"")
    if ($Eight) { $arguments += '-lan8' } elseif ($Four) { $arguments += '-lan4' }
    # Eight windows share the screen: the guests run small
    $width, $height = if ($Eight -and $role -ne 'host') { 640, 360 } else { 1280, 720 }
    $processes[$role] = Start-TestGame $name $arguments $width $height
    "started $role, process $($processes[$role].Id)"
    Start-Sleep -Seconds $(if ($Eight -or $Four) { 8 } else { 4 })
}
$limit = if ($Eight) { 900 } else { 540 }
foreach ($role in ($roles | Sort-Object { $_ -eq 'host' })) { Wait-TestGame "lan_$role" $processes[$role] $limit }
