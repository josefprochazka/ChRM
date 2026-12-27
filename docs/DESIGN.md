# ChRM – návrh

> **V2 (prosinec 2026)** – rozpis služeb, kostely jako skupiny na Facebooku, MySQL 8, CZ/EN. Změny proti V1
> shrnuje kapitola 0; kapitoly 1–11 popisují původní návrh V1 (16. 10. 2026) a platí, pokud je kapitola 0 nemění.
> Aktuální spuštění a technologie jsou v [README](../README.md).

## 0. Změny ve V2

**Databáze: MySQL 8** (prosinec 2026; předtím krátce PostgreSQL) – kvůli serveru, kde už MySQL běží a je
zálohovaná. Provider `MySql.EntityFrameworkCore` (Oracle; Pomelo pro EF Core 10 zatím není).
- Kolace: jména a názvy `utf8mb4_cs_0900_ai_ci` (české řazení), ostatní texty `utf8mb4_0900_bin` (přesná shoda –
  tokeny, kódy). Provider kolace v migracích ignoruje → po migraci je srovná `CollationReconciler`.
- Hledání: `LIKE` v kolaci `utf8mb4_0900_ai_ci` (česká kolace bere Š/Č/Ř/Ž jako samostatná písmena).
- Souběžnost osob: `Version` zvyšuje `ChrmDbContext` při každé změně (concurrency token).
- Filtrované unikátní indexy (MySQL je nemá) → uložený počítaný sloupec `…Flag` (1 / NULL) v indexu.
- Role osoby a vlastní práva rolí jako JSON text; `DateOnly`/`DateTimeOffset` přes převodníky (UTC, mikrosekundy).
- Lokálně Docker `mysql:8.0` na portu 3307. Nasazení bez Dockeru: [deploy/NASAZENI.md](../deploy/NASAZENI.md).

**Účty a kostely (model „skupina na Facebooku“)**
- Účet (`AspNetUsers`) je jen totožnost: jméno, jazyk, aktuální kostel, šifrovaný AI klíč.
  Registrace e-mailem s potvrzením (token 2 dny) nebo Google (účet se založí sám).
- **Organization** = kostel (Name, City, InviteCode, IsBlocked). Kdo kostel založí, je jeho správce
  (`ChurchSetup` vytvoří výchozí služby a 12 sloupců rozpisu podle původního sheetu).
- Členství = **Person** s `UserId` (osoba v kostele ↔ účet, v každém kostele jiná) a `Roles` (Admin, Vedouci, Clen).
  Role, služby i přístup jsou per kostel; claimy `person_id`, `org_id`, `church_role` se počítají při každém
  požadavku z aktuálního kostela účtu.
- Vstup do kostela: **pozvánkový odkaz** `/join/{kód}` → **JoinRequest** (správce schválí a případně spáruje
  s existující osobou z rozpisu), nebo **pozvání na e-mail** (osoba s e-mailem → vstup rovnou po potvrzení e-mailu).
- **Správce platformy** (e-mail z konfigurace) vidí jen názvy kostelů a počty, může kostel zablokovat / smazat.

**Rozpis služeb**

| Tabulka | Hlavní sloupce | Poznámka |
|---|---|---|
| **ScheduleColumn** | Name, Hint?, Color, Kind (People/Text), ServiceTypeId?, AllowSelfSignup, SortOrder, IsActive | sloupce jako ve sheetu |
| **ScheduleDay** | Date, Title?, Note?, IsExtra | neděle se zobrazují samy, řádek vzniká až s daty; mimořádné dny `IsExtra` |
| **ScheduleEntry** | DayId, ColumnId, Text? | jedna buňka; unikátní (DayId, ColumnId) |
| **ScheduleEntryPerson** | EntryId, PersonId, Declined | kdo slouží; „nemůžu“ = Declined |
| **Unavailability** | PersonId, Date, Note? | „kdy nebudu“ – editor buňky na to upozorní |
| Person.CalendarToken | | soukromý odkaz `/cal/{token}.ics` pro kalendář v telefonu |

Oprávnění: `schedule.read` (všichni), `schedule.edit` (Vedoucí, Admin), `schedule.setup` (sloupce, import – Admin).
Na volné místo se člen zapíše sám, jen pokud má službu sloupce a sloupec má `AllowSelfSignup`.

**Import ze sheetu** – vložená tabulka (TSV z Ctrl+C) nebo CSV: první sloupec datum (různé formáty),
hlavičky se mapují na sloupce i se zkratkami („Příběh St“ → „Příběh – starší“), jména na osoby
(„Pavel M.“, „Pavel“ jen když je jednoznačný), nepoznaná jména zůstanou textem. Náhled → import, nic nepřepíše.

