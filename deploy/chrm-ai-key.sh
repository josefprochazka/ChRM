#!/usr/bin/env bash
# Uloží společný klíč Google Gemini do nastavení appky (Ai__SharedKey), restartuje ji a klíč zkusí.
# Klíč čte ze vstupu – není v příkazové řádce ani ve výpisu. Spouští ho deploy\nastav-ai-klic.ps1.
set -euo pipefail
umask 077
export LC_ALL=C
ENV_FILE=/etc/chrm/chrm.env

key=$(tr -cd 'A-Za-z0-9_.-')
[[ "$key" =~ ^(AIza|AQ\.)[A-Za-z0-9_.-]{20,}$ ]] || { echo "CHYBA: tohle není klíč Google Gemini (začíná AIza nebo AQ.). Nic se nezměnilo."; exit 1; }

# Platnost ověří seznam modelů (hned), teprve pak se ukládá.
api=https://generativelanguage.googleapis.com/v1beta/models
ask() { printf 'x-goog-api-key: %s\n' "$key" | curl -s -H @- "$@" || true; }
echo "Ověřuji klíč u Googlu..."
status=$(ask -m 20 -o /dev/null -w '%{http_code}' "$api")
[[ "$status" == 200 ]] || { echo "CHYBA: Google klíč nepřijal ($status). Nic se nezměnilo."; exit 1; }
echo "Klíč platí. Ukládám a restartuji appku..."

new=$(mktemp /var/lib/chrm/.env.XXXXXX)
trap 'rm -f "$new"' EXIT
grep -v '^Ai__SharedKey=' "$ENV_FILE" > "$new"
[[ -z "$(tail -c1 "$new")" ]] || echo >> "$new"
printf 'Ai__SharedKey=%s\n' "$key" >> "$new"
cat "$new" > "$ENV_FILE" # zachová vlastníka a práva souboru
sudo systemctl restart chrm
for _ in $(seq 30); do
  curl -sf http://127.0.0.1:"$(sed -n 's/^ASPNETCORE_URLS=.*:\([0-9]*\).*/\1/p' "$ENV_FILE")"/health > /dev/null && { running=1; break; }
  sleep 1
done
[[ -n "${running:-}" ]] || { echo "CHYBA: klíč je uložený, ale appka se nerozběhla."; exit 1; }

# Zkušební věta. Uložení už na ní nezávisí – appka si při potížích vybere jiný model.
echo "Zkouším napsat větu (nejvýš půl minuty)..."
status=$(ask -m 28 -o /dev/null -w '%{http_code} za %{time_total} s' -H 'content-type: application/json' \
  -d '{"contents":[{"parts":[{"text":"Odpovez jen: ok"}]}]}' "$api/gemini-flash-latest:generateContent")
case "$status" in
  200*) echo "HOTOVO, komentáře fungují všem ($status)." ;;
  *) echo "Klíč je uložený, ale hlavní model Googlu teď neodpověděl ($status). Appka zkusí jiný." ;;
esac
