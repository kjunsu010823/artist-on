$ErrorActionPreference = 'Stop'

$unityCli = Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\unity.exe'
if (-not (Test-Path -LiteralPath $unityCli)) {
    throw 'Install Unity CLI with: winget install --exact --id Unity.CLI'
}

$editorPath = Join-Path $env:LOCALAPPDATA 'Unity\Editors'
& $unityCli install-path --set $editorPath --non-interactive
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $unityCli install 6000.3.29f1 --module android --child-modules --accept-eula --yes --resume --non-interactive
exit $LASTEXITCODE
