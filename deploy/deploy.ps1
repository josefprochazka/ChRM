# Nasazeni ChRM na server (framework-dependent .NET 10 - runtime aktualizuje spravce serveru; bez Dockeru). Spousti se na Josefove PC ve slozce ChRM:
#   powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1            # build + nahrani + restart
#   powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1 -Rollback  # zpet na predchozi verzi
#
# Server (uzivatel@host) je v deploy\deploy.local.psd1 (necommituje se), napr.:
#   @{ Server = 'chrm@server.example.org' }
#
# Na serveru: /opt/chrm/releases/<verze>/ + symlink /opt/chrm/current -> releases/<verze>.
# Sluzbu chrm (systemd, spravuje admin serveru) spousti /opt/chrm/start - ten zapisuje tento skript.
# Restart pres omezeny sudo: 'sudo systemctl restart chrm'. Migrace DB provede aplikace pri startu.

param(
    [string]$Server,
    [switch]$Rollback,
    [int]$Keep = 5
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not $Server) {
    $local = Join-Path $PSScriptRoot 'deploy.local.psd1'
    if (-not (Test-Path $local)) { throw "Chybi -Server i deploy\deploy.local.psd1 (@{ Server = 'chrm@host' })" }
    $Server = (Import-PowerShellDataFile $local).Server
}

function Invoke-Remote([string]$script) {
    # Skript jde jako base64 (bez CRLF): zadne problemy s uvozovkami ani s BOM, ktery Windows PowerShell
    # pridava do textu posilaneho rourou.
    $b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($script.Replace("`r", "")))
    ssh -o BatchMode=yes $Server "echo $b64 | base64 -d | bash"
    if ($LASTEXITCODE -ne 0) { throw "Prikaz na serveru selhal (exit $LASTEXITCODE)" }
}

$healthCheck = @'
for i in $(seq 1 30); do
  if curl -fsS http://127.0.0.1:5080/health >/dev/null 2>&1; then echo "Health OK"; exit 0; fi
  sleep 2
done
echo "Aplikace neodpovida na /health - posledni logy:"
sudo journalctl -u chrm --no-pager -n 500 | tail -n 40
exit 1
'@

if ($Rollback) {
    Write-Host "Navrat na predchozi verzi na $Server..."
    Invoke-Remote (@'
set -euo pipefail
cd /opt/chrm
current=$(readlink current | xargs basename)
previous=$(ls -1 releases | sort | grep -B1 -x "$current" | head -n1)
if [ -z "$previous" ] || [ "$previous" = "$current" ]; then echo "Neni predchozi verze."; exit 1; fi
ln -sfn "releases/$previous" current.new && mv -T current.new current
echo "current -> $previous"
sudo systemctl restart chrm
'@ + "`n" + $healthCheck)
    return
}

$sha = (git rev-parse --short HEAD).Trim()
$dirty = if (git status --porcelain) { '-dirty' } else { '' }
$version = (Get-Date -Format 'yyyyMMdd-HHmm') + "-$sha$dirty"
$out = Join-Path $root "artifacts\deploy\$version"
$tar = Join-Path $root "artifacts\deploy\chrm-$version.tar.gz"
if ($dirty) { Write-Warning "Nasazujes necommitnute zmeny ($version)." }

Write-Host "1/5 Frontend (npm run build)..."
Push-Location web
try {
    npm ci --no-audit --no-fund | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'npm ci selhal' }
    npm run build | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'npm run build selhal' }
} finally { Pop-Location }

Write-Host "2/5 Backend (dotnet publish linux-x64, framework-dependent)..."
dotnet publish src/ChRM.Api/ChRM.Api.csproj -c Release -r linux-x64 --self-contained false -o $out -p:DebugType=none | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish selhal' }
Copy-Item -Recurse -Force web\dist\* (New-Item -ItemType Directory -Force "$out\wwwroot")
New-Item -ItemType Directory -Force "$out\deploy" | Out-Null
Copy-Item deploy\*.sh "$out\deploy\"
Set-Content -Path "$out\VERSION" -Value $version -Encoding Ascii

Write-Host "3/5 Balim..."
tar -czf $tar -C $out .
if ($LASTEXITCODE -ne 0) { throw 'tar selhal' }
$mb = [math]::Round((Get-Item $tar).Length / 1MB, 1)

Write-Host "4/5 Nahravam na $Server ($mb MB)..."
Invoke-Remote 'mkdir -p /opt/chrm/releases'
scp -o BatchMode=yes -q $tar "${Server}:/opt/chrm/releases/"
if ($LASTEXITCODE -ne 0) { throw 'scp selhal' }

Write-Host "5/5 Rozbaluji, prepinam verzi a restartuji..."
Invoke-Remote (@"
set -euo pipefail
cd /opt/chrm/releases
mkdir -p '$version'
tar -xzmf 'chrm-$version.tar.gz' -C '$version'
rm -f 'chrm-$version.tar.gz'
# Konce radku z Windows pryc (bash skript musi mit LF).
sed -i 's/\r$//' '$version'/deploy/*.sh
chmod 755 '$version'/deploy/*.sh
cd /opt/chrm
# Spousteci skript sluzby (zapise se pri kazdem nasazeni, at je vzdy aktualni).
cat > start.new <<'START'
#!/bin/sh
# Spousti ho systemd sluzba chrm. Aktualni verze = symlink /opt/chrm/current (prepina deploy.ps1).
cd /opt/chrm/current || exit 1
exec /usr/bin/dotnet /opt/chrm/current/ChRM.Api.dll
START
chmod 755 start.new && mv -f start.new start
ln -sfn 'releases/$version' current.new && mv -T current.new current
sudo systemctl restart chrm
# Stare verze pryc (necha poslednich $Keep).
ls -1 releases | sort | head -n -$Keep | xargs -r -I{} rm -rf 'releases/{}'
"@ + "`n" + $healthCheck)

Remove-Item -Recurse -Force $out, $tar
Write-Host "Nasazeno: $version" -ForegroundColor Green
