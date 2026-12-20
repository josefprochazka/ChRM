# Nasazení ChRM na server (bez Dockeru)

Cílový stav: VPS s Ubuntu 22.04, Apache 2.4 jako reverzní proxy s HTTPS, MySQL 8 na localhostu.
ChRM běží jako systemd služba pod uživatelem `chrm`, jen na `127.0.0.1:5080`.

```
/opt/chrm/releases/<verze>/   self-contained build (linux-x64) + wwwroot (React) + deploy/*.sh
/opt/chrm/current             symlink na aktuální verzi (návrat = přepnutí symlinku)
/etc/chrm/chrm.env            konfigurace a hesla (root:chrm, 640) – šablona chrm.env.example
/var/lib/chrm/keys            klíče přihlašovacích cookies (chrm, 700)
/var/lib/chrm/backups         posledních 7 šifrovaných záloh (chrm, 700)
```

Soubory v této složce:

| Soubor | K čemu |
|---|---|
| [chrm.service](chrm.service) | návrh systemd služby (instaluje správce serveru) |
| [apache-chrm.conf](apache-chrm.conf) | návrh vhostu (finální config je na správci serveru) |
| [chrm.env.example](chrm.env.example) | šablona `/etc/chrm/chrm.env` |
| [deploy.ps1](deploy.ps1) | build na PC → nahrání → přepnutí verze → restart → kontrola `/health` |
| [chrm-backup.sh](chrm-backup.sh) | noční šifrovaná záloha (cron) |
| [chrm-restore.sh](chrm-restore.sh) | nahrání dat do DB (první přenos i obnova) |
| [chrm-db.sh](chrm-db.sh) | sdílené: připojení k DB z `chrm.env` |

## 1. Správce serveru (jednou)

1. Uživatel `chrm` (přihlášení jen SSH klíčem), složky `/opt/chrm/releases`, `/var/lib/chrm/{keys,backups}`.
2. MySQL: `CREATE DATABASE chrm CHARACTER SET utf8mb4 COLLATE utf8mb4_cs_0900_ai_ci;` + uživatel `chrm@localhost` s `ALL ON chrm.*`.
3. `/etc/chrm/chrm.env` podle [chrm.env.example](chrm.env.example).
4. sudo bez hesla (kvůli neinteraktivnímu nasazení) přesně na:
   `systemctl restart chrm`, `systemctl stop chrm`, `systemctl status chrm --no-pager`,
   `journalctl -u chrm --no-pager -n 500`, `journalctl -u chrm -f`.
5. [chrm.service](chrm.service) → `/etc/systemd/system/`, `systemctl daemon-reload && systemctl enable chrm`
   (zatím **nespouštět** – nejdřív se nahrají data, viz krok 3).
6. Vhost podle [apache-chrm.conf](apache-chrm.conf) + certbot; výjimka z fail2ban limitu.
7. Ověřit, že na serveru je: `libicu` (`ldconfig -p | grep libicu`), `tzdata` (`ls /usr/share/zoneinfo/Europe/Prague`),
   `curl`, `gpg`, `mysqldump`, `/usr/sbin/sendmail`.

## 2. Josef: příprava na PC (jednou)

1. `deploy\deploy.local.psd1` (necommituje se): `@{ Server = 'chrm@<server>' }`.
2. Ověřit SSH: `ssh chrm@<server> 'echo ok'`.
3. **GPG klíč pro zálohy** (gpg je součástí Gitu pro Windows):
   ```
   gpg --quick-gen-key "ChRM zalohy" default default never      # zeptá se na heslo ke klíči
   gpg --armor --export "ChRM zalohy" > chrm-backup-key.asc       # VEŘEJNÝ klíč → na server
   gpg --armor --export-secret-keys "ChRM zalohy" > SOUKROMY.asc  # SOUKROMÝ klíč → KeePass / bezpečné místo, NE na server
   ```
   Bez soukromého klíče a jeho hesla nejdou zálohy přečíst – uložit ho na dvě místa.

## 3. První nasazení

1. **Nasadit aplikaci** (spustí se s prázdnou DB a vytvoří tabulky):
   `powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1`
2. **Data z PC** (lokální Docker s ostrými daty): `scripts\zaloha.ps1` → zip → rozbalit (`chrm.sql`, `keys\`), pak:
   ```
   scp chrm.sql chrm@<server>:~/
   scp -r keys chrm@<server>:~/
   ssh chrm@<server>
     sudo systemctl stop chrm
     /opt/chrm/current/deploy/chrm-restore.sh ~/chrm.sql ~/keys     # napsat ANO
     sudo systemctl restart chrm
     rm -rf ~/chrm.sql ~/keys
   ```
   Lokální data nesmí obsahovat ukázkový kostel s demo účty (známé heslo) – ostrá lokální instance běží
   s `DEMO_DATA=false` a prázdným `DEV_PASSWORD` (viz README).
3. Zálohy: na server `/var/lib/chrm/backup-key.asc` (veřejný klíč) a `/var/lib/chrm/backup.conf`:
   ```
   BACKUP_EMAIL=<adresa pro zálohy>
   BACKUP_FROM=<odesílací adresa sboru>
   ```
   Cron uživatele chrm (`crontab -e`): `30 2 * * * /opt/chrm/current/deploy/chrm-backup.sh`
   Jednou spustit ručně a zkontrolovat, že mail přišel a jde rozšifrovat (viz bod 5).
4. Otevřít `https://<doména>`, přihlásit se, zkontrolovat písně, lidi, rozpis.

## 4. Další nasazení

```
powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1             # nová verze
powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1 -Rollback   # zpět na předchozí
```
Migrace DB provede aplikace při startu. Na serveru zůstává posledních 5 verzí.

**Bezpečnostní aktualizace .NET** hlídá Josef (build je self-contained, runtime je v něm): jednou měsíčně
po „Patch Tuesday“ aktualizovat .NET SDK a balíčky (`dotnet list package --vulnerable --include-transitive`),
pustit testy a nasadit.

## 5. Obnova ze zálohy

1. Na PC rozšifrovat (zeptá se na heslo ke klíči) a rozbalit:
   ```
   gpg --decrypt chrm-RRRR-MM-DD_HHMM.tar.gz.gpg > zaloha.tar.gz
   tar -xzf zaloha.tar.gz          # → chrm.sql + keys\
   ```
2. Na server: `scp` jako v kroku 3.2, pak `sudo systemctl stop chrm` → `chrm-restore.sh` → `sudo systemctl restart chrm`.
3. Nový server: kroky 1–3 znovu, místo dat z PC poslední záloha.

Lokálně (Docker) jde zálohu nahrát přes `scripts\obnova.ps1` – stejný formát.

## 6. Logy a stav

```
sudo systemctl status chrm --no-pager
sudo journalctl -u chrm --no-pager -n 500
journalctl -t chrm-backup        # noční zálohy
```
