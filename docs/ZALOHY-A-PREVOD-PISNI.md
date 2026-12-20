# Zálohy a převod písní

## 1. Bezpečnost: na čem stavíme

Appka nespoléhá na to, že každý má silné heslo. Spoléhá na tři věci:

1. **Kód je na GitHubu.** Server jde kdykoli smazat a appku postavit znovu jinde (`deploy\deploy.ps1`).
2. **Pravidelné zálohy databáze leží jinde než server.** Po napadení nebo pádu stačí nový server + nahrát poslední zálohu.
3. **Uvnitř appky každý vidí jen to, co mu správce povolí** (role a moduly), takže ukradený účet hudebníka neprozradí víc než písně, kapely a rozpis.

Co už appka dělá proti slabým heslům: po 5 špatných pokusech zamkne účet na 15 minut, heslo musí mít aspoň 10 znaků, jde se přihlásit přes Google (bez hesla).

Pozor – obnova ze zálohy řeší, že data **nezmizí**, ale ne to, že je **někdo přečetl**. Když server někdo ovládne, uvidí jména a e-maily lidí (únik osobních údajů). Proto: při podezření na napadení vyměnit všechna hesla k serveru a DB, ostatním lidem dát vědět. Hesla uživatelů jsou v DB jen jako hash (nejdou přečíst), ale je dobré je nechat změnit.

## 2. Zálohy databáze

Data jsou malá (texty písní, jména lidí, vazby mezi nimi) – celá záloha má desítky až stovky kB. Takže ji jde klidně posílat e-mailem.

**Na serveru** (MySQL 8, bez Dockeru) – skript [`deploy/chrm-backup.sh`](../deploy/chrm-backup.sh), cron každou noc:

| Co | Jak |
|---|---|
| Čím | `mysqldump` (obyčejný SQL soubor) + klíče Data Protection |
| Šifrování | GPG **veřejným klíčem** – server zálohu umí jen zašifrovat, přečíst ji jde jen soukromým klíčem, který na serveru není |
| Kam | posledních 7 kopií na serveru + každá noc e-mailem na samostatnou schránku. Repo ChRM je veřejné – zálohy do něj nikdy |
| Navíc | jednou měsíčně zálohuje správce serveru celý server včetně všech databází |
| Selhání | skript pošle e-mail „záloha SELHALA“ |

**Lokálně** (Docker na PC): `scripts\zaloha.ps1` / `scripts\obnova.ps1` – stejný formát (`chrm.sql` + `keys`), takže lokální zálohu jde nahrát na server a naopak.

Obnova a první přenos dat na server: [`deploy/NASAZENI.md`](../deploy/NASAZENI.md). Zálohu, kterou nejde obnovit, nemáme – postup obnovy je vyzkoušený (Ubuntu 22.04 + MySQL 8.0).
## 3. Převod písní ze songs-names-analyzer

Stará appka ukládá písně v Turso a každý týden dělá zálohu do JSON (`backend/backups/songs-backup-RRRR-MM-DD.json`: `songs` = id + název, `history` = datum + id písně). Tu ChRM umí rovnou načíst.

1. Vzít nejnovější zálohu z repa songs-names-analyzer (`backend/backups/`).
2. V ChRM jako admin: **Písně → Import ze songs-analyzer → vybrat soubor**.
3. Zkontrolovat výsledek: počet nových písní a zápisů (záloha z 15. 12. 2026 má 98 písní a 668 zápisů).
4. Import jde pustit opakovaně – písně se párují podle názvu (bez ohledu na velká písmena a diakritiku) a stejný den u stejné písně se nezdvojí. Takže je možné importovat teď na zkoušku a před přechodem ještě jednou s čerstvou zálohou.
5. Po přechodu přestat zapisovat do staré appky (zapisovat jen v ChRM: **Písně → Zapsat neděli**).

Poznámky:
- Data ve staré appce jsou „půlnoc českého času v UTC“ (`2023-09-16T22:00Z` = neděle 17. 9.). Import to převádí na správný den.
- „Neznámé písně“ (tabulka `UnknownSong`) v záloze nejsou, takže se nepřevádí.
- Zápisy s id písně, která v záloze chybí, import přeskočí a ukáže jejich počet.
