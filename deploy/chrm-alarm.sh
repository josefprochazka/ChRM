#!/usr/bin/env bash
# Denní kontrola serveru (cron uživatele chrm): 0 7 * * * /opt/chrm/current/deploy/chrm-alarm.sh
# Mail pošle, jen když dochází místo na disku nebo operační paměť appky (nebo když kontrola selže).
#   chrm-alarm.sh --test   → pošle zkušební mail se současným stavem
# Adresy bere z /var/lib/chrm/backup.conf (ALERT_EMAIL, jinak BACKUP_EMAIL; BACKUP_FROM).

set -euo pipefail

CONF_FILE=/var/lib/chrm/backup.conf
DISK_LIMIT=${DISK_LIMIT:-85}   # % zaplnění
MEM_LIMIT=${MEM_LIMIT:-250}    # MB; službu systemd zastaví při 300 MB (MemoryMax)

BACKUP_EMAIL=""
ALERT_EMAIL=""
BACKUP_FROM=""
# shellcheck disable=SC1090
source "$CONF_FILE"
ALERT_EMAIL=${ALERT_EMAIL:-$BACKUP_EMAIL}

log() { logger -t chrm-alarm -- "$*"; echo "$*"; }

send_mail() { # $1 = předmět (bez diakritiky), $2 = text
  {
    echo "From: ${BACKUP_FROM:-chrm@localhost}"
    echo "To: $ALERT_EMAIL"
    echo "Subject: $1"
    echo "MIME-Version: 1.0"
    echo "Content-Type: text/plain; charset=utf-8"
    echo
    echo "$2"
  } | /usr/sbin/sendmail -t ${BACKUP_FROM:+-f "$BACKUP_FROM"}
}

trap 'log "Kontrola SELHALA (řádek $LINENO)"; send_mail "ChRM: kontrola serveru SELHALA" "Skript chrm-alarm.sh selhal na řádku $LINENO. Podrobnosti: journalctl -t chrm-alarm" || true' ERR

disk=$(df --output=pcent /var/lib/chrm | tail -n1 | tr -dc 0-9)
free=$(df -h --output=avail /var/lib/chrm | tail -n1 | tr -d ' ')

# Počítá se jen paměť, kterou appka opravdu drží (anon + swap). Mezipaměť souborů systém v případě potřeby uvolní sám.
cgroup=/sys/fs/cgroup$(systemctl show chrm -p ControlGroup --value)
anon=$(awk '$1 == "anon" { print $2 }' "$cgroup/memory.stat")
swap=$(cat "$cgroup/memory.swap.current")
mem=$(( (anon + swap) / 1024 / 1024 ))

state="Disk: $disk % plný, volných $free (hlídá se $DISK_LIMIT %).
Paměť appky: $mem MB (hlídá se $MEM_LIMIT MB, strop je 300 MB)."

if [[ "${1:-}" == "--test" ]]; then
  send_mail "ChRM: zkouska alarmu serveru" "Tohle je jen zkouška, nic se neděje.

$state"
  log "Zkušební mail odeslán. $state"
elif (( disk >= DISK_LIMIT || mem >= MEM_LIMIT )); then
  send_mail "ChRM: na serveru dochazi misto nebo pamet" "$state

Disk je společný s ostatními weby na serveru – když je plný, appka přestane ukládat."
  log "ALARM: $state"
else
  log "V pořádku. $state"
fi
