<#
.SYNOPSIS
  Network conditions for the QA clients (qa-test-plan 6.3, profiles N0-N6) through Toxiproxy "edge_http".

.EXAMPLE
  powershell -File tools\qa\net.ps1 -Net N2      # congested: 300 ms +-100, 128 KB/s
  powershell -File tools\qa\net.ps1 -Net N5      # cut: refuse new connections and drop open ones
  powershell -File tools\qa\net.ps1 -Net N0      # back to normal
#>
param(
    [ValidateSet("N0", "N1", "N2", "N3", "N4", "N5", "N6")]
    [string]$Net = "N0",
    [string]$Api = "http://127.0.0.1:28474"
)
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\toxiproxy.ps1"

Initialize-EdgeProxy -Api $Api
Set-EdgeProfile -Api $Api -Name $Net
Write-Host "edge_http: $Net"