**Jazyky** – frontend react-i18next (cs/en), backend `RequestLocalization` podle `Accept-Language`,
e-maily v jazyce příjemce.

**GDPR** – při prvním vstupu do kostela krátké poučení (co se vede, kdo to vidí, práva); potvrzení se ukládá.


## 1. Struktura projektu

Clean Architecture (stejný princip jako BackTrack, ať je to na pohovoru konzistentní), uvnitř **feature složky po modulech** → nový modul = nová složka + nová oprávnění, nic dalšího se nemění.

```
ChRM/
├─ src/
│  ├─ ChRM.Domain/          entity, enumy, doménová pravidla (bez závislostí)
│  ├─ ChRM.Application/     služby (business logika), DTO, validátory, rozhraní,
│  │   ├─ People/  Groups/  Attendance/  Services/  Notes/  Import/  Admin/
│  │   └─ Authorization/    oprávnění, mapování role → oprávnění
│  ├─ ChRM.Infrastructure/  EF Core (DbContext, konfigurace, migrace, repozitáře),
│  │                        Identity, e-maily, CSV parser, seed, tenant filtr
│  └─ ChRM.Api/             controllery, auth (cookie + Google), policy, middleware
│                           chyb, OpenAPI/Swagger; v produkci servíruje i React build
├─ web/                     React + TypeScript (Vite)
├─ tests/
│  ├─ ChRM.UnitTests/         xUnit + Moq (business pravidla)
│  └─ ChRM.IntegrationTests/  WebApplicationFactory + Testcontainers (SQL Server)
├─ docker-compose.yml       sqlserver + api + mailpit, `docker compose up`
└─ ChRM.slnx
```

- **Controller** (tenký: HTTP, autorizace) → **Service** (pravidla, DTO) → **Repository** (EF dotazy, projekce do DTO).
  Repozitáře jsou za rozhraním kvůli mockování v unit testech.
- Validace: FluentValidation. Chyby: globální `IExceptionHandler` → `ProblemDetails` (RFC 9457).
- Logy: `ILogger` + OpenTelemetry → Application Insights. Swagger jen v Developmentu.
- Id: `Guid` verze 7 (řaditelné, nedá se hádat jako 1, 2, 3).

## 2. Datový model

Všechny tabulky s daty mají `OrganizationId` (multi-tenant). Neaktivní záznamy se archivují (`ArchivedAt`), historie se nemaže.

| Tabulka | Hlavní sloupce | Poznámka |
|---|---|---|
| **Organization** | Id, Name, CreatedAt | společenství |
| **Person** | Id, OrgId, FirstName, LastName, Email?, NormalizedEmail?, MembershipStatus (Member/NonMember), FirstVisitOn?, HasAccess, ArchivedAt?, CreatedAt, UpdatedAt, RowVersion | členové i nečlenové; `HasAccess` = je na seznamu povolených (allowlist); unikátní (OrgId, NormalizedEmail) |
| **SmallGroup** | Id, OrgId, Name, Description?, MeetingDay?, LeaderPersonId → Person, ArchivedAt? | vedoucí je odkaz na osobu |
| **GroupMembership** | Id, OrgId, GroupId, PersonId, JoinedOn, LeftOn? | historie členství; unikátní aktivní (GroupId, PersonId) přes filtrovaný index |
| **AttendanceRecord** | Id, OrgId, GroupId, PersonId, WeekStart (pondělí, `DateOnly`), Present, RecordedByPersonId, RecordedAt | unikátní (GroupId, PersonId, WeekStart) → zápis je upsert |
| **ServiceType** (číselník) | Id, OrgId, Code (`hudebnik`), Name (`Hudebník`), Description?, IsActive | spravuje jen admin; `Code` je stabilní klíč pro oprávnění |
| **PersonService** | PersonId, ServiceTypeId (PK obojí), OrgId, AssignedOn, AssignedByPersonId | M:N s daty navíc (explicitní join entita) |
| **PersonNote** | Id, OrgId, PersonId, AuthorPersonId, Text (max 4000), CreatedAt, UpdatedAt? | postup u člověka |
| **CareAssignment** | Id, OrgId, PersonId, CaregiverPersonId, AssignedOn, EndedOn? | „kdo se mu věnuje“, s historií |
| **AuditLog** | Id, OrgId, OccurredAt, ActorPersonId, Action, TargetPersonId?, Details (JSON, bez osobních údajů) | jen přidávání; změny rolí, přístupu, služeb, admina, importy |
| **AspNetUsers** (Identity) | + PersonId (unikátní), OrganizationId | přihlašovací účet ↔ osoba 1:1; role, externí loginy a tokeny = standardní Identity tabulky |

