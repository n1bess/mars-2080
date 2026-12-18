# Balance tests: every combat unit against every other of the same worth, then nine whole AI-against-AI
# matches at four times the speed, three at a time. Takes about an hour.
#   .\Tools\balance.ps1 -NoMatrix    only the AI matches
param([switch]$NoMatrix, [switch]$NoBuild)
. "$PSScriptRoot\common.ps1"
if (-not (Build-TestVersion -Skip:$NoBuild)) { 'Build failed, no test'; exit 1 }
if (-not $NoMatrix) {
    $process = Start-TestGame 'balance' @('-balance', '-playtest', "`"$(Join-Path $Results 'balance')`"") 960 540
    Wait-TestGame 'balance' $process 1500 '.'
}
# Blue faction, red faction, blue personality, red personality, difficulty, map seed
$duels = @(
    @('d1', 'Tharsis,SolarUnion,Economic,Economic,Normal,11'), @('d2', 'SolarUnion,Tharsis,Economic,Economic,Normal,11'),
    @('d3', 'Tharsis,SolarUnion,Aggressive,Fortress,Normal,23'), @('d4', 'SolarUnion,Tharsis,Aggressive,Fortress,Normal,23'),
    @('d5', 'Tharsis,SolarUnion,Aggressive,Economic,Normal,37'), @('d6', 'SolarUnion,Tharsis,Aggressive,Economic,Normal,37'),
    @('d7', 'Tharsis,SolarUnion,Aggressive,Aggressive,Hard,41'), @('d8', 'SolarUnion,Tharsis,Aggressive,Aggressive,Hard,41'),
    @('d9', 'Tharsis,SolarUnion,Fortress,Economic,Hard,53')
)
for ($i = 0; $i -lt $duels.Count; $i += 3) {
    $batch = @()
    foreach ($duel in $duels[$i..([Math]::Min($i + 2, $duels.Count - 1))]) {
        $batch += , @($duel[0], (Start-TestGame $duel[0] @('-duel', $duel[1], '-playtest', "`"$(Join-Path $Results $duel[0])`"") 960 540))
    }
    foreach ($entry in $batch) { Wait-TestGame $entry[0] $entry[1] 1500 'Duel on|WINNER|FAIL' }
}
