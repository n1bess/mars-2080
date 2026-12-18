# Shared settings for the build and test scripts. Dot-source it: . "$PSScriptRoot\common.ps1"
$Root = Split-Path -Parent $PSScriptRoot
$Results = Join-Path $Root 'TestResults'
$TestExe = Join-Path $Root 'Build\Test\Mars 2080.exe'

# The Unity editor: $env:UNITY_EDITOR, or the Unity Hub folder of the version the project uses
function Get-UnityEditor {
    if ($env:UNITY_EDITOR) { return $env:UNITY_EDITOR }
    $line = Get-Content (Join-Path $Root 'ProjectSettings\ProjectVersion.txt') | Where-Object { $_ -like 'm_EditorVersion:*' } | Select-Object -First 1
    $version = $line.Split(':')[1].Trim()
    return "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
}

# Runs an editor method of MarsGame.EditorTools.ProjectSetup in batch mode; returns the exit code
function Invoke-Unity([string]$Method) {
    New-Item -ItemType Directory -Force $Results | Out-Null
    $log = Join-Path $Results "unity-$Method.log"
    $arguments = @('-batchmode', '-quit', '-projectPath', "`"$Root`"", '-buildTarget', 'Win64',
        '-executeMethod', "MarsGame.EditorTools.ProjectSetup.$Method", '-logFile', "`"$log`"")
    $process = Start-Process -FilePath (Get-UnityEditor) -ArgumentList $arguments -PassThru -Wait
    Select-String -Path $log -Pattern 'error CS|warning CS|Shader error|Exception:|\[Mars\]|Build failed' |
        ForEach-Object { $_.Line } | Select-Object -Unique -First 40 | ForEach-Object { Write-Host $_ }
    Write-Host "Unity $Method exit code: $($process.ExitCode)"
    return $process.ExitCode
}

# Builds the development version (with the test modes) unless told not to
function Build-TestVersion([switch]$Skip) {
    if ($Skip) { return $true }
    return ((Invoke-Unity 'BuildDevelopment') -eq 0)
}

# Starts the test version with a result folder; returns the process
function Start-TestGame([string]$Name, [string[]]$Arguments, [int]$Width = 1600, [int]$Height = 900) {
    $dir = Join-Path $Results $Name
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $dir | Out-Null
    $all = @('-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-logFile', "`"$dir\player.log`"") + $Arguments
    return Start-Process -FilePath $TestExe -ArgumentList $all -PassThru
}

# Waits for a test game, stops it after the time limit, and prints its report and any exceptions
function Wait-TestGame([string]$Name, $Process, [int]$Seconds, [string]$Pattern = 'FAIL|RESULT') {
    if (-not $Process.WaitForExit($Seconds * 1000)) { "$Name timed out"; Stop-Process -Id $Process.Id }
    "== $Name exited: $($Process.ExitCode)"
    $dir = Join-Path $Results $Name
    if (Test-Path "$dir\report.txt") { Get-Content "$dir\report.txt" -Encoding UTF8 | Select-String -Pattern $Pattern | ForEach-Object { $_.Line } }
    if (Test-Path "$dir\player.log") { Select-String -Path "$dir\player.log" -Pattern 'Exception' | Select-Object -First 8 | ForEach-Object { $_.Line } }
}
