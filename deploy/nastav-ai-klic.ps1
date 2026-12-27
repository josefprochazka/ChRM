# Vlozi spolecny (bezplatny) klic Google Gemini na server, aby komentare k Bibli fungovaly vsem.
#   powershell -ExecutionPolicy Bypass -File deploy\nastav-ai-klic.ps1
# Klic se nikde nezobrazi ani neulozi na tomhle pocitaci.
$server = (Import-PowerShellDataFile (Join-Path $PSScriptRoot 'deploy.local.psd1')).Server
Write-Host ''
Write-Host '  KLIC PRO KOMENTARE K BIBLI' -ForegroundColor Cyan
Write-Host '  1. Zkopiruj klic ve stare appce (Nastaveni -> API klic).'
Write-Host '  2. Klikni sem PRAVYM tlacitkem mysi (vlozi se, uvidis jen hvezdicky) a dej Enter.'
Write-Host ''
$secure = Read-Host '  Klic' -AsSecureString
$key = (New-Object System.Net.NetworkCredential('', $secure)).Password
Write-Host ''
Write-Host '  Cekej, muze to trvat az minutu...'
$key | ssh -o BatchMode=yes $server 'bash /opt/chrm/current/deploy/chrm-ai-key.sh'
$key = $null
Write-Host ''
Read-Host '  Enter okno zavre' | Out-Null
