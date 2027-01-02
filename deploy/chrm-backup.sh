#!/usr/bin/env bash
# Noční záloha ChRM na serveru (cron uživatele chrm), např.:
#   30 2 * * * /opt/chrm/current/deploy/chrm-backup.sh
#
# Co dělá:
#   1. mysqldump databáze chrm + klíče přihlašovacích cookies,
#   2. zabalí a ZAŠIFRUJE heslem (gpg --symmetric, AES-256),
#   3. nechá posledních 7 kopií ve /var/lib/chrm/backups,
#      (když se data od minulé zálohy nezměnila, nic nedělá a mail neposílá),
#   4. pošle zálohu e-mailem přes lokální Postfix (pokud je nastavený BACKUP_EMAIL).
#
# Potřebuje (nic se neinstaluje – vše je na Ubuntu se serverem MySQL):
#   /etc/chrm/chrm.env            – odtud se čte connection string (skupina chrm má čtení)
#   /var/lib/chrm/backup.pass     – heslo k zálohám (chmod 600; Josef ho má i u sebe)
#   /var/lib/chrm/backup.conf     – BACKUP_EMAIL=... (kam zálohy), ALERT_EMAIL=... (kam zpráva o selhání; jinak BACKUP_EMAIL), BACKUP_FROM=... (volitelné)
#
# Obnova: gpg --decrypt chrm-….tar.gz.gpg (zeptá se na heslo) | tar -xz   →  chrm.sql + keys/  (postup v deploy/NASAZENI.md)

set -euo pipefail
umask 077

ENV_FILE=/etc/chrm/chrm.env
PASS_FILE=/var/lib/chrm/backup.pass
CONF_FILE=/var/lib/chrm/backup.conf
KEYS_DIR=/var/lib/chrm/keys
BACKUP_DIR=/var/lib/chrm/backups
KEEP=7
MAX_MAIL_BYTES=$((10 * 1024 * 1024))

BACKUP_EMAIL=""
ALERT_EMAIL=""
BACKUP_FROM=""
# shellcheck disable=SC1090
[[ -f "$CONF_FILE" ]] && source "$CONF_FILE"
ALERT_EMAIL=${ALERT_EMAIL:-$BACKUP_EMAIL}

log() { logger -t chrm-backup -- "$*"; echo "$*"; }

WORK=$(mktemp -d -p /var/lib/chrm .backup-XXXXXX)
GNUPGHOME=$(mktemp -d -p /var/lib/chrm .gnupg-XXXXXX)
export GNUPGHOME
cleanup() { rm -rf "$WORK" "$GNUPGHOME"; }
trap cleanup EXIT

send_mail() { # $1 = předmět, $2 = text, $3 = příloha (volitelně), $4 = komu (jinak BACKUP_EMAIL)
  local to="${4:-$BACKUP_EMAIL}"
  [[ -n "$to" ]] || return 0
  local boundary="chrm-$(date +%s)-$$"
  {
    echo "From: ${BACKUP_FROM:-chrm@localhost}"
    echo "To: $to"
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
  send_mail "ChRM: záloha SELHALA $(date +%F)" "Noční záloha ChRM selhala na řádku $1. Podrobnosti: journalctl -t chrm-backup" "" "$ALERT_EMAIL" || true
}
trap 'on_error $LINENO' ERR

[[ -s "$PASS_FILE" ]] || { log "Chybí $PASS_FILE (heslo k zálohám) – nešifrovanou zálohu nedělám."; exit 1; }

# --- Připojení k DB (z connection stringu v $ENV_FILE) ---
# shellcheck source=chrm-db.sh
source "$(dirname "$(readlink -f "$0")")/chrm-db.sh"
CHRM_ENV_FILE="$ENV_FILE"
CNF="$WORK/client.cnf"
chrm_write_client_cnf "$CNF"

# --- Dump + klíče → tar.gz → gpg ---
mkdir -p "$WORK/data" "$BACKUP_DIR"
mysqldump --defaults-file="$CNF" --single-transaction --no-tablespaces --set-gtid-purged=OFF --skip-dump-date \
  --default-character-set=utf8mb4 "$DB_NAME" > "$WORK/data/chrm.sql"
[[ -d "$KEYS_DIR" ]] && cp -r "$KEYS_DIR" "$WORK/data/keys"

# --- Změnilo se něco od minulé zálohy? (otisk dumpu + klíčů) ---
HASH_FILE="$BACKUP_DIR/last.sha256"
HASH=$( cd "$WORK/data" && find . -type f -print0 | sort -z | xargs -0 sha256sum | sha256sum | cut -d' ' -f1 )
if [[ -f "$HASH_FILE" && "$(cat "$HASH_FILE")" == "$HASH" ]]; then
  log "Data se od minulé zálohy nezměnila – zálohu nedělám."
  exit 0
fi

STAMP=$(date +%F_%H%M)
OUT="$BACKUP_DIR/chrm-$STAMP.tar.gz.gpg"
tar -czf - -C "$WORK/data" . \
  | gpg --batch --yes --no-tty --quiet --pinentry-mode loopback --passphrase-file "$PASS_FILE" \
      --symmetric --cipher-algo AES256 --output "$OUT"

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

# Otisk ukládám až po odeslání – když mail selže, další noc se záloha zkusí znovu.
echo "$HASH" > "$HASH_FILE"
