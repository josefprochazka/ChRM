# ChRM – Church Relationship Management

[![CI](https://github.com/josefprochazka/ChRM/actions/workflows/ci.yml/badge.svg)](https://github.com/josefprochazka/ChRM/actions/workflows/ci.yml)

Aplikace pro kostely a sbory, která nahrazuje sdílené Google Sheety – hlavně **rozpis nedělních služeb**
(kdo káže, hraje, hlídá děti, zvučí…), ale i seznam lidí, skupinky a „kdo se komu věnuje“.

Funguje jako skupiny na Facebooku: účet si založí kdokoli, kostel je vždy **soukromý a jen na pozvánku**,
kdo kostel založí, je jeho správce. Jeden účet může být ve více kostelích (v každém s jinou rolí).
Česky i anglicky, na mobilu jako aplikace (PWA).

Zároveň je to ukázkový projekt pro medior/senior .NET pozice. Místa, kde demonstruji konkrétní
technologii nebo princip, jsou v kódu označená komentářem **`Ukázka: …`** (přehled níže).

## Co umí

| Oblast | Funkce |
|---|---|
| Rozpis služeb | tabulka jako ve sheetu (barevné sloupce, na mobilu karty), klik do buňky = výběr lidí (nejdřív ti se službou, upozornění „ten den nemůže“ / „už slouží jinde“), text (písně, příběh), nadpis a poznámka dne, mimořádné dny, text pro WhatsApp |
| Moje služby | nejbližší služby, „nemůžu“ jedním klikem, „kdy nebudu“, odkaz do kalendáře v telefonu (iCal) |
| Kostely | založení kostela (výchozí sloupce rozpisu a služby), pozvánkový odkaz, žádosti o vstup se spárováním na člověka z rozpisu, přepínání mezi kostely |
| Přenos ze sheetu | vložit tabulku z Google Sheets (Ctrl+V) nebo CSV → náhled → import; pozná jména, sloupce i zkratky, nic nepřepíše |
| Lidé | seznam s hledáním bez diakritiky, člen/nečlen, telefon, služby, noví příchozí, import lidí z CSV |
| Skupinky | vedoucí, členové s historií (docházka je zatím v appce schovaná) |
| Péče | poznámky k lidem a „kdo se mu věnuje“ |
| Účet | registrace e-mailem (s potvrzením) nebo Google, jazyk CZ/EN, vlastní AI klíč (šifrovaně, píše komentáře k Bibli) |
| Správa | role v kostele (Správce, Vedoucí, Člen), číselník služeb, sloupce rozpisu, přehled „co kdo vidí“, audit; správce platformy vidí jen názvy kostelů a počty |

## Spuštění

### Vše v Dockeru (jeden příkaz)

```bash
docker compose up --build
```

| Co | Kde |
|---|---|
| Aplikace (API + React) | http://localhost:8090 |
| E-maily (Mailpit) – potvrzení registrace, pozvánky, reset hesla | http://localhost:8025 |
| MySQL 8.0 | `localhost:3307` (chrm / heslo z `.env`; port 3307, ať se nepere s lokální MySQL) – nastavená jako produkční server |

Při prvním spuštění se vytvoří databáze a v prostředí Development **demo kostel „Kostel Ukázka“** se smyšlenými
lidmi a rozpisem na 12 nedělí. Všechny demo účty mají heslo `Demo-heslo-123`:

| E-mail | Role | Co uvidí |
|---|---|---|
| `admin@chrm.local` | Správce kostela + správce platformy | vše, včetně nastavení kostela, importu a přehledu platformy |
| `vedouci@chrm.local` | Vedoucí | rozpis (i úpravy), detaily lidí, poznámky, svou skupinku |
| `clen@chrm.local` | Člen + služby Hudebník, Vyznavač | rozpis, své služby, seznam lidí, hudební sekci |

Nový účet si můžeš i zaregistrovat – potvrzovací e-mail přijde do Mailpitu.
Nastavení (hesla, e-mail správce platformy, Google OAuth) lze změnit v `.env` – viz [`.env.example`](.env.example).
Pro **ostrá data na PC** (bez demo kostela a účtů se známým heslem): v `.env` `DEMO_DATA=false`, prázdné `DEV_PASSWORD`
a `ADMIN_EMAIL` = tvůj e-mail – účet si pak zaregistruješ. Záloha/obnova: `scripts\zaloha.ps1`, `scripts\obnova.ps1`.

### Lokální vývoj (`dotnet run` + Vite)

```bash
docker compose up -d db mailpit                          # MySQL + Mailpit
dotnet run --project src/ChRM.Api --launch-profile http   # API na http://localhost:5157 (migrace + seed automaticky)
cd web && npm install && npm run dev                      # React na http://localhost:5173 (proxy /api, /cal → API)
```

Testy: `dotnet test` (integrační testy potřebují běžící Docker – Testcontainers si spustí vlastní MySQL 8).

### Přihlášení přes Google (volitelné)

V [Google Cloud Console](https://console.cloud.google.com/apis/credentials) založ OAuth client
(typ Web application) s redirect URI `http://localhost:8090/signin-google` (Docker) nebo
`http://localhost:5157/signin-google` (lokálně) a nastav `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET`
v `.env`, případně `dotnet user-secrets set "Authentication:Google:ClientId" "…"` pro lokální běh.
Bez Google údajů funguje přihlášení e-mailem a heslem (tlačítko Google se pak nezobrazí).

## Technologie a proč

| Technologie | Proč |
|---|---|
| **.NET 10 (LTS), ASP.NET Core, C#** | aktuální LTS, controllery + vestavěné OpenAPI |
| **Clean Architecture** (Domain / Application / Infrastructure / Api) | business pravidla nezávislá na databázi a webu, snadno testovatelná; moduly ve složkách (People, Groups, Schedule…) → nový modul = nová složka |
| **EF Core 10 + MySQL 8** (MySql.EntityFrameworkCore) | relační data, migrace, pojmenované globální filtry (EF Core 10) pro izolaci kostelů, česká kolace pro řazení, přesná kolace pro tokeny, hledání bez diakritiky; MySQL už běží na cílovém serveru |
| **ASP.NET Core Identity** | hashování hesel, lockout, potvrzení e-mailu, reset hesla, externí přihlášení |
| **Cookie autentizace** (ne JWT) | React je na stejné doméně → HttpOnly cookie, žádný token v JavaScriptu (XSS ho neukradne), okamžité odebrání přístupu |
| **Data Protection** | šifrování uloženého AI klíče uživatele |
| **FluentValidation, ProblemDetails, RequestLocalization** | validace vstupů na jednom místě, jednotný formát chyb (RFC 9457), chybové hlášky česky / anglicky podle jazyka uživatele |
| **React 19 + TypeScript + Vite, Tailwind 4, lucide** | typově bezpečný frontend, mobile-first vzhled |
| **TanStack Query, React Hook Form + Zod, react-i18next** | cache dat ze serveru, formuláře s validací, překlady CZ/EN |
| **CASL** | viditelnost UI podle oprávnění, která spočítal server |
| **xUnit + Moq, Testcontainers** | unit testy business logiky bez DB, integrační testy proti skutečné MySQL 8 |
| **Docker, docker compose, GitHub Actions** | spuštění jedním příkazem, CI pro každý push |
| **Mailpit / SMTP / Azure Communication Services Email** | lokálně se e-maily zachytí, v provozu se opravdu odešlou |

## Architektura

```
src/
  ChRM.Domain/          entity a doménová pravidla (Organization, Person, ScheduleDay, SmallGroup…)
  ChRM.Application/     služby po modulech (People, Groups, Schedule, Notes, Import, Admin, Profile…),
                        DTO, validátory, rozhraní repozitářů, mapa role → oprávnění, parser sheetu
  ChRM.Infrastructure/  EF Core (DbContext, konfigurace, migrace, repozitáře), Identity a kostely,
                        e-maily, CSV, iCal, seed
  ChRM.Api/             controllery, autentizace a autorizační policy, middleware, Dockerfile
web/                    React + TypeScript (PWA)
tests/                  ChRM.UnitTests (xUnit + Moq), ChRM.IntegrationTests (WebApplicationFactory + Testcontainers)
docs/DESIGN.md          návrh: datový model, řízení přístupu, nasazení
```

Tok požadavku: **Controller** (HTTP + deklarace oprávnění) → **Service** (business pravidla, kontrola
vztahů typu „je vedoucí této skupinky“) → **Repository** (EF Core dotaz s projekcí do DTO, filtr kostela).

## Přístup a oprávnění

- **Vše zamčeno ve výchozím stavu**: `FallbackPolicy` vyžaduje přihlášení *a otevřený kostel* na každém
  endpointu bez výjimky; účet bez kostela smí jen na svůj profil a na pozvánky.
- **Účet ≠ člen kostela**: účet je jen totožnost. Do kostela se dostane přes pozvánku – odkaz (žádost
  schválí správce) nebo pozvání na e-mail (vstup rovnou). Role, služby a přístup jsou vždy **per kostel**
  a přepočítávají se při **každém požadavku** → odebrání přístupu platí okamžitě.
- **Hesla**: min. 10 znaků (bez nucených speciálních znaků), potvrzení e-mailu, po 5 chybných pokusech
  zamčení, reset e-mailem, rate limiting na přihlášení. Registrace neprozradí, jestli e-mail už existuje.
- **Role → oprávnění** ([`RolePermissions`](src/ChRM.Application/Authorization/RolePermissions.cs)):
  endpointy kontrolují oprávnění (`[HasPermission(...)]`), ne role. Ze stejné mapy vzniká přehled v adminu
  i seznam oprávnění pro React.
- **Vztah, ne jen role**: skupinku a docházku smí upravovat jen *její* vedoucí (nebo správce)
  ([`GroupAccess`](src/ChRM.Application/Groups/GroupAccess.cs)); na volné místo v rozpisu se smí zapsat jen
  člověk s danou službou.
- **Podle služby**: `[RequireService("hudebnik")]` – hudební sekci vidí jen lidé se službou Hudebník.
- **Filtrování v SQL**: člen bez práva na detail nedostane e-maily vůbec – nenačtou se z databáze.
- **React jen skrývá** (CASL), rozhoduje vždy server.
- **Více správců**: posledního správce kostela nelze odebrat ani degradovat.
- **Správce platformy** (e-mail z konfigurace `Bootstrap:PlatformAdminEmail`) vidí jen názvy kostelů a počty,
  může kostel zablokovat nebo smazat – data kostelů nečte.

## Bezpečnost a GDPR

Členství v církvi prozrazuje vyznání → zvláštní kategorie osobních údajů.

- **Izolace kostelů**: každá tabulka má `OrganizationId`, EF Core globální filtr ji přidá do každého
  dotazu a interceptor odmítne zápis do cizího kostela (ověřeno integračními testy).
- **Informace pro členy**: při prvním vstupu do kostela se zobrazí krátké a srozumitelné poučení, co se o
  člověku vede a kdo to vidí.
- **Žádná osobní data v logu**: logují se jen Id; chybový handler loguje jen šablonu cesty.
- **Auditní záznam** změn přístupů, rolí, služeb, importů a žádostí o vstup (jen Id osob, bez jmen).
- **Bezpečnostní hlavičky** (CSP, X-Frame-Options…), antiforgery token na všech změnách,
  cookie `HttpOnly` + `Secure` + `SameSite`.
- **Kalendářní odkaz** obsahuje náhodný token, jde kdykoli vyměnit; AI klíč je šifrovaný a celý se nikdy nevrací.
- **Odebrání = archivace**: člověk zůstane v historii, ale okamžitě ztratí přístup.

## Nasazení

Vlastní server bez Dockeru: framework-dependent build (.NET 10 runtime na serveru) jako systemd služba za Apache, MySQL 8 na localhostu,
noční šifrovaná záloha (GPG) e-mailem. Postup, skripty a návrhy konfigurace: [deploy/NASAZENI.md](deploy/NASAZENI.md).
Lokálně (a pro jiné hostingy) jeden Docker image (API + React), konfigurace přes proměnné prostředí
(`ConnectionStrings__Database`, `App__PublicBaseUrl`, `Bootstrap__PlatformAdminEmail`, SMTP, Google).
Podrobněji v [docs/DESIGN.md](docs/DESIGN.md).

## Mapa ukázek (`Ukázka:` v kódu)

| Princip / technologie | Kde |
|---|---|
| FallbackPolicy – secure by default | [Api/DependencyInjection.cs](src/ChRM.Api/DependencyInjection.cs) |
| Cookie autentizace pro SPA, antiforgery | [Api/DependencyInjection.cs](src/ChRM.Api/DependencyInjection.cs), [AntiforgeryFilter.cs](src/ChRM.Api/Infrastructure/AntiforgeryFilter.cs) |
| Registrace, potvrzení e-mailu, Google OAuth | [AuthController.cs](src/ChRM.Api/Controllers/AuthController.cs), [SignInService.cs](src/ChRM.Infrastructure/Identity/SignInService.cs), [EmailConfirmationTokenProvider.cs](src/ChRM.Infrastructure/Identity/EmailConfirmationTokenProvider.cs) |
| Claims per kostel, přepočet při každém požadavku | [ChrmClaimsPrincipalFactory.cs](src/ChRM.Infrastructure/Identity/ChrmClaimsPrincipalFactory.cs) |
| Kostely, pozvánky, žádosti o vstup | [ChurchDirectory.cs](src/ChRM.Infrastructure/Identity/ChurchDirectory.cs), [ChurchSetup.cs](src/ChRM.Infrastructure/Identity/ChurchSetup.cs) |
| Authorization policy, vlastní policy provider | [ChrmAuthorization.cs](src/ChRM.Api/Authorization/ChrmAuthorization.cs) |
| Resource-based autorizace (vedoucí skupinky) | [GroupAccess.cs](src/ChRM.Application/Groups/GroupAccess.cs) |
| Policy podle služby (štítku) | [AdminController.cs – SectionsController](src/ChRM.Api/Controllers/AdminController.cs) |
| Role → oprávnění, „vše zakázáno“ | [RolePermissions.cs](src/ChRM.Application/Authorization/RolePermissions.cs) |
| Multi-tenant global query filter (EF Core 10) | [ChrmDbContext.cs](src/ChRM.Infrastructure/Persistence/ChrmDbContext.cs) |
| SaveChangesInterceptor | [TenantSaveChangesInterceptor.cs](src/ChRM.Infrastructure/Persistence/TenantSaveChangesInterceptor.cs) |
| Optimistická souběžnost (concurrency token) | [PeopleService.cs](src/ChRM.Application/People/PeopleService.cs), [PeopleConfiguration.cs](src/ChRM.Infrastructure/Persistence/Configurations/PeopleConfiguration.cs) |
| Projekce do DTO, hledání bez diakritiky (kolace) | [PersonRepository.cs](src/ChRM.Infrastructure/Persistence/Repositories/PersonRepository.cs) |
| Execution strategy + transakce | [UnitOfWork.cs](src/ChRM.Infrastructure/Persistence/UnitOfWork.cs) |
| Kolace v MySQL (české řazení, přesná shoda) | [ChrmCollations.cs](src/ChRM.Infrastructure/Persistence/Configurations/ChrmCollations.cs), [CollationReconciler.cs](src/ChRM.Infrastructure/Persistence/CollationReconciler.cs) |
| Parser vložené tabulky (datumy, jména, zkratky sloupců) | [ScheduleSheetParser.cs](src/ChRM.Application/Schedule/ScheduleSheetParser.cs) |
| iCal feed do kalendáře | [CalendarWriter.cs](src/ChRM.Application/Schedule/CalendarWriter.cs), [CalendarFeed.cs](src/ChRM.Infrastructure/Persistence/CalendarFeed.cs) |
| Šifrování tajemství (Data Protection) | [AccountProfileService.cs](src/ChRM.Infrastructure/Identity/AccountProfileService.cs) |
| Validace (FluentValidation), DTO recordy | [PeopleValidators.cs](src/ChRM.Application/People/PeopleValidators.cs), [PeopleContracts.cs](src/ChRM.Application/People/PeopleContracts.cs) |
| Centralizované chyby (ProblemDetails), lokalizace | [GlobalExceptionHandler.cs](src/ChRM.Api/Infrastructure/GlobalExceptionHandler.cs) |
| Rate limiting, bezpečnostní hlavičky | [Api/DependencyInjection.cs](src/ChRM.Api/DependencyInjection.cs), [SecurityHeaders.cs](src/ChRM.Api/Infrastructure/SecurityHeaders.cs) |
| E-maily (SMTP / Azure Communication Services) | [EmailSenders.cs](src/ChRM.Infrastructure/Email/EmailSenders.cs) |
| TimeProvider místo DateTime.Now | [AppClock.cs](src/ChRM.Application/Common/AppClock.cs) |
| Guid v7 | [Entity.cs](src/ChRM.Domain/Common/Entity.cs) |
| CASL – viditelnost UI podle oprávnění | [ability.ts](web/src/auth/ability.ts), [abilityHooks.ts](web/src/auth/abilityHooks.ts) |
| TanStack Query, Zod + React Hook Form, i18next | [hooks.ts](web/src/api/hooks.ts), [personForm.ts](web/src/lib/personForm.ts), [i18n](web/src/i18n/index.ts) |
| Unit testy s Moq | [AccessServiceTests.cs](tests/ChRM.UnitTests/Services/AccessServiceTests.cs), [AttendanceServiceTests.cs](tests/ChRM.UnitTests/Services/AttendanceServiceTests.cs) |
| Integrační testy (registrace, kostely, 401/403, izolace) | [ChurchAndScheduleTests.cs](tests/ChRM.IntegrationTests/Api/ChurchAndScheduleTests.cs), [AuthorizationTests.cs](tests/ChRM.IntegrationTests/Api/AuthorizationTests.cs), [ChrmApiFactory.cs](tests/ChRM.IntegrationTests/Infrastructure/ChrmApiFactory.cs) |
| Multi-stage Dockerfile, docker compose, CI | [Dockerfile](src/ChRM.Api/Dockerfile), [docker-compose.yml](docker-compose.yml), [ci.yml](.github/workflows/ci.yml) |
| Central Package Management | [Directory.Packages.props](Directory.Packages.props) |

## Testy

- **86 unit testů** (xUnit + Moq): mapa oprávnění, vedoucí skupinky, poslední správce, docházka, import CSV,
  parser vloženého rozpisu (datumy, jména, sloupce), iCal, doménová pravidla.
- **48 integračních testů** (WebApplicationFactory + Testcontainers MySQL 8, skutečné přihlášení přes cookie):
  registrace s potvrzením e-mailu, založení kostela, pozvánka a schválení žádosti, rozpis a zapsání se,
  401/403, okamžité odebrání přístupu, lockout, antiforgery, izolace kostelů, moduly a písně, hledání bez diakritiky,

## Známá omezení

- Stránky Lidé, Skupinky a Správa jsou zatím jen česky (rozpis, účet a kostely jsou i anglicky).
- Čtení Bible (plán na 52/53 týdnů, čtečka, komentáře přes Gemini nebo Claude) patří k účtu, ne ke kostelu; nevidí ho ani správce.
- Správce se může podívat do appky očima jiného člověka – jen pro čtení, se záznamem v auditu (`ViewAsMiddleware`).
- Klíče Data Protection se ukládají do volume – při nasazení musí být na trvalém úložišti.
