<#
.SYNOPSIS
  Server side of the manual-case flows (qa-test-plan 9.3 MC, 9.4 LC, RES-05). run.ps1 -Hook calls this script when
  the in-game QA autopilot logs "[QA] WAIT <signal> <args>". It changes the staging server, plays the other player or
  the second session of the same account, or kills the app, then the flow goes on.

  Returns "ended" when it stopped the app on purpose (the flow ends there), "go-sent" when it released the flow itself;
  otherwise run.ps1 releases it after this script returns.

  The flow's account: the autopilot writes qa/session.txt (user id and guest key) on the device; the second session of
  the same account logs in with that guest key. Operator calls go through Caddy's internal listener 127.0.0.1:28088.
  QA_HOOK_BACKGROUND=restart-api makes the background of pause-resume restart the live api (LC-01).
#>
param([string]$Signal, [string]$Arguments = "", [hashtable]$Context)
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\..\toxiproxy.ps1"
Add-Type -AssemblyName System.Net.Http
$base = "http://127.0.0.1:28088"
$toxi = "http://127.0.0.1:28474"
$bash = "C:\Program Files\Git\bin\bash.exe"
$qa = Join-Path $Context.Repo "tools\qa"
$log = Join-Path $Context.Out "hook.log"

function Write-Hook([string]$text) {
    $line = "[{0}] {1}: {2}" -f (Get-Date -Format "HH:mm:ss"), $Signal, $text
    Write-Host "    $line"
    Add-Content -Path $log -Value $line -Encoding UTF8
}

# One call; never throws on 4xx/5xx: returns status, code and the parsed body.
function Invoke-Api([string]$Method, [string]$Path, $Body = $null, [string]$Token = "") {
    $client = New-Object System.Net.Http.HttpClient
    $client.Timeout = [TimeSpan]::FromSeconds(20)
    $request = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::new($Method)), "$base$Path"
    if ($Token) { $request.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue "Bearer", $Token }
    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Depth 6 -Compress
        $request.Content = New-Object System.Net.Http.StringContent $json, ([Text.Encoding]::UTF8), "application/json"
    }
    try {
        $response = $client.SendAsync($request).Result
        $text = $response.Content.ReadAsStringAsync().Result
        $data = $null
        if ($text) { try { $data = $text | ConvertFrom-Json } catch { } }
        return [pscustomobject]@{ Status = [int]$response.StatusCode; Code = $data.code; Body = $data; Text = $text }
    }
    finally { $client.Dispose() }
}

function Get-AdminToken {
    if (-not $global:QaAdminToken) {
        $r = Invoke-Api POST "/admin/api/auth/login" @{ loginId = "admin"; password = "stage-admin-1234" }
        if ($r.Status -ne 200) { throw "admin login $($r.Status)" }
        $global:QaAdminToken = $r.Body.accessToken
    }
    return $global:QaAdminToken
}

function Invoke-Admin([string]$Method, [string]$Path, $Body = $null) {
    $r = Invoke-Api $Method "/admin/api$Path" $Body (Get-AdminToken)
    Write-Hook "operator $Method $Path -> $($r.Status) $($r.Code)"
    if ($r.Status -ge 300) { throw "operator call failed: $($r.Text)" }
    return $r.Body
}

function Invoke-Adb { & $Context.Adb -s $Context.Serial @args 2>&1 | ForEach-Object { "$_" } }

# The flow's account, from qa/session.txt on the device.
function Get-Player {
    $text = (Invoke-Adb exec-out cat "/sdcard/Android/data/$($Context.Package)/files/qa/session.txt") -join "`n"
    $p = @{}
    foreach ($line in $text -split "`n") { if ($line -match "^(\w+)=(.*)$") { $p[$Matches[1]] = $Matches[2].Trim() } }
    if (-not $p.user -or -not $p.guestKey) { throw "no qa/session.txt on the device" }
    $p.agency = (Invoke-Admin GET "/users/$($p.user)").user.agencyId
    return $p
}

# The same account in a second session (another phone).
function Get-SecondToken($player) {
    $r = Invoke-Api POST "/api/v1/auth/guest/session" @{ guestKey = $player.guestKey }
    if ($r.Status -ne 200) { throw "second session $($r.Status) $($r.Code)" }
    Write-Hook "second session of user $($player.user) logged in"
    return $r.Body.accessToken
}

function Send-Campaign([long]$agency, [long]$amount, [string]$title) {
    Invoke-Admin POST "/ops/campaigns" @{ kind = "MAIL"; title = $title; body = "QA"; currencyAmount = $amount; itemQty = 0
        segment = @{ agencyIds = @($agency) }; reason = $title } | Out-Null
}