```
Organization 1─* Person 1─0..1 AppUser ─* Roles
Person 1─* GroupMembership *─1 SmallGroup ─1 Leader(Person)
Person 1─* AttendanceRecord *─1 SmallGroup
Person *─* ServiceType  (přes PersonService + AssignedOn)
Person 1─* PersonNote, Person 1─* CareAssignment (Caregiver = Person)
```

**Izolace společenství:** entity implementují `IOrganizationScoped`; DbContext má **global query filter** `e.OrganizationId == currentOrgId` (z claimu přihlášeného uživatele) a **SaveChanges interceptor** při vložení `OrganizationId` doplní sám a zápis do cizí organizace odmítne. Integrační test ověří, že org A nevidí data org B.

## 3. Přihlášení a přístup

**Cookie autentizace, ne JWT.** React je servírovaný ze stejné domény jako API → HttpOnly + Secure + SameSite cookie, žádný token v JavaScriptu (nejde ukrást přes XSS). Google OAuth je stejně redirect flow. Na změnové požadavky antiforgery token.

**Totožnost ≠ oprávnění.** Po každém přihlášení (Google i heslo):
1. Google: přijmu jen `email_verified = true`.
2. Najdu `Person` v organizaci podle normalizovaného e-mailu, `HasAccess = true`, nearchivovaná.
3. Nenajdu → odhlásit, obecná stránka „Přístup odepřen“ (nic neprozradí).
4. Najdu → první přihlášení propojí účet s osobou; do cookie jdou claimy `person_id`, `org_id`, role.

**Lokální účty (e-mail + heslo, ASP.NET Core Identity):**
- Sám se nikdo nezaregistruje (registrace neexistuje). Admin dá člověku přístup → aplikace vytvoří účet bez hesla a pošle **pozvánku** s jednorázovým odkazem (token, platnost 72 h). Nastavením hesla se zároveň potvrdí e-mail.
- Hesla: Identity hashování (PBKDF2), min. 12 znaků. Lockout: 5 chybných pokusů → 15 min. Reset hesla e-mailem. Rate limiting na login endpointu.
- 2FA: Identity má TOTP (autentizační aplikace) vestavěné; V1 připraví konfiguraci, UI až jako rozšíření.

**Odebrání = okamžité.** Odebrání přístupu/role změní `SecurityStamp` a cookie se validuje při každém požadavku (`SecurityStampValidator` interval 0) → další request už neprojde. Pro ~100 lidí je jeden rychlý dotaz na request zanedbatelný.

**E-maily:** rozhraní `IEmailSender`, dvě implementace:
- produkce: **Azure Communication Services Email** (levné, Microsoft, ověřená doména),
- lokálně: **Mailpit** v docker-compose (zachytí všechny e-maily, webové UI na `localhost:8025`) → pozvánky jdou vyzkoušet bez Googlu i bez Azure.

## 4. Role a oprávnění

**Vše zakázáno, pokud není povoleno.** `FallbackPolicy` = přihlášený uživatel s `person_id` a `org_id`; anonymně jen login/pozvánka/reset.

Role (Identity): **Admin, Vedouci, Clen**. V kódu se role mapují na **oprávnění** (konstanty), endpointy kontrolují oprávnění, ne role → nový modul přidá oprávnění a nemění se kontrola. Ze stejné mapy vznikne admin přehled „co kdo vidí“.

| Oprávnění | Clen | Vedouci | Admin |
|---|:-:|:-:|:-:|
| seznam lidí (jméno, příjmení, štítek, služby) | ✓ | ✓ | ✓ |
| vlastní skupinka (čtení) | ✓ | ✓ | ✓ |
| detail osoby, e-mail, filtry, noví příchozí | | ✓ | ✓ |
| poznámky a „kdo se věnuje“ | jen u lidí, kterým se věnuje | ✓ | ✓ |
| docházka a členové skupinky | | jen **své** skupinky | ✓ |
| správa lidí, přístupů, rolí, služeb, číselníku, import, audit | | | ✓ |

Tři typy kontrol (vždy na serveru):
1. **Policy podle oprávnění** – `[Authorize(Policy = Permissions.People.Manage)]`.
2. **Resource-based** – „je vedoucí této skupinky“: `IAuthorizationService.AuthorizeAsync(user, group, GroupOperations.Manage)`, handler porovná `LeaderPersonId` s `person_id` (admin projde).
3. **Podle služby** – `[RequireService("hudebnik")]`, dynamický `IAuthorizationPolicyProvider` vytvoří policy `Service:hudebnik`, handler ověří přidělenou službu v DB. Ve V1 to předvede malá „Hudební sekce“ (seznam hudebníků) viditelná jen službě `hudebnik`.

