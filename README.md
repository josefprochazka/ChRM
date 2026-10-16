# ChRM – Church Relationship Management

[![CI](https://github.com/josefprochazka/ChRM/actions/workflows/ci.yml/badge.svg)](https://github.com/josefprochazka/ChRM/actions/workflows/ci.yml)

Interní systém pro církevní společenství (desítky až ~100 lidí), který nahrazuje Google Docs a Sheets:
lidé a noví příchozí, skupinky a jejich docházka, služby (vítač, hudebník…), poznámky
a „kdo se komu věnuje“. Aplikace je uzavřená jako skupina na Facebooku: bez přihlášení nikdo nevidí nic.

Zároveň je to ukázkový projekt pro medior/senior .NET pozice. Místa, kde demonstruji konkrétní
technologii nebo princip, jsou v kódu označená komentářem **`Ukázka: …`** (přehled níže).

## Co umí (verze 1)

| Oblast | Funkce |
|---|---|
| Lidé | seznam s hledáním (bez ohledu na diakritiku) a filtry, štítek člen/nečlen, datum prvního příchodu, noví příchozí |
| Služby | číselník služeb (spravuje admin), přidělení lidem s datem přiřazení, filtr „kdo má jakou službu“ |
| Skupinky | vedoucí = odkaz na osobu, členové s historií, filtr „kdo vede jakou skupinku“ |
| Docházka | vedoucí zaškrtá, kdo byl který týden, a vidí přehled za zvolené období |
| Péče | poznámky k lidem (postup) a přiřazení „kdo se mu věnuje“ |
| Import | opakovaný import z CSV (export z Google Sheets): náhled → import, bez duplicit, nic nepřepisuje |
| Přístup | Google přihlášení, nebo e-mail + heslo jen na pozvánku; seznam povolených lidí; role a oprávnění |
| Admin | přístupy, role (i povýšení na admina), číselník služeb, přehled „co kdo vidí“, auditní záznam |

Mimo V1 (záměrně): platby, registrace cizích uživatelů, notifikace, UI pro dvoufázové ověření.

## Spuštění

### Vše v Dockeru (jeden příkaz)

```bash
docker compose up --build
```

| Co | Kde |
|---|---|
| Aplikace (API + React) | http://localhost:8090 |
| E-maily (Mailpit) – pozvánky, reset hesla | http://localhost:8025 |
| SQL Server | `localhost,1433` (sa / heslo z `.env`) |

Při prvním spuštění se vytvoří databáze, společenství, výchozí služby a **demo data** (jen v prostředí
Development). Všechny demo účty mají heslo `Demo-heslo-123`:

| E-mail | Role | Co uvidí |
|---|---|---|
| `admin@chrm.local` | Admin + Vedoucí | vše |
| `vedouci@chrm.local` | Vedoucí | detaily lidí, poznámky, svou skupinku a její docházku |
| `hudebnik@chrm.local` | Člen + služba Hudebník | seznam lidí, svou skupinku, hudební sekci |
| `clen@chrm.local` | Člen | seznam lidí (bez e-mailů), svou skupinku, lidi, kterým se věnuje |

Nastavení (hesla, e-mail admina, Google OAuth) lze změnit v `.env` – viz [`.env.example`](.env.example).

### Lokální vývoj (Visual Studio / `dotnet run` + Vite)

```bash
docker compose up -d db mailpit                          # SQL Server + Mailpit
dotnet run --project src/ChRM.Api --launch-profile https  # API na https://localhost:7146 (migrace + seed automaticky)
cd web && npm install && npm run dev                      # React na http://localhost:5173 (proxy /api → API)
```

Testy: `dotnet test` (integrační testy potřebují běžící Docker – Testcontainers si spustí vlastní SQL Server).

### Přihlášení přes Google (volitelné)

V [Google Cloud Console](https://console.cloud.google.com/apis/credentials) založte OAuth client
(typ Web application) s redirect URI `http://localhost:8090/signin-google` (Docker) nebo
`https://localhost:7146/signin-google` (lokálně) a nastavte `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET`
v `.env`, případně `dotnet user-secrets set "Authentication:Google:ClientId" "…"` pro lokální běh.
Bez Google údajů funguje přihlášení e-mailem a heslem.

## Technologie a proč

| Technologie | Proč |
|---|---|
| **.NET 10 (LTS), ASP.NET Core, C#** | aktuální LTS, controllery + vestavěné OpenAPI |
| **Clean Architecture** (Domain / Application / Infrastructure / Api) | business pravidla nezávislá na databázi a webu, snadno testovatelná; moduly ve složkách (People, Groups…) → nový modul = nová složka |
| **EF Core 10 + SQL Server / Azure SQL** | relační data, migrace, pojmenované globální filtry (EF Core 10) pro izolaci společenství, `rowversion` pro souběžnost, česká kolace |
| **ASP.NET Core Identity** | hashování hesel, lockout, politika hesel, tokeny pro pozvánku a reset, role, externí přihlášení |
| **Cookie autentizace** (ne JWT) | React je na stejné doméně → HttpOnly cookie, žádný token v JavaScriptu (XSS ho neukradne), okamžité odhlášení po odebrání přístupu |
| **FluentValidation, ProblemDetails** | validace vstupů na jednom místě, jednotný formát chyb (RFC 9457) |
| **React 19 + TypeScript + Vite** | typově bezpečný frontend, rychlý vývoj |
| **TanStack Query, React Hook Form + Zod, Tailwind** | cache a stav dat ze serveru, formuláře s validací, jednoduché stylování |
| **CASL** | viditelnost UI podle oprávnění, která spočítal server |
| **xUnit + Moq, Testcontainers** | unit testy business logiky bez DB, integrační testy proti skutečnému SQL Serveru |
| **Docker, docker compose, GitHub Actions** | spuštění jedním příkazem, CI pro každý push |
| **Mailpit / Azure Communication Services Email** | lokálně se e-maily zachytí, v Azure se opravdu odešlou |

## Architektura

```
src/
  ChRM.Domain/          entity a doménová pravidla (Person, SmallGroup, AttendanceRecord, ServiceType…)
  ChRM.Application/     služby po modulech (People, Groups, Notes, Import, Admin…), DTO, validátory,
                        rozhraní repozitářů, mapa role → oprávnění
  ChRM.Infrastructure/  EF Core (DbContext, konfigurace, migrace, repozitáře), Identity, e-maily, CSV, seed
  ChRM.Api/             controllery, autentizace a autorizační policy, middleware, Dockerfile
web/                    React + TypeScript
tests/                  ChRM.UnitTests (xUnit + Moq), ChRM.IntegrationTests (WebApplicationFactory + Testcontainers)
docs/DESIGN.md          návrh: datový model, řízení přístupu, nasazení v Azure
```

Tok požadavku: **Controller** (HTTP + deklarace oprávnění) → **Service** (business pravidla, kontrola
vztahů typu „je vedoucí této skupinky“) → **Repository** (EF Core dotaz s projekcí do DTO, filtr organizace).

## Přístup a oprávnění

- **Vše zamčeno ve výchozím stavu**: `FallbackPolicy` vyžaduje přihlášení na každém endpointu bez `[AllowAnonymous]`.
- **Totožnost ≠ oprávnění**: Google (jen ověřený e-mail) nebo heslo určují, *kdo* to je. Pustí ho jen to,
  že je jeho osoba na seznamu povolených (`Person.HasAccess`). Kontroluje se při přihlášení **i při každém
  požadavku** → odebrání člověka platí okamžitě.
- **Účty jen na pozvánku**: admin dá přístup → e-mail s jednorázovým odkazem (platí 3 dny) → nastavení hesla
  zároveň potvrdí e-mail. Heslo min. 12 znaků (číslice, malé a velké písmeno), po 5 chybných pokusech
  zamčení na 15 minut, reset hesla e-mailem, rate limiting na přihlášení. 2FA (TOTP) má Identity připravené.
- **Role → oprávnění** ([`RolePermissions`](src/ChRM.Application/Authorization/RolePermissions.cs)):
  endpointy kontrolují oprávnění (`[HasPermission(...)]`), ne role. Ze stejné mapy vzniká přehled v adminu
  i seznam oprávnění pro React.
- **Vztah, ne jen role**: skupinku a docházku smí upravovat jen *její* vedoucí (nebo admin)
  ([`GroupAccess`](src/ChRM.Application/Groups/GroupAccess.cs)); poznámky vidí vedoucí, admin a ten,
  kdo se člověku věnuje.
- **Podle služby**: `[RequireService("hudebnik")]` – hudební sekci vidí jen lidé se službou Hudebník.
- **Filtrování v SQL**: člen bez práva na detail nedostane e-maily vůbec – nenačtou se z databáze.
- **React jen skrývá** (CASL), rozhoduje vždy server.
- **Dva admini**: posledního admina nelze odebrat ani degradovat; admin obrazovka upozorní, když je jen jeden.
  První admin vzniká při prvním spuštění z konfigurace (`Bootstrap:AdminEmail`), ne ze zdrojového kódu.

## Bezpečnost a GDPR

Členství v církvi prozrazuje vyznání → zvláštní kategorie osobních údajů.

- **Izolace společenství**: každá tabulka má `OrganizationId`, EF Core globální filtr ji přidá do každého
  dotazu a interceptor odmítne zápis do cizí organizace (ověřeno integračními testy).
- **Žádná osobní data v logu**: logují se jen Id; `Microsoft.AspNetCore` je na úrovni Warning (URL s hledaným
  jménem se nezapisuje), z telemetrie se odstraňuje query string, chybový handler loguje jen šablonu cesty.
- **Auditní záznam** změn přístupů, rolí, služeb a importů (jen Id osob, bez jmen).
- **HTTPS + HSTS**, bezpečnostní hlavičky (CSP, X-Frame-Options…), antiforgery token na všech změnách,
  cookie `HttpOnly` + `Secure` + `SameSite`.
- **Odebrání = archivace**: člověk zůstane v historii (docházka, poznámky), ale okamžitě ztratí přístup.
  Export a výmaz údajů osoby (práva subjektu údajů) jsou další krok.
- **V Azure**: data v EU regionu, šifrování na disku (TDE), automatické zálohy s obnovou k bodu v čase,
  připojení k databázi přes Managed Identity, tajné klíče v Key Vaultu.

## Nasazení v Azure (plán)

| Služba | K čemu |
|---|---|
| Azure App Service (Linux, B1) | běží aplikace (API + React) – Azure řeší server, HTTPS certifikát a restarty |
| Azure SQL Database (serverless) | databáze se zálohami a šifrováním |
| Azure Key Vault | tajné klíče (Google secret, e-mail admina, ACS) – App Service je čte přes Managed Identity |
| Blob Storage | klíče Data Protection (aby restart neodhlásil uživatele) |
| Application Insights | logy a chyby přes OpenTelemetry (stačí nastavit `APPLICATIONINSIGHTS_CONNECTION_STRING`) |
| Communication Services Email | pozvánky a reset hesla (`Email:Provider=Acs`) |
| GitHub Actions (OIDC) | build, testy, deploy bez uložených hesel |

Podrobněji v [docs/DESIGN.md](docs/DESIGN.md).

## Mapa ukázek (`Ukázka:` v kódu)

| Princip / technologie | Kde |
|---|---|
| FallbackPolicy – secure by default | [Api/DependencyInjection.cs](src/ChRM.Api/DependencyInjection.cs) |
| Cookie autentizace pro SPA, antiforgery | [Api/DependencyInjection.cs](src/ChRM.Api/DependencyInjection.cs), [AntiforgeryFilter.cs](src/ChRM.Api/Infrastructure/AntiforgeryFilter.cs) |
| Google OAuth, allowlist nad Identity | [AuthController.cs](src/ChRM.Api/Controllers/AuthController.cs), [ChrmSignInManager.cs](src/ChRM.Infrastructure/Identity/ChrmSignInManager.cs), [SignInService.cs](src/ChRM.Infrastructure/Identity/SignInService.cs) |
| ASP.NET Core Identity (hesla, lockout, tokeny) | [Infrastructure/DependencyInjection.cs](src/ChRM.Infrastructure/DependencyInjection.cs), [InvitationTokenProvider.cs](src/ChRM.Infrastructure/Identity/InvitationTokenProvider.cs) |
| Authorization policy, vlastní policy provider | [ChrmAuthorization.cs](src/ChRM.Api/Authorization/ChrmAuthorization.cs) |
| Resource-based autorizace (vedoucí skupinky) | [GroupAccess.cs](src/ChRM.Application/Groups/GroupAccess.cs) |
| Policy podle služby (štítku) | [AdminController.cs – SectionsController](src/ChRM.Api/Controllers/AdminController.cs) |
| Role → oprávnění, „vše zakázáno“ | [RolePermissions.cs](src/ChRM.Application/Authorization/RolePermissions.cs) |
| Multi-tenant global query filter (EF Core 10) | [ChrmDbContext.cs](src/ChRM.Infrastructure/Persistence/ChrmDbContext.cs) |
| SaveChangesInterceptor | [TenantSaveChangesInterceptor.cs](src/ChRM.Infrastructure/Persistence/TenantSaveChangesInterceptor.cs) |
| EF Core many-to-many s join entitou | [Person.cs](src/ChRM.Domain/People/Person.cs), [PeopleConfiguration.cs](src/ChRM.Infrastructure/Persistence/Configurations/PeopleConfiguration.cs) |
| Optimistická souběžnost (rowversion) | [PeopleService.cs](src/ChRM.Application/People/PeopleService.cs), [PeopleConfiguration.cs](src/ChRM.Infrastructure/Persistence/Configurations/PeopleConfiguration.cs) |
| Projekce do DTO a filtrování v SQL | [PersonRepository.cs](src/ChRM.Infrastructure/Persistence/Repositories/PersonRepository.cs) |
| Execution strategy + transakce (Azure SQL) | [UnitOfWork.cs](src/ChRM.Infrastructure/Persistence/UnitOfWork.cs) |
| Česká kolace v SQL Serveru | [ChrmCollations.cs](src/ChRM.Infrastructure/Persistence/Configurations/ChrmCollations.cs) |
| DI a rozhraní kvůli mockování | [Repositories.cs](src/ChRM.Application/Abstractions/Repositories.cs), [IAccountService.cs](src/ChRM.Application/Abstractions/IAccountService.cs) |
| Validace (FluentValidation), DTO recordy | [PeopleValidators.cs](src/ChRM.Application/People/PeopleValidators.cs), [PeopleContracts.cs](src/ChRM.Application/People/PeopleContracts.cs) |
| Centralizované chyby (ProblemDetails) | [GlobalExceptionHandler.cs](src/ChRM.Api/Infrastructure/GlobalExceptionHandler.cs) |
| Rate limiting, bezpečnostní hlavičky | [Api/DependencyInjection.cs](src/ChRM.Api/DependencyInjection.cs), [SecurityHeaders.cs](src/ChRM.Api/Infrastructure/SecurityHeaders.cs) |
| OpenTelemetry → Application Insights bez osobních dat | [Api/DependencyInjection.cs](src/ChRM.Api/DependencyInjection.cs) |
| Azure Communication Services Email | [EmailSenders.cs](src/ChRM.Infrastructure/Email/EmailSenders.cs) |
| TimeProvider místo DateTime.Now | [AppClock.cs](src/ChRM.Application/Common/AppClock.cs) |
| Guid v7 | [Entity.cs](src/ChRM.Domain/Common/Entity.cs) |
| CASL – viditelnost UI podle oprávnění | [ability.ts](web/src/auth/ability.ts), [abilityHooks.ts](web/src/auth/abilityHooks.ts) |
| TanStack Query, Zod + React Hook Form | [hooks.ts](web/src/api/hooks.ts), [personForm.ts](web/src/lib/personForm.ts) |
| Unit testy s Moq | [AccessServiceTests.cs](tests/ChRM.UnitTests/Services/AccessServiceTests.cs), [AttendanceServiceTests.cs](tests/ChRM.UnitTests/Services/AttendanceServiceTests.cs) |
| Integrační testy (401/403, izolace, pozvánka) | [AuthorizationTests.cs](tests/ChRM.IntegrationTests/Api/AuthorizationTests.cs), [ChrmApiFactory.cs](tests/ChRM.IntegrationTests/Infrastructure/ChrmApiFactory.cs) |
| Multi-stage Dockerfile, docker compose, CI | [Dockerfile](src/ChRM.Api/Dockerfile), [docker-compose.yml](docker-compose.yml), [ci.yml](.github/workflows/ci.yml) |
| Central Package Management | [Directory.Packages.props](Directory.Packages.props) |

## Testy

- **47 unit testů** (xUnit + Moq): mapa oprávnění, vedoucí skupinky, poslední admin, docházka, import CSV
  (párování, duplicity, neplatné řádky), doménová pravidla.
- **24 integračních testů** (WebApplicationFactory + Testcontainers SQL Server, skutečné přihlášení přes cookie):
  401 pro nepřihlášené, 403 pro člena bez práva, docházka jen pro vedoucího své skupinky, hudební sekce podle
  služby, okamžité odebrání přístupu, lockout, pozvánka s jednorázovým odkazem, antiforgery, izolace společenství.

## Známá omezení V1

- Jeden účet = jedno společenství (pro víc společenství na jednom e-mailu by role musely být per organizace).
- Klíče Data Protection se lokálně ukládají do volume; v Azure patří do Blob Storage (viz plán nasazení).
- Infrastruktura jako kód (Bicep) a deploy pipeline zatím nejsou.