function Clear-Mail([string]$token) {
    $r = Invoke-Api POST "/api/v1/mail/claim-all" @{} $token
    Write-Hook "second session claims the older mail -> $($r.Status)"
}

function Start-Recording([string]$token) {
    $board = (Invoke-Api GET "/api/v1/productions/board" $null $token).Body
    $genre = $board.genres | Where-Object { $_.id -eq 1 } | Select-Object -First 1
    $free = @($board.artists | Where-Object { $_.status -eq "IDLE" })
    $slots = @()
    foreach ($session in $genre.sessions) {
        $artist = $free | Where-Object { $id = $_.id; -not ($slots | Where-Object { $_.artistId -eq $id }) } | Select-Object -First 1
        if ($artist) { $slots += @{ sessionId = $session.id; artistId = $artist.id } }
    }
    $r = Invoke-Api POST "/api/v1/productions" @{ genreId = 1; slots = $slots } $token
    Write-Hook "recording started with $($slots.Count) artists -> $($r.Status) $($r.Code)"
    if ($r.Status -ne 201) { throw "recording not started: $($r.Text)" }
}

# game_config timings (TW-06). Straight to the database container: no shell quoting around the backticks.
function Set-ProductionMinutes([string]$value) {
    & docker exec -e MYSQL_PWD=stage-db-password musictycoon-stage-db-1 mysql -u music_tycoon music_tycoon -e `
        "UPDATE game_config SET value='$value' WHERE ``key``='production.minutes'" 2>&1 | Out-Null
    Write-Hook "production.minutes = $value"
}

function Set-Toxic([string]$name, [int]$latencyMs) {
    $body = @{ name = $name; type = "latency"; stream = "downstream"; attributes = @{ latency = $latencyMs } } | ConvertTo-Json -Compress
    Invoke-RestMethod -UserAgent "qa-toxiproxy-ps" -Uri "$toxi/proxies/edge_http/toxics" -Method Post -Body $body -ContentType "application/json" | Out-Null
}

function Remove-Toxic([string]$name) {
    try { Invoke-RestMethod -UserAgent "qa-toxiproxy-ps" -Uri "$toxi/proxies/edge_http/toxics/$name" -Method Delete | Out-Null } catch { }
}

$args0 = @{}
foreach ($pair in ($Arguments -split "\s+")) { if ($pair -match "^(\w+)=(.*)$") { $args0[$Matches[1]] = $Matches[2] } }

switch ($Signal) {
    # ---- MC-04 operator actions ----
    "campaign" { $p = Get-Player; Send-Campaign $p.agency 70 "QA 운영 캠페인" }
    "lock-mail" { Invoke-Admin PUT "/ops/control/channels/MAIL" @{ locked = $true; message = "QA 우편 잠금" } | Out-Null }
    "unlock-mail" { Invoke-Admin PUT "/ops/control/channels/MAIL" @{ locked = $false; message = "" } | Out-Null }
    "maintenance-on" { Invoke-Admin PUT "/ops/control/maintenance" @{ enabled = $true; message = "QA 점검 중"; allowUserIds = @() } | Out-Null }
    "maintenance-off" { Invoke-Admin PUT "/ops/control/maintenance" @{ enabled = $false; message = ""; allowUserIds = @() } | Out-Null }

    # ---- MC-02 another player in the same auction ----
    "fund" { $p = Get-Player; Invoke-Admin POST "/users/$($p.user)/grant" @{ amount = 5000; reason = "QA MC-02" } | Out-Null }
    "outbid" {
        $g = Invoke-Api POST "/api/v1/auth/guest"
        $token = $g.Body.accessToken
        $name = "Q" + (Get-Random -Minimum 1000000000 -Maximum 2000000000)
        $a = Invoke-Api POST "/api/v1/agency" @{ name = $name } $token
        # Bidding needs the free first recruit, like any new player (BID_BLOCKED otherwise).
        Invoke-Api POST "/api/v1/tutorial/open" @{} $token | Out-Null
        Invoke-Api POST "/api/v1/artists/first-recruit/open" @{} $token | Out-Null
        Invoke-Api POST "/api/v1/artists/first-recruit/confirm" @{ rollNumber = 1 } $token | Out-Null
        Invoke-Admin POST "/users/$($g.Body.userId)/grant" @{ amount = 20000; reason = "QA MC-02 rival" } | Out-Null
        Clear-Mail $token
        $board = (Invoke-Api GET "/api/v1/auctions" $null $token).Body
        $lot = $board.lots | Where-Object { $_.id -eq [long]$args0.lot } | Select-Object -First 1
        $bid = Invoke-Api POST "/api/v1/auctions/bids" @{ roundId = [long]$args0.round; lotId = $lot.id; amount = $lot.minimumBid
            expectedVersion = $lot.version } $token
        Write-Hook "rival (user $($g.Body.userId), agency $($a.Status)) bids $($lot.minimumBid) on lot $($lot.id) -> $($bid.Status) $($bid.Code)"
        if ($bid.Status -ne 200 -and $bid.Status -ne 201) { throw "rival bid failed: $($bid.Text)" }
    }

    # ---- MC-03 the same account on a second phone ----
    "second-session" {
        $p = Get-Player
        $global:QaSecondToken = Get-SecondToken $p
        Clear-Mail $global:QaSecondToken
        Send-Campaign $p.agency 500 "QA 같은 계정"
    }
    "race" {
        # Send the other session's claim without waiting, release the flow (it taps at once), then read the answer.
        $client = New-Object System.Net.Http.HttpClient
        $request = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Post), "$base/api/v1/mail/$($args0.mail)/claim"
        $request.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue "Bearer", $global:QaSecondToken
        $request.Content = New-Object System.Net.Http.StringContent "{}", ([Text.Encoding]::UTF8), "application/json"
        $task = $client.SendAsync($request)
        & $Context.Go "race"
        $response = $task.Result
        $text = $response.Content.ReadAsStringAsync().Result
        Write-Hook "second session claims mail $($args0.mail) -> $([int]$response.StatusCode) $text"
        $client.Dispose()
        return "go-sent"
    }

    # ---- RES-05 the database outage of RES-02 ----
    "outage" {
        $runLog = Join-Path $Context.Out "res02.log"
        # Start-Process joins arguments without quoting them: pass the bash command as one quoted argument.
        $command = "cd '$($qa -replace '\\','/')' && K6_CPUS=12-15 ./run.sh res > '$($runLog -replace '\\','/')' 2>&1"
        $process = Start-Process -FilePath $bash -PassThru -WindowStyle Hidden -ArgumentList ('-lc "' + $command + '"')
        Write-Hook "RES-02 started (pid $($process.Id))"
        & $Context.Go "outage"
        $process.WaitForExit()
        Write-Hook "RES-02 ended: $((Get-Content $runLog -Encoding UTF8 | Select-String 'exit=|RES-02 ') -join ' / ')"
        & $Context.Go "outage-over"
        return "go-sent"
    }

    # ---- LC-02 kill while a request is in flight ----
    "prepare-release" { $p = Get-Player; Start-Recording (Get-SecondToken $p) }
    "prepare-mail" {
        $p = Get-Player
        Clear-Mail (Get-SecondToken $p)
        Send-Campaign $p.agency 300 "QA 강제 종료"
    }
    "slow" { Remove-Toxic "qa_slow"; Set-Toxic "qa_slow" 6000; Write-Hook "answers to the phone now wait 6 s" }
    "kill" {
        Invoke-Adb shell am force-stop $Context.Package | Out-Null
        Write-Hook "app killed"
        Remove-Toxic "qa_slow"
        return "ended"
    }

    # ---- LC-04 phone clock ----
    "prepare-long-production" {
        Set-ProductionMinutes "30,30,30,30"
        Start-Sleep -Seconds 6   # the server reads game_config again every few seconds
        $p = Get-Player
        Start-Recording (Get-SecondToken $p)
        Set-ProductionMinutes "1,1,1,1"
    }
    "clock-forward" {
        Invoke-Adb shell settings put global auto_time 0 | Out-Null
        $ahead = (Get-Date).AddDays(1).ToString("MMddHHmmyyyy.ss")
        Write-Hook "phone clock -> $((Invoke-Adb shell date $ahead) -join ' ')"
    }
    "clock-restore" {
        $now = (Get-Date).ToString("MMddHHmmyyyy.ss")
        Invoke-Adb shell date $now | Out-Null
        Invoke-Adb shell settings put global auto_time 1 | Out-Null
        Write-Hook "phone clock back -> $((Invoke-Adb shell date) -join ' ')"
    }

    # ---- LC-01 the server restarts while the app is in the background ----
    "background" {
        if ($env:QA_HOOK_BACKGROUND -eq "restart-api") {
            Start-Sleep -Seconds 60
            $api = (& docker ps --filter "name=musictycoon-stage-api-" --format "{{.Names}}" | Select-Object -First 1)
            $t0 = Get-Date
            & docker restart $api | Out-Null
            do { Start-Sleep -Seconds 1; $ok = (Invoke-Api GET "/actuator/health").Status -eq 200 } until ($ok -or ((Get-Date) - $t0).TotalSeconds -gt 120)
            Write-Hook "restarted $api while the app was in the background, healthy again after $([int]((Get-Date) - $t0).TotalSeconds) s"
        }
    }
    default { Write-Hook "no action for $Signal" }
}
