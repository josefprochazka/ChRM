# Obnova ChRM (lokalni Docker) ze zalohy (scripts\zaloha.ps1). PREPISE soucasnou databazi!
# Pouziti (ve slozce ChRM, Docker musi bezet - 'docker compose up -d'):
#   powershell -ExecutionPolicy Bypass -File scripts\obnova.ps1 -Zaloha "C:\...\chrm-zaloha-2026-12-20_1200.zip"
# Na server se zaloha nahrava jinak - viz deploy\NASAZENI.md.

param(
    [Parameter(Mandatory = $true)][string]$Zaloha
)

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

if (-not (Test-Path $Zaloha)) { throw "Soubor neexistuje: $Zaloha" }

$odpoved = Read-Host "Tohle PREPISE soucasnou databazi ChRM daty ze zalohy. Napis ANO pro pokracovani"
if ($odpoved -ne 'ANO') { Write-Host "Zruseno."; exit 1 }

$prac = Join-Path $env:TEMP ("chrm-obnova-" + (Get-Date -Format 'yyyyMMddHHmmss'))
Expand-Archive -Path $Zaloha -DestinationPath $prac -Force

try {
    if (-not (Test-Path "$prac\chrm.sql")) { throw "V zaloze chybi chrm.sql (starsi zaloha z PostgreSQL? ta sem nepasuje)" }

    Write-Host "1/3 Zastavuji appku..."
    docker compose stop app | Out-Null

    Write-Host "2/3 Obnovuji databazi..."
    docker compose cp "$prac\chrm.sql" db:/tmp/chrm.sql
    # Cista databaze, pak import dumpu. (SQL pres soubor - PowerShell 5.1 kazi uvozovky v argumentech.)
    Set-Content -Path "$prac\reset.sql" -Encoding Ascii -Value "DROP DATABASE IF EXISTS chrm; CREATE DATABASE chrm CHARACTER SET utf8mb4 COLLATE utf8mb4_cs_0900_ai_ci; GRANT ALL ON chrm.* TO 'chrm'@'%';"
    docker compose cp "$prac\reset.sql" db:/tmp/reset.sql
    docker compose exec -T db sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysql -u root < /tmp/reset.sql && MYSQL_PWD=$MYSQL_PASSWORD mysql -u chrm --default-character-set=utf8mb4 chrm < /tmp/chrm.sql'
    if ($LASTEXITCODE -ne 0) { throw "Import dumpu selhal - zkontroluj vypis vyse." }
    docker compose exec -T db rm -f /tmp/chrm.sql /tmp/reset.sql | Out-Null

    Write-Host "3/3 Klice cookies a start appky..."
    if (Test-Path "$prac\keys") {
        docker compose cp "$prac\keys\." app:/keys
    }
    docker compose start app | Out-Null
    Write-Host "Hotovo - appka znovu bezi." -ForegroundColor Green
}
finally {
    Remove-Item -Recurse -Force $prac -ErrorAction SilentlyContinue
}
