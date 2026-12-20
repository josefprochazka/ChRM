#!/usr/bin/env bash
# Noční záloha ChRM na serveru (cron uživatele chrm), např.:
#   30 2 * * * /opt/chrm/current/deploy/chrm-backup.sh
#
# Co dělá:
#   1. mysqldump databáze chrm + klíče přihlašovacích cookies,
#   2. zabalí a ZAŠIFRUJE veřejným GPG klíčem (server zálohu umí jen zašifrovat, ne přečíst),
#   3. nechá posledních 7 kopií ve /var/lib/chrm/backups,
#   4. pošle zálohu e-mailem přes lokální Postfix (pokud je nastavený BACKUP_EMAIL).
#
# Potřebuje (nic se neinstaluje – vše je na Ubuntu se serverem MySQL):
#   /etc/chrm/chrm.env            – odtud se čte connection string (skupina chrm má čtení)
#   /var/lib/chrm/backup-key.asc  – veřejný GPG klíč příjemce (Josef)
#   /var/lib/chrm/backup.conf     – BACKUP_EMAIL=..., BACKUP_FROM=... (volitelné)
#
# Obnova: gpg --decrypt chrm-….tar.gz.gpg | tar -xz   →  chrm.sql + keys/  (postup v deploy/NASAZENI.md)

set -euo pipefail
umask 077

ENV_FILE=/etc/chrm/chrm.env
KEY_FILE=/var/lib/chrm/backup-key.asc
CONF_FILE=/var/lib/chrm/backup.conf
KEYS_DIR=/var/lib/chrm/keys
BACKUP_DIR=/var/lib/chrm/backups
KEEP=7
MAX_MAIL_BYTES=$((10 * 1024 * 1024))

BACKUP_EMAIL=""
BACKUP_FROM=""
# shellcheck disable=SC1090
[[ -f "$CONF_FILE" ]] && source "$CONF_FILE"

log() { logger -t chrm-backup -- "$*"; echo "$*"; }

WORK=$(mktemp -d -p /var/lib/chrm .backup-XXXXXX)
GNUPGHOME=$(mktemp -d -p /var/lib/chrm .gnupg-XXXXXX)
export GNUPGHOME
cleanup() { rm -rf "$WORK" "$GNUPGHOME"; }
trap cleanup EXIT

send_mail() { # $1 = předmět, $2 = text, $3 = příloha (volitelně)
  [[ -n "$BACKUP_EMAIL" ]] || return 0
  local boundary="chrm-$(date +%s)-$$"
  {
    echo "From: ${BACKUP_FROM:-chrm@localhost}"
    echo "To: $BACKUP_EMAIL"
    echo "Subject: $1"
    echo "MIME-Version: 1.0"
    echo "Content-Type: multipart/mixed; boundary=\"$boundary\""
    echo
    echo "--$boundary"
    echo "Content-Type: text/plain; charset=utf-8"
    echo
    echo "$2"
    if [[ -n "${3:-}" ]]; then
      echo "--$boundary"
      echo "Content-Type: application/octet-stream; name=\"$(basename "$3")\""
      echo "Content-Transfer-Encoding: base64"
      echo "Content-Disposition: attachment; filename=\"$(basename "$3")\""
      echo
      base64 -w 76 "$3"
    fi
    echo "--$boundary--"
  } | /usr/sbin/sendmail -t ${BACKUP_FROM:+-f "$BACKUP_FROM"}
}

on_error() {
  log "Záloha SELHALA (řádek $1)"
  send_mail "ChRM: záloha SELHALA $(date +%F)" "Noční záloha ChRM selhala na řádku $1. Podrobnosti: journalctl -t chrm-backup" || true
}
trap 'on_error $LINENO' ERR

[[ -f "$KEY_FILE" ]] || { log "Chybí $KEY_FILE (veřejný GPG klíč) – nešifrovanou zálohu nedělám."; exit 1; }

# --- Připojení k DB (z connection stringu v $ENV_FILE) ---
# shellcheck source=chrm-db.sh
source "$(dirname "$(readlink -f "$0")")/chrm-db.sh"
CHRM_ENV_FILE="$ENV_FILE"
CNF="$WORK/client.cnf"
chrm_write_client_cnf "$CNF"

# --- Dump + klíče → tar.gz → gpg ---
mkdir -p "$WORK/data" "$BACKUP_DIR"
mysqldump --defaults-extra-file="$CNF" --single-transaction --no-tablespaces --set-gtid-purged=OFF \
  --default-character-set=utf8mb4 "$DB_NAME" > "$WORK/data/chrm.sql"
[[ -d "$KEYS_DIR" ]] && cp -r "$KEYS_DIR" "$WORK/data/keys"

STAMP=$(date +%F_%H%M)
OUT="$BACKUP_DIR/chrm-$STAMP.tar.gz.gpg"
tar -czf - -C "$WORK/data" . \
  | gpg --batch --yes --no-tty --quiet --trust-model always --recipient-file "$KEY_FILE" --encrypt --output "$OUT"

# --- Rotace: posledních $KEEP kopií ---
ls -1t "$BACKUP_DIR"/chrm-*.tar.gz.gpg 2>/dev/null | tail -n +$((KEEP + 1)) | xargs -r rm -f --

SIZE=$(stat -c %s "$OUT")
log "Záloha hotová: $OUT ($SIZE B)"

# --- E-mail ---
if (( SIZE <= MAX_MAIL_BYTES )); then
  send_mail "ChRM: záloha $STAMP" "Šifrovaná záloha ChRM ($SIZE B). Obnova: deploy/NASAZENI.md v repozitáři ChRM." "$OUT"
else
  send_mail "ChRM: záloha $STAMP (bez přílohy)" "Záloha má $SIZE B – na e-mail je moc velká. Leží na serveru: $OUT"
fi
