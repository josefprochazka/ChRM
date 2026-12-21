#!/usr/bin/env bash
# Nahrání dat do databáze ChRM na serveru – první přenos z lokálního PC i obnova ze zálohy.
#   /opt/chrm/current/deploy/chrm-restore.sh ~/chrm.sql [~/keys]
#
# - chrm.sql = mysqldump (z scripts\zaloha.ps1 nebo rozšifrované noční zálohy),
# - keys     = volitelně složka s klíči cookies (lidé pak zůstanou přihlášení).
# Aplikace musí stát (sudo systemctl stop chrm – nebo ještě nikdy neběžela). Dump přepíše tabulky, které obsahuje.

set -euo pipefail
umask 077

SQL="${1:-}"
KEYS="${2:-}"
[[ -f "$SQL" ]] || { echo "Použití: $0 cesta/k/chrm.sql [složka-s-klíči]"; exit 1; }

if systemctl is-active --quiet chrm; then
  echo "Aplikace běží – nejdřív ji zastav (sudo systemctl stop chrm), pak to spusť znovu."
  exit 1
fi

read -r -p "Tohle PŘEPÍŠE data ChRM obsahem $SQL. Napiš ANO pro pokračování: " answer
[[ "$answer" == "ANO" ]] || { echo "Zrušeno."; exit 1; }

# shellcheck source=chrm-db.sh
source "$(dirname "$(readlink -f "$0")")/chrm-db.sh"
WORK=$(mktemp -d -p /var/lib/chrm .restore-XXXXXX)
trap 'rm -rf "$WORK"' EXIT
chrm_write_client_cnf "$WORK/client.cnf"

echo "Nahrávám databázi..."
# --defaults-file: jen naše nastavení – globální /etc/mysql na serveru má pod [mysql] volbu, kterou klient nezná.
mysql --defaults-file="$WORK/client.cnf" "$DB_NAME" < "$SQL"

if [[ -n "$KEYS" && -d "$KEYS" ]]; then
  echo "Kopíruji klíče cookies..."
  cp -f "$KEYS"/*.xml /var/lib/chrm/keys/
fi

echo "Hotovo. Spusť aplikaci: sudo systemctl restart chrm"
