# Attacks a LAN host on this computer while .\Tools\lan.ps1 runs (start both at once): oversized and malformed
# messages, many idle connections and fake game announcements with markup. The host and the match must carry on.
param([int]$Delay = 25)
$port = 47820
Start-Sleep -Seconds $Delay
function Open() { $c = New-Object Net.Sockets.TcpClient; $c.Connect('127.0.0.1', $port); $c }
function Frame([byte[]]$body) { [BitConverter]::GetBytes([int]$body.Length) + $body }
$log = @()
try {
    # 1. Claims a 2 GB message
    $c = Open; $s = $c.GetStream(); $h = [BitConverter]::GetBytes([int]2000000000); $s.Write($h, 0, 4); Start-Sleep 1; $c.Close(); $log += 'huge header sent'
    # 2. An order (kind 1?) with a billion units, before any hello
    $c = Open; $s = $c.GetStream()
    $body = [byte[]](@(3) + @(0) + [BitConverter]::GetBytes([int]1000000000)); $f = Frame $body; $s.Write($f, 0, $f.Length); Start-Sleep 1; $c.Close(); $log += 'bad order sent'
    # 3. Garbage of every message kind
    $rand = New-Object Random 7
    for ($k = 0; $k -lt 20; $k++) {
        $c = Open; $s = $c.GetStream()
        $g = New-Object byte[] 300; $rand.NextBytes($g); $g[0] = [byte]$k; $f = Frame $g; $s.Write($f, 0, $f.Length); Start-Sleep -Milliseconds 200; $c.Close()
    }
    $log += 'garbage sent'
    # 4. Twenty idle connections that never say hello
    $idle = @(); for ($i = 0; $i -lt 20; $i++) { try { $idle += Open } catch { } }
    $log += "idle connections opened: $($idle.Count)"
    # 5. Fake announcements with markup
    $u = New-Object Net.Sockets.UdpClient; $u.EnableBroadcast = $true
    $note = [Text.Encoding]::UTF8.GetBytes('MARS2080|<size=200><color=red>FAKE</color></size>' + ('X' * 300) + '|0.0|1|4')
    for ($i = 0; $i -lt 5; $i++) { $u.Send($note, $note.Length, (New-Object Net.IPEndPoint([Net.IPAddress]::Loopback, 47821))) | Out-Null; Start-Sleep 1 }
    $log += 'fake announcements sent'
    # 6. A hello with a 200 KB nickname full of markup, then a flood of ready messages (stage 10)
    $c = Open; $s = $c.GetStream()
    $buffer = New-Object IO.MemoryStream; $writer = New-Object IO.BinaryWriter($buffer, [Text.Encoding]::UTF8)
    $writer.Write([byte]1); $writer.Write('0.0.0+fake'); $writer.Write('token'); $writer.Write('<size=300><color=red>EVIL</color>' + ("`a" * 100) + ('<b>' * 50000)); $writer.Flush()
    $f = Frame $buffer.ToArray(); $s.Write($f, 0, $f.Length)
    for ($i = 0; $i -lt 200; $i++) { $f = Frame ([byte[]](13, 1)); try { $s.Write($f, 0, $f.Length) } catch { break } }
    Start-Sleep 1; $c.Close(); $log += 'hello with a huge nickname and a ready flood sent'
    Start-Sleep -Seconds 30
    $alive = 0; foreach ($c in $idle) { try { $c.Client.Poll(0, [Net.Sockets.SelectMode]::SelectRead) | Out-Null; if ($c.Client.Available -eq 0 -and $c.Client.Poll(1000, [Net.Sockets.SelectMode]::SelectRead)) { } else { $alive++ } } catch { } }
    $log += "idle connections still open after 55 s: $alive"
    foreach ($c in $idle) { $c.Close() }
} catch { $log += "error: $_" }
$log
