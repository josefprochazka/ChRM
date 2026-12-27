#!/usr/bin/env bash
# Uloží společný klíč Google Gemini do nastavení appky (Ai__SharedKey), restartuje ji a klíč zkusí.
# Klíč čte ze vstupu – není v příkazové řádce ani ve výpisu. Spouští ho deploy\nastav-ai-klic.ps1.
set -euo pipefail
umask 077
export LC_ALL=C
ENV_FILE=/etc/chrm/chrm.env

key=$(tr -cd 'A-Za-z0-9_.-')
[[ "$key" =~ ^(AIza|AQ\.)[A-Za-z0-9_.-]{20,}$ ]] || { echo "CHYBA: tohle není klíč Google Gemini (začíná AIza nebo AQ.). Nic se nezměnilo."; exit 1; }

# Nejdřív zkusit, teprve pak uložit.
status=$(printf 'x-goog-api-key: %s\n' "$key" | curl -s -m 60 -o /dev/null -w '%{http_code}' -H @- -H 'content-type: application/json' \
  -d '{"contents":[{"parts":[{"text":"Odpovez jen: ok"}]}]}' \
  https://generativelanguage.googleapis.com/v1beta/models/gemini-flash-latest:generateContent) || true
case "$status" in
  200) echo "Google klíč přijal a odpověděl." ;;
  429|5??) echo "Google klíč zná, ale je teď vytížený nebo vyčerpal limit ($status). Ukládám." ;;
  *) echo "CHYBA: Google klíč nepřijal ($status). Nic se nezměnilo."; exit 1 ;;
esac

new=$(mktemp /var/lib/chrm/.env.XXXXXX)
trap 'rm -f "$new"' EXIT
grep -v '^Ai__SharedKey=' "$ENV_FILE" > "$new"
[[ -z "$(tail -c1 "$new")" ]] || echo >> "$new"
printf 'Ai__SharedKey=%s\n' "$key" >> "$new"
cat "$new" > "$ENV_FILE" # zachová vlastníka a práva souboru
sudo systemctl restart chrm
for _ in $(seq 30); do
  curl -sf http://127.0.0.1:"$(sed -n 's/^ASPNETCORE_URLS=.*:\([0-9]*\).*/\1/p' "$ENV_FILE")"/health > /dev/null && { echo "Hotovo, appka běží a komentáře fungují všem."; exit 0; }
  sleep 1
done
echo "CHYBA: klíč je uložený, ale appka se nerozběhla."; exit 1
