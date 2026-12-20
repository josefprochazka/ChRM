# Zaloha ChRM (lokalni Docker): cela databaze + klice prihlasovacich cookies do jednoho .zip souboru.
# Pouziti (ve slozce ChRM, Docker musi bezet):
#   powershell -ExecutionPolicy Bypass -File scripts\zaloha.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\zaloha.ps1 -Cil "D:\nekam\jinam"
# Vysledek: <Cil>\chrm-zaloha-RRRR-MM-DD_HHmm.zip  (obnova: scripts\obnova.ps1)
# Dump (chrm.sql) je obycejny SQL soubor - jde nahrat i na server (MySQL 8).

param(
    [string]$Cil = "$env:USERPROFILE\ChRM-zalohy"
)

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

$cas = Get-Date -Format 'yyyy-MM-dd_HHmm'
$prac = Join-Path $env:TEMP "chrm-zaloha-$cas"
New-Item -ItemType Directory -Force $prac | Out-Null
New-Item -ItemType Directory -Force $Cil | Out-Null

try {
    Write-Host "1/3 Databaze (mysqldump)..."
    docker compose exec -T db sh -c 'MYSQL_PWD=$MYSQL_PASSWORD mysqldump -u chrm --single-transaction --no-tablespaces --set-gtid-purged=OFF --default-character-set=utf8mb4 chrm > /tmp/chrm.sql'
    if ($LASTEXITCODE -ne 0) { throw "mysqldump selhal (bezi Docker? 'docker compose up -d')" }
    docker compose cp db:/tmp/chrm.sql "$prac\chrm.sql"
    if ($LASTEXITCODE -ne 0) { throw "Kopie dumpu z kontejneru selhala" }
    docker compose exec -T db rm -f /tmp/chrm.sql | Out-Null

    Write-Host "2/3 Klice cookies..."
    docker compose cp app:/keys "$prac\keys"
    if ($LASTEXITCODE -ne 0) { Write-Warning "Klice se nepodarilo zkopirovat - nevadi, lide se po obnove jen znovu prihlasi." }

    Write-Host "3/3 Balim..."
    $zip = Join-Path $Cil "chrm-zaloha-$cas.zip"
    Compress-Archive -Path "$prac\*" -DestinationPath $zip -Force
    $mb = [math]::Round((Get-Item $zip).Length / 1MB, 2)
    Write-Host "Hotovo: $zip ($mb MB)" -ForegroundColor Green
}
finally {
    Remove-Item -Recurse -Force $prac -ErrorAction SilentlyContinue
}
