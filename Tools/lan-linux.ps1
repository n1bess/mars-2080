# Plays a LAN match between the Windows and the Linux test version on this computer, the Linux one in WSL.
# Needs WSL 2 with an Ubuntu distribution in mirrored networking mode, so both reach each other on 127.0.0.1:
#   %UserProfile%\.wslconfig:  [wsl2]  networkingMode=mirrored
#   .\Tools\lan-linux.ps1              Windows hosts, Linux joins
#   .\Tools\lan-linux.ps1 -LinuxHost   Linux hosts, Windows joins
#   -Gpu         the Linux game draws on the graphics card through WSLg's Direct3D 12 driver instead of the CPU (llvmpipe)
#                (about 60 fps instead of about 1 fps for a host)
param([switch]$LinuxHost, [switch]$NoBuild, [switch]$Gpu, [string]$Distribution = 'Ubuntu')
. "$PSScriptRoot\common.ps1"
if (-not $NoBuild -and (Invoke-Unity 'BuildDevelopmentBoth') -ne 0) { 'Build failed, no test'; exit 1 }

# C:\Users\... as WSL sees it: /mnt/c/Users/...
function ConvertTo-WslPath([string]$Path) {
    $full = [System.IO.Path]::GetFullPath($Path)
    return '/mnt/' + $full.Substring(0, 1).ToLower() + $full.Substring(2).Replace('\', '/')
}

$linuxExe = ConvertTo-WslPath (Join-Path $Root 'Build\TestLinux\Mars 2080.x86_64')

function Start-LinuxGame([string]$Name, [string]$Kind) {
    $dir = Join-Path $Results $Name
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    $wslDir = ConvertTo-WslPath $dir
    # WSLg offers OpenGL through Mesa; its Vulkan support is not reliable enough for a test
    $arguments = @('-d', $Distribution, '--')
    if ($Gpu) { $arguments += @('env', 'GALLIUM_DRIVER=d3d12') }
    $arguments += @("`"$linuxExe`"")
    $arguments += @('-force-glcore', '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720')
    $arguments += @('-logFile', "`"$wslDir/player.log`"", '-lantest', $Kind, "`"$wslDir`"")
    return Start-Process -FilePath 'wsl.exe' -ArgumentList $arguments -PassThru -WindowStyle Hidden
}

$hostName, $guestName = if ($LinuxHost) { 'lan_linux_host', 'lan_windows_guest' } else { 'lan_windows_host', 'lan_linux_guest' }
$hostProcess = if ($LinuxHost) { Start-LinuxGame $hostName 'host' } else { Start-TestGame $hostName @('-lantest', 'host', "`"$(Join-Path $Results $hostName)`"") 1280 720 }
"started host ($hostName), process $($hostProcess.Id)"
Start-Sleep -Seconds 8
$guestProcess = if ($LinuxHost) { Start-TestGame $guestName @('-lantest', 'guest', "`"$(Join-Path $Results $guestName)`"") 1280 720 } else { Start-LinuxGame $guestName 'guest' }
"started guest ($guestName), process $($guestProcess.Id)"
Wait-TestGame $guestName $guestProcess 540
Wait-TestGame $hostName $hostProcess 120
# A Linux game that outlived its time limit is stopped inside WSL, too
& wsl.exe -d $Distribution -- pkill -f 'Mars 2080.x86_64' 2>$null
# With mirrored networking WSL holds the game's port a little longer: the next test waits until it is free
for ($i = 0; $i -lt 60 -and (netstat -ano | Select-String ':47820 '); $i++) { Start-Sleep -Seconds 1 }
# The result is what both reports say, not whether pkill still found a game
$failed = @($hostName, $guestName | Where-Object { -not (Select-String -Path (Join-Path $Results "$_\report.txt") -Pattern '^RESULT: all passed' -Quiet -ErrorAction SilentlyContinue) })
if ($failed) { "Failed: $($failed -join ', ')"; exit 1 }
'Windows and Linux played together'
exit 0
