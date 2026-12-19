# Builds the test version, then plays the automated test modes one after another.
# Each mode writes report.txt, screenshots and player.log to TestResults\<mode>.
#   .\Tools\test.ps1                         every mode
#   .\Tools\test.ps1 -Modes combat,final     only these
#   .\Tools\test.ps1 -NoBuild                use the test version as it is
param([string[]]$Modes = @('final', 'four', 'eight', 'weather', 'expansion', 'full', 'combat', 'ai'), [switch]$NoBuild)
. "$PSScriptRoot\common.ps1"
# Mode -> extra argument and time limit in seconds
$all = @{
    final = @('-final', 420); four = @('-four', 300); eight = @('-eight', 420); weather = @('-weather', 420); expansion = @('-expansion', 600)
    full = @($null, 540); combat = @('-combat', 300); ai = @('-ai', 600)
    showcase = @('-showcase', 240); gallery = @('-gallery', 600); speed = @('-speed', 300); vents = @('-vents', 1800)
}
if (-not (Build-TestVersion -Skip:$NoBuild)) { 'Build failed, no test'; exit 1 }
$failed = 0
foreach ($name in $Modes) {
    $mode = $all[$name]
    if (-not $mode) { "Unknown mode $name (known: $($all.Keys -join ', '))"; $failed++; continue }
    $dir = Join-Path $Results $name
    $flag = if ($name -eq 'showcase') { '-showcase' } else { '-playtest' }
    $extra = @(); if ($mode[0] -and $name -ne 'showcase') { $extra += $mode[0] }
    $process = Start-TestGame $name ($extra + @($flag, "`"$dir`""))
    Wait-TestGame $name $process $mode[1]
    if ($process.ExitCode -ne 0) { $failed++ }
}
"$failed of $($Modes.Count) modes failed"
exit $failed
