# Nasazení ChRM na server (bez Dockeru)

Cílový stav: VPS s Ubuntu 22.04, Apache 2.4 jako reverzní proxy s HTTPS, MySQL 8 na localhostu.
ChRM běží jako systemd služba pod uživatelem `chrm`, jen na `127.0.0.1:5080`.
Build je **framework-dependent**: .NET 10 runtime je na serveru, aktualizuje ho správce serveru a po updatu službu restartuje.

```
/opt/chrm/start               spouštěcí skript služby (exec dotnet current/ChRM.Api.dll) – zapisuje deploy.ps1
/opt/chrm/releases/<verze>/   build (ChRM.Api.dll …) + wwwroot (React) + deploy/*.sh
/opt/chrm/current             symlink na aktuální verzi (návrat = přepnutí symlinku)
/etc/chrm/chrm.env            konfigurace a hesla (chrm, 600) – šablona chrm.env.example
/var/lib/chrm/keys            klíče přihlašovacích cookies (chrm, 700)
/var/lib/chrm/backups         posledních 7 šifrovaných záloh (chrm, 700)
```

Soubory v této složce:

| Soubor | K čemu |
|---|---|
| [chrm.service](chrm.service) | kopie systemd služby, jak ji nainstaloval správce serveru (platná je na serveru) |
| [apache-chrm.conf](apache-chrm.conf) | návrh vhostu (finální config je na správci serveru) |
| [chrm.env.example](chrm.env.example) | šablona `/etc/chrm/chrm.env` |
| [deploy.ps1](deploy.ps1) | build na PC → nahrání → přepnutí verze → restart → kontrola `/health` |
| [chrm-backup.sh](chrm-backup.sh) | noční šifrovaná záloha (cron) |
| [chrm-alarm.sh](chrm-alarm.sh) | denní kontrola místa na disku a paměti, mail jen při překročení (cron) |
| [chrm-restore.sh](chrm-restore.sh) | nahrání dat do DB (první přenos i obnova) |
| [chrm-db.sh](chrm-db.sh) | sdílené: připojení k DB z `chrm.env` |

## 1. Správce serveru (jednou)

Hotovo správcem serveru 2026-12-20:

1. Uživatel `chrm` (přihlášení jen SSH klíčem, bez hesla), vlastní `/opt/chrm`, `/var/lib/chrm/{keys,backups}`, `/etc/chrm`.
2. MySQL: databáze `chrm` (`utf8mb4_cs_0900_ai_ci`) + uživatel `chrm@localhost` s právy jen na `chrm.*`.
3. `/etc/chrm/chrm.env` – názvy proměnných opravil Josef 2026-12-21 podle [chrm.env.example](chrm.env.example)
   (původní verze od správce: `/etc/chrm/chrm.env.puvodni-od-spravce`).
4. sudo bez hesla přesně na: `systemctl restart|start|stop|reset-failed chrm`, `systemctl status chrm --no-pager`,
   `journalctl -u chrm --no-pager -n 500`, `journalctl -u chrm -f`.
5. Služba [chrm.service](chrm.service) – spouští `/opt/chrm/start`.
6. Apache vhost + Let's Encrypt (obnovuje se sám) + fail2ban (log appky je vyjmutý z limitu 100 požadavků/min na IP kvůli wifi v kostele).
7. Na serveru je `libicu`, `tzdata`, `curl`, `gpg`, `mysqldump`, `/usr/sbin/sendmail` (ověřeno 2026-12-21).

Pozn.: příkaz `mysql` bez parametrů na serveru padá (chybný řádek v `/etc/mysql/conf.d/mysql.cnf`);
`mysql --no-defaults …` nebo `--defaults-file=…` funguje, `mysqldump` a zálohy to neovlivňuje.

## 2. Josef: příprava na PC (jednou)

1. `deploy\deploy.local.psd1` (necommituje se): `@{ Server = 'chrm@<server>' }`.
2. Ověřit SSH: `ssh chrm@<server> 'echo ok'`.
3. **Heslo k zálohám** – dlouhé náhodné heslo, Josef ho má uložené u sebe (správce hesel).
   Bez něj zálohy nejdou přečíst. Na serveru leží v `/var/lib/chrm/backup.pass` (viz krok 3.3).

## 3. První nasazení

1. **Nasadit aplikaci** (spustí se s prázdnou DB a vytvoří tabulky) – hotovo 2026-12-21:
   `powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1`
   Pak se na webu zaregistrovat e-mailem z `Bootstrap__PlatformAdminEmail` → účet dostane roli správce platformy.
2. *(Volitelné)* **Data z PC** (lokální Docker s ostrými daty), když se nezadávají rovnou na serveru:
   `scripts\zaloha.ps1` → zip → rozbalit (`chrm.sql`, `keys\`), pak:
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
3. Zálohy: na server heslo (čte ho jen uživatel chrm a root):
   ```
   ssh chrm@<server> 'umask 077; cat > /var/lib/chrm/backup.pass'    # vložit heslo, Enter, Ctrl+D
   ```
   a `/var/lib/chrm/backup.conf`:
   ```
   BACKUP_EMAIL=<adresa pro zálohy>
   ALERT_EMAIL=<adresa pro upozornění: alarm serveru a selhání zálohy; bez ní chodí na BACKUP_EMAIL>
   BACKUP_FROM=<odesílací adresa sboru>
   ```
   Cron uživatele chrm (`crontab -e`): `30 2 * * * /opt/chrm/current/deploy/chrm-backup.sh`
   a `0 7 * * * /opt/chrm/current/deploy/chrm-alarm.sh` (zkušební mail: `chrm-alarm.sh --test`)
   Jednou spustit ručně a zkontrolovat, že mail přišel a jde rozšifrovat (viz bod 5).
4. Otevřít `https://<doména>`, přihlásit se, zkontrolovat písně, lidi, rozpis.

## 4. Další nasazení

```
powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1             # nová verze
powershell -ExecutionPolicy Bypass -File deploy\deploy.ps1 -Rollback   # zpět na předchozí
```
Migrace DB provede aplikace při startu. Na serveru zůstává posledních 5 verzí.

**Bezpečnostní aktualizace:** runtime .NET na serveru aktualizuje správce serveru (služba se pak sama restartuje).
Josef jednou měsíčně po „Patch Tuesday“ zkontroluje balíčky (`dotnet list package --vulnerable --include-transitive`),
případně je aktualizuje, pustí testy a nasadí.

Když appka spadne 5× za 5 minut, systemd ji přestane restartovat: `sudo systemctl reset-failed chrm && sudo systemctl restart chrm`.

## 5. Obnova ze zálohy

1. Na PC v Git Bashi rozšifrovat (zeptá se na heslo k zálohám) a rozbalit:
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