**Filtrování v dotazu:** služby dostávají `ICurrentUser` a filtrují v SQL (např. vedoucí dostane jen své skupinky, člen jen poznámky lidí, kterým se věnuje) – nikdy nenačtu vše a nefiltruju v paměti.

**React:** `GET /api/me` vrátí osobu, role a seznam oprávnění → **CASL** (`@casl/ability`) z nich postaví ability a `<Can>` skrývá UI. Pravidla jsou jen na serveru, frontend je nepřepisuje.

## 5. Admin

- **První admin** se vytvoří při startu ze **konfigurace** (`Bootstrap:AdminEmail`, `Bootstrap:OrganizationName`; lokálně user-secrets / .env, v Azure Key Vault). Idempotentní – při dalších startech nic nedělá.
- **Alespoň dva admini:** business pravidlo „nejde odebrat ani degradovat posledního admina“ (unit test) + upozornění na admin obrazovce, když je admin jen jeden. Doporučení: hned po spuštění povýšit druhého (zástupce).
- Admin obrazovka: lidé + role + služby + přístup, číselník služeb, povýšení admina, přehled oprávnění, audit log.

## 6. CSV import (opakovaně, bez duplicit)

- `CsvHelper`, hlavičky česky i anglicky (`Jméno/FirstName`, `Příjmení/LastName`, `E-mail/Email`), limit velikosti souboru.
- Dva kroky: **náhled** (co se vytvoří / aktualizuje / přeskočí / konflikt) → **potvrzení**.
- Párování: podle normalizovaného e-mailu v rámci organizace; bez e-mailu podle jména bez diakritiky → jen jako „možná duplicita“, nikdy automaticky nesloučit. Existující záznamy se jen doplní, nepřepisují.

## 7. Bezpečnost a GDPR

- HTTPS + HSTS, bezpečnostní hlavičky (CSP, X-Content-Type-Options…), antiforgery, rate limiting.
- **Žádná osobní data v logu:** loguju jen Id; vyhledávání neposílá jména v URL do telemetrie (query string se v telemetrii ořezává); žádné logování těl požadavků.
- Data v EU regionu; Azure SQL má šifrování na disku (TDE) a automatické zálohy s obnovou k bodu v čase (7–35 dní).
- App se k SQL připojuje přes **Managed Identity** (žádné heslo v konfiguraci).
- Audit log změn oprávnění a přístupů. Export a výmaz dat osoby (GDPR práva) připraveno v modelu, endpointy jako další krok.

## 8. Nasazení v Azure (návrh, realizace později)

| Služba | K čemu | Proč |
|---|---|---|
| **Azure App Service** (Linux, B1) | běží API + React build jako jedna aplikace | nejjednodušší start: Azure řeší server, HTTPS certifikát i restart; žádné cold starty. (BackTrack má Container Apps → na CV obojí.) |
| **Azure SQL Database** (serverless / free offer) | databáze | spravovaný SQL Server, zálohy a šifrování v ceně, automaticky se uspí |
| **Key Vault** | tajné klíče (Google secret, admin e-mail, ACS) | App Service si je čte přes Managed Identity, nejsou v kódu ani v CI |
| **Blob Storage** | klíče Data Protection | aby restart neodhlásil všechny a nezneplatnil pozvánky |
| **Application Insights** | logy, chyby, výkon | bez osobních dat (viz výše) |
| **Communication Services Email** | pozvánky, reset hesla | |
| **GitHub Actions** (OIDC) | build, testy, deploy | přihlášení do Azure bez uloženého hesla |

Odhad ceny: cca 15–20 € měsíčně (hlavně App Service B1). Infrastruktura jako kód (Bicep) jako další krok.

## 9. Frontend

React 19 + TypeScript + Vite, React Router, TanStack Query, React Hook Form + Zod, Tailwind, CASL. Lokálně Vite proxy na API (stejný origin kvůli cookie).

## 10. Testy

- **Unit (xUnit + Moq):** poslední admin, kontrola vedoucího skupinky, párování CSV, upsert docházky, mapování rolí → oprávnění.
- **Integrační (Testcontainers SQL Server):** 401 bez přihlášení, 403 člen na admin endpointu, 403 vedoucí cizí skupinky, izolace organizací, allowlist (neznámý e-mail se nepřihlásí).

## 11. Mimo V1

Platby, registrace cizích, notifikace, 2FA UI, GDPR export/výmaz endpointy, přehled „kdo nechodí / není ve skupince“ (model ho umí, jde o jeden dotaz – klidně přidám, řekni).
