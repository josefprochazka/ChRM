#!/usr/bin/env bash
# Sdílené pro chrm-backup.sh a chrm-restore.sh: z connection stringu v /etc/chrm/chrm.env vyrobí
# soubor [client] pro mysql/mysqldump (heslo tak není vidět v seznamu procesů).
#   source chrm-db.sh; chrm_write_client_cnf /cesta/client.cnf   → nastaví i DB_NAME

CHRM_ENV_FILE=${CHRM_ENV_FILE:-/etc/chrm/chrm.env}

chrm_write_client_cnf() {
  local cnf="$1" conn part key
  conn=$(grep -E '^ConnectionStrings__Database=' "$CHRM_ENV_FILE" | head -n1 | cut -d= -f2-)
  declare -A db=()
  IFS=';' read -ra parts <<< "$conn"
  for part in "${parts[@]}"; do
    [[ "$part" == *=* ]] || continue
    key=$(echo "${part%%=*}" | tr '[:upper:]' '[:lower:]' | tr -d ' ')
    db[$key]="${part#*=}"
  done

  DB_NAME="${db[database]:-chrm}"
  local user="${db[user]:-${db[uid]:-${db[username]:-chrm}}}"
  local pass="${db[password]:-${db[pwd]:-}}"
  local server="${db[server]:-${db[host]:-localhost}}"

  (
    umask 077
    {
      echo "[client]"
      echo "user=$user"
      echo "password=\"$pass\""
      if [[ "${db[protocol]:-}" =~ ^[Uu]nix || "$server" == /* ]]; then
        echo "socket=$server"
      else
        echo "host=$server"
        echo "port=${db[port]:-3306}"
      fi
      echo "default-character-set=utf8mb4"
    } > "$cnf"
  )
}
