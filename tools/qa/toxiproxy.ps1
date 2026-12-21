# Shared by net.ps1 and android/run.ps1. Dot-source it. Windows PowerShell 5.1 compatible.
# Profiles = qa-test-plan 6.3 (N4 delays only the answer, N6 closes as the answer starts). N7 (packet loss) is Clumsy on Windows; TCP-level Toxiproxy cannot drop packets.

# Toxiproxy answers 403 "User agent not allowed" to browser-like agents; PowerShell 5.1 sends "Mozilla/5.0 ...".
$script:ToxiUA = "qa-toxiproxy-ps"

# Each entry: type, stream (downstream = toward the client), toxicity, attributes. Latency is applied once (downstream).
$script:EdgeProfiles = @{
    "N0" = @()
    "N1" = @(@{ type = "latency"; stream = "downstream"; toxicity = 1.0; attributes = @{ latency = 60; jitter = 20 } })
    "N2" = @(@{ type = "latency"; stream = "downstream"; toxicity = 1.0; attributes = @{ latency = 300; jitter = 100 } },
             @{ type = "bandwidth"; stream = "downstream"; toxicity = 1.0; attributes = @{ rate = 128 } })
    "N3" = @(@{ type = "reset_peer"; stream = "downstream"; toxicity = 0.05; attributes = @{ timeout = 0 } })
    "N4" = @(@{ type = "latency"; stream = "downstream"; toxicity = 1.0; attributes = @{ latency = 10000; jitter = 0 } })
    "N5" = "cut"
    "N6" = @(@{ type = "limit_data"; stream = "downstream"; toxicity = 1.0; attributes = @{ bytes = 0 } })
}

function Initialize-EdgeProxy([string]$Api = "http://127.0.0.1:28474") {
    $proxies = Invoke-RestMethod -UserAgent $script:ToxiUA -Uri "$Api/proxies" -Method Get
    if (-not $proxies.PSObject.Properties["edge_http"]) {
        $body = @{ name = "edge_http"; listen = "0.0.0.0:28089"; upstream = "caddy:8088"; enabled = $true } | ConvertTo-Json
        Invoke-RestMethod -UserAgent $script:ToxiUA -Uri "$Api/proxies" -Method Post -Body $body -ContentType "application/json" | Out-Null
    }
}

function Set-EdgeProfile([string]$Api = "http://127.0.0.1:28474", [string]$Name = "N0") {
    $proxy = Invoke-RestMethod -UserAgent $script:ToxiUA -Uri "$Api/proxies/edge_http" -Method Get
    foreach ($toxic in @($proxy.toxics)) {
        if ($toxic -and $toxic.name) { Invoke-RestMethod -UserAgent $script:ToxiUA -Uri "$Api/proxies/edge_http/toxics/$($toxic.name)" -Method Delete | Out-Null }
    }
    $wanted = $script:EdgeProfiles[$Name]
    $enabled = -not ($wanted -is [string] -and $wanted -eq "cut")
    $state = @{ enabled = $enabled } | ConvertTo-Json
    Invoke-RestMethod -UserAgent $script:ToxiUA -Uri "$Api/proxies/edge_http" -Method Post -Body $state -ContentType "application/json" | Out-Null
    if (-not $enabled) { return }
    $i = 0
    foreach ($toxic in $wanted) {
        $i++
        $body = @{ name = "$($toxic.type)$i"; type = $toxic.type; stream = $toxic.stream; toxicity = $toxic.toxicity
                   attributes = $toxic.attributes } | ConvertTo-Json -Depth 4
        Invoke-RestMethod -UserAgent $script:ToxiUA -Uri "$Api/proxies/edge_http/toxics" -Method Post -Body $body -ContentType "application/json" | Out-Null
    }
}
