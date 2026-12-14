# iPhone에서 접속할 임시 HTTPS 테스트 서버. Windows PowerShell에서 실행한다.
#   powershell -ExecutionPolicy Bypass -File tools\public-test-server\start.ps1
# 개발 DB와 섞이지 않게 compose 프로젝트 · 포트 · DB 볼륨을 따로 쓴다. Ctrl+C로 주소를 닫는다.
param([switch]$NoTunnel)
$ErrorActionPreference = "Stop"
$server = Join-Path $PSScriptRoot "..\..\src\server"
$envFile = Join-Path $PSScriptRoot ".env"

function New-Secret {
    $bytes = New-Object byte[] 32
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $random.GetBytes($bytes)
    $random.Dispose()
    -join ($bytes | ForEach-Object { $_.ToString("x2") })
}

# compose.yaml의 로컬 기본 비밀번호는 저장소에 공개돼 있어 인터넷에 열면 안 된다. 처음 한 번 새로 만든다.
if (-not (Test-Path $envFile)) {
    $clientId = (Get-Content (Join-Path $PSScriptRoot "..\..\src\game\Assets\_Project\Features\Account\Resources\GoogleWebClientId.txt") -Raw).Trim()
    $lines = @(
        "MUSIC_TYCOON_DB_PORT=13307",
        "MUSIC_TYCOON_API_PORT=18081",
        "MUSIC_TYCOON_DB_PASSWORD=$(New-Secret)",
        "MUSIC_TYCOON_DB_ROOT_PASSWORD=$(New-Secret)",
        "MUSIC_TYCOON_JWT_SECRET=$(New-Secret)",
        "MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD=$(New-Secret)",
        "MUSIC_TYCOON_GOOGLE_CLIENT_IDS=$clientId",
        "MUSIC_TYCOON_DEV_FIXTURES=true",
        "MUSIC_TYCOON_API_DOCS=false"
    )
    [System.IO.File]::WriteAllLines($envFile, $lines)
    Write-Host "새 비밀번호를 $envFile 에 만들었습니다. 이 파일은 Git에 올리지 않습니다."
}

docker compose -p musictycoon-public --env-file $envFile -f (Join-Path $server "compose.yaml") --profile api up -d --build --wait
if ($LASTEXITCODE -ne 0) { throw "서버를 켜지 못했습니다. Docker Desktop이 켜져 있는지 확인하세요." }
Write-Host "서버가 켜졌습니다: http://127.0.0.1:18081"
if ($NoTunnel) { return }

Write-Host "아래에 나오는 https://....trycloudflare.com 이 iPhone에 넣을 주소입니다. 다시 실행하면 주소가 바뀝니다."
cloudflared tunnel --no-autoupdate --url http://127.0.0.1:18081
