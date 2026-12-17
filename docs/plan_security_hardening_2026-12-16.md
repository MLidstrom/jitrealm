# Plan: säkerhetshärdning av JitRealm

**Skapad:** 2026-12-16
**Status:** Genomförd — S1–S19 är klara 2026-12-17 (S5 med alternativ A). Avvikelser och kvarvarande begränsningar står i avsnitt 12.
**Reviderad:** 2026-12-16 efter kontroll mot koden (se avsnitt 11)
**Underlag:** Säkerhetsgranskningen 2026-12-16 av koden på `main` (efter `2a73192`) samt `SECURITY.md`, `appsettings.json` och befintliga tester.
**Mål:** Stäng de identifierade säkerhetsluckorna och gör gränserna tydliga, utan att ändra spelupplevelsen eller bryta kompatibilitet med `World/`.

---

## 1. Sammanfattning

**Sandboxen för världskod går att kringgå.** `ForbiddenSymbolValidator` stoppar direkta anrop till `System.IO`, `System.Net` med flera, men världskod kan i stället anropa drivrutinens egna publika klasser (skapa konton, göra sig till wizard, banna, skriva filer) och använda reflektion (`MethodBase.Invoke`). Detta är bekräftat genom kompilering och validering (S5). Idag kan bara wizards och den som har filåtkomst lägga in världskod, så risken är inte nåbar för spelare, men sandboxen ger inget skydd.

I övrigt är grunden god: SQL är parametriserad, lösenord lagras med PBKDF2-SHA256 (600 000 iterationer), kontofiler skrivs atomiskt och NuGet rapporterar inga sårbara paket.

De största riskerna för en exponerad server:

1. Världskod har i praktiken samma rättigheter som serverprocessen (S5).
2. Telnet saknar anslutningstak, inloggningstid och registreringsthrottle, och indata saknar längdgräns både för telnet och SSH (S2, S3).
3. PBKDF2 körs synkront, för telnet på spelloopen, och brute-force-skyddet är bara per IP (S4).
4. Spelare kan styra LLM-NPC:er och driva upp antalet LLM-anrop utan tak (S16, S17).
5. `.env` uppges ha innehållit en levande OpenAI-nyckel i klartext (S1).

---

## 2. Hotmodell och avgränsning

| Aktör | Förtroende | Kommentar |
|---|---|---|
| Anonym nätverksklient (telnet/SSH) | **Obetrodd** | Får aldrig kunna skapa obegränsat med konton/anslutningar, brute-forcea eller utmatta servern. |
| Inloggad spelare | **Obetrodd** | Får inte komma åt wizard-kommandon eller andra spelares data. |
| Wizard | **Betrodd** | Får redigera `World/` via wizard-kommandon. `IsWizard` styrs av kontofilen. |
| Text från LLM-modellen | **Obetrodd** | Påverkas av vad spelare skriver och får därför inte ge mer makt än spelaren själv har. |
| Världskod (`World/`) | **Delvis betrodd** | `SECURITY.md` säger att sandboxen inte är en säkerhetsgräns mot fientlig världskod. Beslut behövs om detta ska ändras (se S6). |
| Lokal administratör / filsystemet | **Betrodd** | Kan skriva `players/*.json` och `.env`; det är en lokal förtroendegräns. |

Standardkonfigurationen binder telnet och SSH till loopback (`127.0.0.1`), vilket minskar den direkta exponeringen. Planen utgår från att servern förr eller senare kan exponeras via stunnel/reverse proxy eller `BindAddress: any`.

---

## 3. Prioriterad översikt

| ID | Åtgärd | Allvarlighet | Uppskattad insats | Fas |
|---|---|---|---|---|
| S1 | Rotera exponerad OpenAI-nyckel och städa hemligheter | Hög | 0,5 tim | 0 |
| S5 | Sandbox: kringgående via drivrutinsklasser och reflektion | Hög | 0,5 dag (A) / 5–10 dagar (B) | 0 (beslut) + 2 |
| S2 | Anslutningstak, inloggningstid, radlängd och indataflöde | Hög | 1–2 dagar | 1 |
| S3 | Registreringsthrottle även för telnet | Medel | 0,5 dag | 1 |
| S4 | Konto-throttle och flytta PBKDF2 från spelloop och FxSsh-tråd | Medel | 1–2 dagar | 1 |
| S16 | LLM-NPC: promptinjektion och kommandomarkup | Medel | 1–2 dagar | 1 |
| S17 | LLM: tak för anrop och information om molnmodell | Medel | 1 dag | 1 |
| S18 | Reserverade spelarnamn | Medel | 0,5 dag | 1 |
| S6 | Tidsgränser och karantän för världskod | Medel | 2 dagar | 2 |
| S7 | `async void`, fire-and-forget och backpressure | Medel | 1–2 dagar | 2 |
| S8 | Dubbelinloggning (`_loggedInPlayers`) | Låg | 0,5 dag | 2 |
| S9 | SSH public-key för bannad användare | Låg | 0,5 tim | 2 |
| S10 | `IsWizard` och lokal förtroendegräns | Låg | 0,5 dag | 3 |
| S11 | Debug-logg och känslig data | Låg | 0,5 dag | 3 |
| S12 | PostgreSQL SSL fail-closed för fjärr-DB | Låg | 0,5 dag | 3 |
| S13 | WizardFilesystem: stärk prefixkontrollen | Låg (försvarsdjup) | 0,5 dag | 3 |
| S14 | Telnet klartextpolicy | Låg | 0,5 dag | 3 |
| S15 | Konfigurations- och dokumentsynk | Låg | 0,5 dag | 3 |
| S19 | Styrtecken i spelartext | Låg | 0,5 dag | 3 |

Uppskattningarna är grova och förutsätter att arbetet görs av en utvecklare som känner koden.

---

## 4. Detaljerade åtgärder

### S1 — Rotera exponerad OpenAI-nyckel och städa hemligheter (P0)

**Problem**
`.env` finns på disk och innehåller en OpenAI-nyckel (värdet återges inte här) samt PostgreSQL-uppgifter. Filen är gitignorerad (`.gitignore`), men nyckeln har funnits i klartext och ska betraktas som exponerad. `appsettings.json` innehåller inga hemligheter (`Memory.ConnectionString` är tom).

**Kontroll 2026-12-16:** Påståendet stämmer inte med nuläget. `.env` innehåller bara PostgreSQL-uppgifter, och ingen OpenAI-nyckel hittades i arbetskatalogen, git-historiken eller `OPENAI_API_KEY`. Om en nyckel har funnits måste den letas upp hos leverantören.

**Steg**
1. Rotera/avveckla den gamla nyckeln hos leverantören. Skapa en ny med minsta nödvändiga behörighet.
2. Uppdatera `.env` (och eventuell servermiljö) med den nya nyckeln.
3. Verifiera att filen inte är spårad:
   - `git check-ignore -v .env`
   - `git log --all -- .env` (ska vara tomt)
   - Båda kontrollerade vid revisionen: filen ignoreras (`.gitignore:575`) och finns inte i historiken. JitRealm stöder bara Ollama, så kontrollera om nyckeln alls behövs; annars räcker det att återkalla den.
4. Sök igenom repo, git-historik och loggar efter nyckelmönster med t.ex. gitleaks/trufflehog eller `git grep`. Bestäm separat om historiken ska skrivas om — rotering är viktigast.
5. Säkerställ att `llm_debug.log` inte loggar hemligheter (se S11).
6. Dokumentera rutinen i `SECURITY.md`.

**Filer:** `.env` (lokalt, ej versionshanterad), `SECURITY.md`, `.gitignore`.
**Acceptans:** Gammal nyckel är ogiltig; ny nyckel finns bara i `.env`/miljövariabler; inga hemligheter i git eller loggar.

---

### S2 — Anslutningstak, inloggningstid, radlängd och indataflöde (P1)

**Problem**
- `Server.MaxConnections` (standard `0`) läses men tillämpas inte i `TelnetServer`/`AcceptPendingConnectionsAsync`; SSH har däremot `Ssh.MaxConnections` (50) i `SshListener.cs:83`.
- Telnet saknar inloggningstimeout. `OnClientConnected` väntar på `ReadLineBlockingAsync()` utan tidsgräns (`GameServer.Login.cs:103`).
- Alla anslutningar, även SSH, kör radredigeraren (`EnableLineEditMode` i `OnClientConnected` och `OnSshLogin`). Den obegränsade bufferten är därför `LineEditor._line` (och historiken med 100 rader), inte bara `TelnetSession._currentLine`. Infogning mitt på en lång rad ritar dessutom om resten av raden för varje tecken.
- `PumpAvailableBytes` loopar så länge `Available > 0`. En klient som skickar snabbare än servern läser kan hålla kvar spelloopen där, och `_completedLines` växer utan gräns.
- Det finns ingen gräns för kommandon per sekund och session utöver att en rad behandlas per loopvarv.

**Steg**
1. Inför en räknare för aktiva telnet-anslutningar (t.ex. i `TelnetServer` eller `GameServer`) och avvisa/stäng anslutningar över taket. Bestäm om `0` ska betyda "obegränsat" (nuvarande standard) eller om standarden ska höjas till exempelvis 50–200; dokumentera valet i `DriverSettings` och `appsettings.json`.
2. Lägg till `Server.LoginTimeoutSeconds` (förslag: 60) och eventuellt `Server.IdleTimeoutSeconds` (förslag: 900). Skicka en `CancellationToken` med timeout till `ReadLineBlockingAsync` under login (metoden har redan stöd för token, `TelnetSession.cs:288`) och stäng anslutningen med ett tydligt meddelande vid timeout.
3. Begränsa radlängden i `LineEditor` och i `TelnetSession` (förslag: 1024 tecken, konfigurerbart) och begränsa `_completedLines`-kön. `sshkey add` behöver rymma en hel publik nyckel.
3b. Läs högst ett fast antal byte per session och loopvarv, och inför en enkel kommandobudget (t.ex. 10 kommandon/s med kort burst).
4. Frikoppla alltid räknaren i `Dispose`/`finally` så att en avbruten anslutning frigör en plats.
5. Logga avvisade anslutningar och timeouts (rate-limiterad logg).

**Filer:** `Mud/Network/TelnetServer.cs`, `Mud/Network/GameServer.cs`, `Mud/Network/GameServer.Login.cs`, `Mud/Network/TelnetSession.cs`, `Mud/Network/LineEditor.cs`, `Mud/Configuration/DriverSettings.cs`, `appsettings.json`.
**Tester:** Enhets-/integrationstester för anslutningstak (t.ex. med fejkad lyssnare/session), timeout via `CancellationToken`, lång rad och frigöring av plats vid disconnect.
**Acceptans:** Anslutning utöver taket avvisas; en klient som inte loggar in stängs efter konfigurerad tid; en rad kan inte växa obegränsat; alla anslutningar frigörs korrekt.

---

### S3 — Telnet-registrering ska omfattas av samma IP-throttle som SSH (P1)

**Problem**
- `OnClientConnected` anropar `HandleCreatePlayerAsync(session)` utan `limitedByAddress: true` (`GameServer.Login.cs:114`), medan SSH-vägen skickar `true` (`:45`).
- `IsRegistrationBlocked` kontrolleras bara i `SshListener.cs:157`, inte i telnet-flödet.
- `RecordRegistration` sker bara när `limitedByAddress` är sant (`GameServer.Login.cs:340–341`).
- Resultat: en IP kan skapa obegränsat med konton över telnet.

**Steg**
1. Flytta kontrollen in i `HandleCreatePlayerAsync` så att båda vägarna får den: före namninsamlingen, om `_authenticator.IsRegistrationBlocked(session.RemoteAddress)` → visa meddelande och stäng.
2. Registrera alltid lyckad registrering med `_authenticator.RecordRegistration(session.RemoteAddress)` efter `CreateAccountAsync`, oavsett väg. Ta bort parametern `limitedByAddress` om den inte längre behövs, så att ingen framtida anropare kan glömma den.
3. Behåll SSH:s förkontroll i `SshListener.cs:157` om den ger bättre tidig återkoppling.
4. Dokumentera att bakom stunnel ser alla klienter ut som `127.0.0.1`; se S4 och öppna beslut.
5. Överväg ett totalt tak för nya konton per timme. `fame` läser alla kontofiler, så många skräpkonton gör servern långsam.

**Filer:** `Mud/Network/GameServer.Login.cs`, `Mud/Network/Ssh/SshListener.cs`, `Mud/Players/PlayerAuthenticator.cs`.
**Tester:** `PlayerAuthenticatorTests`/nya registreringstester: tre konton per timme och adress på både telnet- och SSH-vägen, fjärde avvisas, annan adress påverkas inte, spärren släpper efter en timme.
**Acceptans:** Telnet och SSH delar samma registreringsgräns.

---

### S4 — Konto-throttle och flytta PBKDF2 bort från FxSsh-tråden (P1)

**Problem**
- `LoginThrottle` nycklas av fjärradressen (standard 5 misslyckanden/10 min → 5 min låsning). Bakom stunnel/HAProxy delar alla klienter `127.0.0.1`, så en angripare kan låsa ute alla.
- Det finns ingen per-konto-throttle; distribuerad brute-force mot ett visst namn bromsas bara av PBKDF2-kostnaden.
- För telnet körs hela inloggningen på spelloopen (`GameLoopContext`), så varje lösenordskontroll och kontoskapande stoppar världen för alla medan PBKDF2 räknar. Det gäller även `password`.
- PBKDF2 med 600 000 iterationer körs synkront i FxSsh:s autentiseringshändelser via `GetAwaiter().GetResult()` (`SshListener.cs:137` och `:170`). Många samtidiga försök kan därför blockera arbetartrådar och belasta CPU.

**Steg**
1. Utöka `LoginThrottle`/`PlayerAuthenticator` med en andra nyckel för normaliserat spelarnamn (t.ex. `user:<lowercase>`), parallellt med adressnyckeln. Förslag: 10 misslyckanden/15 min per konto och en kortare global backoff. Svara likadant oavsett om kontot finns (ingen kontouppräkning).
1b. Kör `Derive` utanför spelloopen (`await Task.Run(...)` i `PlayerAccountService`) och fortsätt sedan på loopen.
2. Begränsa antalet samtidiga dyra verifieringar med en `SemaphoreSlim` (t.ex. 2–4) och överväg att köra verifieringen via `Task.Run` med timeout. Undvik att blockera FxSsh-tråden med `.GetAwaiter().GetResult()`; om FxSsh kräver synkront svar, säkerställ att verifieringen är snabb och att concurrency är begränsad. Behåll 600 000 iterationer om inte hotbilden motiverar annat.
3. Se över att även publika nyckelförsök omfattas av adress-/kontobegränsning (MaxKeyAttempts finns redan).
4. Säkerställ att throttle-entrierna rensas/prunas och inte växer obegränsat.
5. Logga throttlinghändelser utan att läcka kontouppgifter.

**Filer:** `Mud/Players/PlayerAuthenticator.cs`, `Mud/Players/LoginThrottle.cs`, `Mud/Network/Ssh/SshListener.cs`, `Mud/Players/PlayerAccountService.cs`.
**Tester:** Per-konto-throttle, per-adress-throttle, samtidighetsgräns, utgång/låsning, ingen skillnad i svar för okänt/ känt konto.
**Acceptans:** Distribuerad brute-force mot ett konto bromsas; många samtidiga SSH-försök ger inte okontrollerad CPU; normal inloggning påverkas inte märkbart.

---

### S5 — Sandbox: kringgående via drivrutinsklasser och reflektion (P0 beslut, P2 genomförande)

**Problem**
Bekräftat 2026-12-16 genom att kompilera och validera testkod (ingen kod kördes). Följande godkänns idag:

| Världskod kan | Via |
|---|---|
| Skapa konton och, med `UpdateAsync`, sätta `IsWizard = true` eller ändra andras konton | `new PlayerAccountService(new DriverSettings())` |
| Skriva nyckelfiler och loggfiler | `SshHostKey.LoadOrCreate`, `LlmDebugLogger` |
| Banna spelare | `new BanManager(dir).Ban(...)` |
| Anropa valfria metoder via reflektion | `RuntimeReflectionExtensions.GetRuntimeMethods` + `MethodBase.Invoke` |
| Starta bakgrundsarbete som aldrig slutar | `Task.Run` |

Orsaker: hela drivrutinsassemblyn refereras av världskod (`SafeReferences`), och valideringen är en spärrlista som inte omfattar `JitRealm.*`, `System.Reflection` som namnrymd eller `MethodBase`.

Dessutom:
- `GetObject<T>(id)` returnerar den levande instansen och `GetDaemon<T>` den levande daemon-singletonen (`SandboxedWorldAccess.cs`), med bland annat `SetTime`/`SetWeather`. XML-docen i `ISandboxedWorldAccess.cs` säger ändå "read-only".
- `System.Console` är tillåtet; `Console.ReadLine` på spelloopen stoppar servern.
- `SECURITY.md` säger att sandboxen inte är en säkerhetsgräns mot fientlig världskod, men anger inte att världskod når konton och filer.

**Beslut som krävs först**
- **Alternativ A (rekommenderas så länge bara betrodda wizards skriver världskod):** Säg rakt ut i `SECURITY.md` och `CLAUDE.md` att den som får skriva i `World/` har samma rättigheter som serverprocessen. Ge wizard-rätt därefter. Gör ändå de billiga skärpningarna: spärra `System.Reflection` som namnrymd, `System.Console` och drivrutinens IO-klasser (hellre en tillåtelselista för `JitRealm.*`), och gör klasser som bara drivrutinen använder `internal` där det går.
- **Alternativ B (om fientlig världskod ska tålas):** Flytta gränssnitten till en egen assembly som är den enda värdreferensen, byt spärrlistan mot en tillåtelselista, och kör världskod i en separat process med begränsade OS-rättigheter. En spärrlista i samma process kan inte göras tät.

**Steg oavsett alternativ**
1. Lägg in fallen i tabellen som tester i `ForbiddenSymbolValidatorTests` (nekade eller uttryckligen accepterade).
2. Rätta XML-dokumentationen i `ISandboxedWorldAccess.cs`.
3. Kontrollera att `World/std` och allt i `World/` fortfarande kompilerar (`RealWorldCompileTests`).

**Filer:** `Mud/Security/SafeReferences.cs`, `Mud/Security/SecurityPolicy.cs`, `Mud/Security/ForbiddenSymbolValidator.cs`, `Mud/Security/ISandboxedWorldAccess.cs`, `Mud/WorldCompiler.cs`, `SECURITY.md`, `CLAUDE.md`.
**Acceptans:** Dokumentationen säger vad världskod faktiskt kan göra; testerna visar var gränsen går.

---

### S6 — Tidsgränser och karantän för världskod (P2)

**Problem**
`safeInvoker.TryInvokeWithTimeout` använder `Task.Run(action)` + `task.Wait(timeout)`. En hängande hook/heartbeat fortsätter på en bakgrundstråd även efter timeout; upprepade anrop kan läcka trådar och CPU. Den kvarlevande tråden kör dessutom samtidigt som spelloopen, trots att världens register saknar lås.

Tidsgränsen täcker heller inte allt: `OnLoad` (`ObjectManager.cs`), rumshändelser (`RoomEvents.cs`), `OnEnter` i `summon` och vanliga kommandon anropas utan den. `LocalCommandDispatcher` väntar med `Task.WhenAny`, vilket inte avbryter en synkron loop. En oändlig loop där stoppar hela servern.

**Steg**
1. Behåll timeouten men räkna timeouts per objekt/hook-typ.
2. Efter ett litet antal timeouts (förslag: 3) logga Error, stäng av hooken/heartbeat för objektet och markera det som karantänsatt (eller kräv wizard-åtgärd).
3. Exponera informationen i diagnostik (perf/status) och loggen med objekt-id.
4. Långsiktigt: överväg separat process/worker eller kooperativ `CancellationToken` i `IMudContext` (kräver anpassning av världskod).
4b. Lista vilka anropsvägar som går utan tidsgräns och antingen skydda dem eller dokumentera dem.
5. Testa med en hook som sover/loopar och verifiera timeout + karantän utan att testsviten hänger.

**Filer:** `Mud/Security/SafeInvoker.cs`, `Mud/CommandLoop.cs`, `Mud/Network/GameServer.cs`, eventuell metadata i `WorldState`.
**Acceptans:** En trasig hook kan inte oändligt skapa nya bakgrundstrådar; servern fortsätter och rapporterar problemet.

---

### S7 — `async void`, fire-and-forget och backpressure (P2)

**Problem**
- `OnClientConnected` och `OnSshLogin` är `async void` (`GameServer.Login.cs:33`, `:76`).
- `DeliverMessageImmediately` och `BroadcastToRoom` använder `_ = session.WriteLineAsync(...)` utan att vänta eller hantera fel.
- En klient som slutar läsa kan få väntande skrivningar att ackumuleras (minnestillväxt), och exceptions kan bli oobserverade.

**Steg**
1. Ersätt `async void` med en gemensam `SafeFireAndForget(Func<Task>, context)` som loggar fel, eller behåll men säkerställ att hela kroppen är i try/catch (det finns redan delvis).
2. Inför en begränsad utgående kö per session (t.ex. `Channel<string>` eller queue + skrivloop). `WriteLineAsync` lägger meddelandet i kön; en bakgrundsloop skriver. Vid full kö: stäng/koppla från den långsamma klienten med logg (eller droppa äldsta enligt beslut).
3. Säkerställ att `Dispose`/`CloseAsync` avslutar skrivloopen och frigör resurser.
4. Tester med en långsam/fake-ström som fyller kön och verifierar att klienten kopplas från och att undantag loggas.

**Filer:** `Mud/Network/GameServer.cs`, `Mud/Network/GameServer.Login.cs`, `Mud/Network/TelnetSession.cs`, eventuell ny hjälpklass för utgående kö.
**Acceptans:** Inga oobserverade task-exceptions; minnet växer inte obegränsat för en icke-läsande klient.

---

### S8 — Dubbelinloggning (`_loggedInPlayers`) (P2)

**Problem**
`_loggedInPlayers` är en `HashSet<string>` och används med `Contains`/`Add` över `await`-gränser. Två samtidiga inloggningar med samma namn kan båda passera. Felet är inte trådarna (inloggningen körs på spelloopen) utan att andra inloggningar hinner köra mellan `Contains` och `Add`.

**Steg**
1. Använd `ConcurrentDictionary<string, TelnetSession>` eller ett lås kring hela login-reservationen.
2. Reservera namnet atomiskt (`TryAdd`) innan kontoläsning/`SetupPlayerInWorldAsync`, och släpp vid fel eller logout.
3. Tester med samtidiga inloggningar med samma namn.

**Filer:** `Mud/Network/GameServer.cs`, `Mud/Network/GameServer.Players.cs`, `Mud/Network/GameServer.Login.cs`.
**Acceptans:** Två samtidiga inloggningar med samma namn ger en aktiv session; inga undantag.

---

### S9 — SSH public-key för bannad användare (P2)

**Problem**
`SshListener` sätter `e.Result = keyResult == LoginResult.Success`, så `Banned` blir samma som misslyckad autentisering och orsaken försvinner från loggen.

**Steg**
1. Mappa resultatet tydligt; logga `Banned` och avvisa.
2. Säkerställ att svaret till klienten inte läcker mer än nödvändigt.
3. Test i `SshListenerTests`.

**Filer:** `Mud/Network/Ssh/SshListener.cs`.
**Acceptans:** Bannad nyckel får inte tillträde och loggen visar orsaken.

---

### S10 — `IsWizard` och lokal förtroendegräns (P3)

**Problem**
`IsWizard` är en bool i `players/<första>/<namn>/<namn>.json`. Den som kan skriva filen kan göra sig till wizard. Inget spelkommando sätter `IsWizard = true`; console-läget är wizard av design.

**Steg**
1. Dokumentera i `SECURITY.md` att kontofilerna är en lokal förtroendegräns.
2. Säkerställ filrättigheter på `players/` (endast serveranvändaren).
3. Överväg en signerad admin-lista i konfigurationen eller audit-logg för wizard-kommandon.
4. Testa att `CreateAccountAsync` alltid sätter `IsWizard = false`.

**Filer:** `Mud/Players/PlayerAccountData.cs`, `Mud/Players/PlayerAccountService.cs`, `Mud/Network/GameServer.Players.cs`, `SECURITY.md`.
**Acceptans:** Gränsen är dokumenterad och det finns inga nya vägar till wizard via spelet.

---

### S11 — Debug-logg och känslig data (P3)

**Problem**
`llm_debug.log` kan innehålla prompts och spelartext när `DebugEnabled` är på. `DebugVerbose` kan öka mängden.

**Steg**
1. Verifiera att `Llm.DebugEnabled` är `false` i standardkonfigurationen och dokumentera vad som loggas när det slås på.
2. Överväg rödaktion av hemligheter och begränsade filrättigheter för loggfilen.
3. Säkerställ att API-nycklar aldrig hamnar i loggen (kontrollera `OllamaLlmService` och `LlmDebugLogger`).

**Filer:** `Mud/AI/LlmDebugLogger.cs`, `Mud/AI/OllamaLlmService.cs`, `appsettings.json`, `SECURITY.md`.
**Acceptans:** Debug är av som standard; dokumenterat vad som loggas.

---

### S12 — PostgreSQL SSL fail-closed för fjärr-DB (P3)

**Problem**
`NpcMemorySystem` varnar om fjärrdatabasen saknar `VerifyFull` men fortsätter; Npgsql kan falla tillbaka på en mindre säker anslutning.

**Steg**
1. Om databasvärden inte är loopback och `JITREALM_PG_SSLMODE` inte är `VerifyFull`: vägra start med tydligt fel (eller kräv en explicit `AllowInsecureRemote=true`).
2. Tester för connection string-validering och varning.
3. Uppdatera `SECURITY.md` och `docs/PGVECTOR_WINDOWS.md` vid behov.

**Filer:** `Mud/AI/NpcMemorySystem.cs`, `Mud/Configuration/MemorySettings.cs`.
**Acceptans:** En fjärranslutning utan verifiering sker inte av misstag.

---

### S13 — WizardFilesystem: stärk prefixkontrollen (P3, försvarsdjup)

**Problem**
`ResolvePath` jämför `fullPath.StartsWith(worldRoot, StringComparison.OrdinalIgnoreCase)` (`Mud/Commands/Wizard/WizardFilesystem.cs:94`) utan avslutande katalogseparator. En sökväg till en syskonkatalog vars namn börjar med `worldRoot` (t.ex. `World2`) kan i teorin passera om en rooted del kan konstrueras. Wizards är betrodda, men kontrollen bör vara exakt.

**Steg**
1. Använd `Path.GetRelativePath(worldRoot, fullPath)` och avvisa om resultatet börjar med `..` eller är absolut; eller jämför mot `Path.TrimEndingDirectorySeparator(worldRoot) + Path.DirectorySeparatorChar`.
2. Tester för `..`, absoluta sökvägar och syskonprefix (Windows och Unix).

**Filer:** `Mud/Commands/Wizard/WizardFilesystem.cs`, tester.
**Acceptans:** Endast sökvägar under `World/` tillåts.

---

### S14 — Telnet klartextpolicy (P3)

**Problem**
Telnet är okrypterat. Standard är loopback och varning vid `any`, men vid exponering kan lösenord färdas i klartext.

**Steg**
1. Behåll loopback som standard.
2. Överväg att kräva explicit `Server.AllowPlaintextRemote=true` (eller TLS-terminering via stunnel) för icke-loopback bindning.
3. Uppdatera `SECURITY.md` och startup-varningen; testa bindvalidering.

**Filer:** `Mud/Network/TelnetServer.cs`, `Mud/Configuration/DriverSettings.cs`, `SECURITY.md`.
**Acceptans:** Ingen oavsiktlig exponering av klartext.

---

### S15 — Konfigurations- och dokumentsynk (P3)

**Problem**
Vissa värden och beskrivningar har drivit isär (t.ex. `DriverSettings.ServerSettings.Version` = `"0.15"` medan `appsettings.json` anger 0.28; nya inställningar saknas i dokumentationen).

**Steg**
1. Synka standardvärden och beskriv nya säkerhetsinställningar i `appsettings.json`, `README.md`, `SECURITY.md` och `CLAUDE.md`.
2. Lägg till enkel validering av konfigurationen (negativa tal, portintervall, `MaxConnections`).

**Filer:** `Mud/Configuration/DriverSettings.cs`, `appsettings.json`, `README.md`, `SECURITY.md`, `CLAUDE.md`.
**Acceptans:** Dokumentationen matchar koden.

---

### S16 — LLM-NPC: promptinjektion och kommandomarkup (P1)

**Problem**
Spelares tal går in i NPC:ns prompt, och svaret tolkas för `[cmd:...]`, `[goal:...]`, `[plan:...]` och `[step:...]` (`NpcCommandExecutor.Response.cs`). En spelare kan be NPC:n upprepa en sådan markup, eller övertala den att ge bort saker, gå iväg, angripa eller sätta mål som sparas i databasen. Alla markupträffar i ett svar tas med, och förbudslistan för kommandon är en spärrlista.

**Steg**
1. Rensa `[cmd:`, `{cmd:`, `goal:`, `plan:` och `step:` ur spelartext innan den läggs i prompt, minne eller händelse.
2. Byt förbudslistan mot en tillåtelselista och begränsa antalet kommandon och mål per svar.
3. Gå igenom vad varje kommando kan kosta spelarna (`give`, `drop`, `attack`, lokala kommandon som `buy`) och verifiera att `CombatRules` gäller.
4. Tester med svar som innehåller ekad markup.

**Filer:** `Mud/AI/NpcCommandExecutor*.cs`, `World/std/living.events.cs`, `World/std/living.prompt.cs`.
**Acceptans:** Text som en spelare skrivit kan inte bli ett NPC-kommando genom att ekas.

---

### S17 — LLM: tak för anrop och information om molnmodell (P1)

**Problem**
Tal riktat till en NPC behandlas direkt och `SpeechCooldownSeconds` är 0 som standard. Det finns inget tak för samtidiga anrop eller anrop per spelare. Med en molnmodell (`deepseek-v4.1-flash:cloud` i `appsettings.json`) kan en spelare driva upp kostnad och kö. Spelarnas tal och namn lämnar dessutom maskinen till en extern tjänst.

**Steg**
1. Begränsa samtidiga anrop (t.ex. 2–4) och anrop per spelare och minut; släpp äldsta väntande vid full kö.
2. Informera spelarna vid inloggning eller i `help` att det de säger nära en NPC kan skickas till en extern modell.
3. Dokumentera i `SECURITY.md`.

**Filer:** `Mud/AI/OllamaLlmService.cs`, `World/std/living.events.cs`, `Mud/Configuration/DriverSettings.cs`, `SECURITY.md`.
**Acceptans:** En spelare som spammar tal ger ett begränsat antal anrop.

---

### S18 — Reserverade spelarnamn (P1)

**Problem**
`ValidatePlayerName` reserverar bara `new`. En spelare kan heta `Lily`, `Tom`, `Bertram` eller `Admin`. Egennamn visas utan artikel, så en spelare kan inte skiljas från NPC:n i rumstext och kan luras till andra spelare som personal.

**Steg**
1. Reservera NPC:ernas egennamn och alias samt ett konfigurerbart antal ord (`admin`, `wizard`, `system`, `server`).
2. Lista befintliga konton som krockar och besluta om dem (de ska kunna logga in).
3. Tester för reserverade namn via telnet och SSH.

**Filer:** `Mud/Players/PlayerAccountService.cs`, `Mud/Configuration/DriverSettings.cs`.
**Acceptans:** Nya konton kan inte ta ett NPC-namn eller ett personalord.

---

### S19 — Styrtecken i spelartext (P3)

**Problem**
`LineEditor` filtrerar tecken under 32 (även ESC) men släpper igenom C1-tecknen U+0080–U+009F, till exempel U+009B som en del terminaler tolkar som början på en ANSI-sekvens. Texten visas för andra spelare.

**Steg**
1. Avvisa `char.IsControl(ch)` för vanlig inmatning i `LineEditor`.
2. Kontrollera att text som inte kommer från radredigeraren (LLM-svar, sparad post och profil) rensas före utskrift.

**Filer:** `Mud/Network/LineEditor.cs`, `Mud/Text/MessageText.cs`.
**Acceptans:** En spelare eller modell kan inte skicka styrsekvenser till andras terminaler.

---

## 5. Teststrategi

**Nya enhets- och integrationstester**
- `PlayerAuthenticatorTests`/`LoginThrottleTests`: registrering 3/timme per adress på telnet och SSH, per-konto-throttle, per-adress-throttle, utgång, samtidighetsgräns.
- `TelnetConnectionTests`/`TelnetSessionTests`: anslutningstak, login-timeout, maxradlängd, rensning vid disconnect.
- `SshListenerTests`: bannad public key, MaxConnections, throttling.
- `LineEditorTests`: maxradlängd och styrtecken.
- NPC-kommandotester: ekad markup, tillåtelselista och tak per svar; tak för LLM-anrop.
- Namnregistrering: reserverade namn.
- `WizardFilesystemTests`: path traversal och syskonprefix.
- `ForbiddenSymbolValidatorTests`/`WorldCodeAccessTests`: blockerade namnrymder, eventuella borttagningar ur `SafeReferences`.
- `SafeInvokerTests`: timeout och karantän.
- `AccountTests`: `IsWizard` förblir `false` vid kontoskapande.

**Manuell verifiering**
- Kör servern på loopback, anslut med telnet och SSH, testa registrering, inloggning, timeout och tak.
- Kontrollera loggar för avvisade anslutningar och throttling (inga hemligheter).
- Kör hela testsviten: `dotnet test JitRealm.Tests`.
- Kontrollera att `World/std` och befintliga wizard-kommandon fungerar efter eventuella sandbox-/daemonändringar.

**Säkerhetsregressioner att kontrollera vid varje ändring**
- Inga hemligheter i git eller loggar.
- `IsWizard` kan inte sättas via klientinmatning.
- `ForbiddenSymbolValidator` blockerar fortfarande IO/Net/Process/Reflection/Thread/Unsafe.
- SQL är fortsatt parametriserad.

---

## 6. Ordning, uppskattning och stoppunkter

| Fas | Innehåll | Uppskattning | Stoppunkt |
|---|---|---|---|
| 0 | S1: rotera nyckel. S5: beslut A eller B och rätta `SECURITY.md` | 0,5 dag | Nyckel roterad; beslut dokumenterat |
| 1 | S2, S3, S4, S16, S17, S18 | 5–8 dagar | Tester gröna; manuell telnet-/SSH-test; inga regressioner i login |
| 2 | S5 (genomförande), S6–S9 | 4–7 dagar (mer med alternativ B) | Tester gröna; test av långsam klient och hängande hook |
| 3 | S10–S15, S19 | 2–3 dagar | Dokumentation uppdaterad; beslut dokumenterade |

**Rekommenderad ordning inom fas 1:** S3 → S2 → S18 → S4 → S16 → S17.
**Beroenden:** S2 och S4 påverkar båda loginflödet; gör dem tillsammans. S5 kräver ett beslut innan implementation påbörjas. S10 har liten effekt så länge världskod kan sätta `IsWizard` (S5).

---

## 7. Risker och rollback

| Risk | Åtgärd |
|---|---|
| För snäva tidsgränser/anslutningstak drabbar långsamma men legitima klienter | Gör värdena konfigurerbara med generösa standardvärden; logga avvisningar; mät före/efter. |
| Registreringsthrottle bakom stunnel slår mot alla (samma `127.0.0.1`) | Dokumentera; överväg per-konto-throttle (S4) och konfigurerbar "trusted proxy"-hantering eller PROXY-protokoll. |
| Backpressure-kö tappar meddelanden | Välj policy: koppla från långsam klient (rekommenderas) istället för att tyst droppa; logga. |
| Sandbox-ändringar bryter `World/std` | Behåll kompatibilitetsytor eller uppdatera `World/std` i samma ändring; kör `dotnet test` och `WorldReloadTests`. |
| PBKDF2-concurrency sänker inloggningstakten | Mät; välj rimlig semaphore-storlek; överväg asynkron verifiering istället för att sänka iterationer. |

Rollback sker enklast per fas via git; nya inställningar ska ha bakåtkompatibla standardvärden.

---

## 8. Öppna beslut

1. **S5, alternativ A eller B:** ska sandboxen vara en säkerhetsgräns mot fientlig världskod? Får någon annan än serverägaren bli wizard?
2. **Standardvärde för `Server.MaxConnections`:** `0` (obegränsat) eller ett fast tak (t.ex. 50)? Ska det finnas ett separat per-IP-tak?
3. **Klientadress bakom stunnel:** Ska servern stödja PROXY-protokoll/konfigurerad betrodd proxy, eller räcker per-konto-throttle?
4. **`System.Console` och `System.Linq.Expressions` i `SafeReferences`:** behövs de för världskod, eller kan de tas bort?
5. **Telnet på icke-loopback:** ska det kräva explicit opt-in eller TLS-terminering?
6. **Debug-logg:** ska `DebugVerbose` aldrig vara på i produktion, och ska loggen rödaktas? (`appsettings.json` har `DebugVerbose: true` men `DebugEnabled: false`.)
7. **Molnmodell:** är det acceptabelt att spelarnas tal skickas till en extern modell, och hur ska spelarna informeras?
8. **Reserverade namn:** vad händer med befintliga konton som redan krockar?

---

## 9. Definition av klar

- S1 är genomfört och verifierat: ny nyckel, gammal ogiltig, inga hemligheter i git/loggar.
- Fas 1 är klar: telnet har anslutningstak och login-timeout; all indata har längdgräns; NPC-kommandon och LLM-anrop har tak; reserverade namn nekas; registrering och inloggning är throttlade per adress och per konto; PBKDF2 belastar inte FxSsh-trådarna okontrollerat.
- Nya tester finns och hela testsviten är grön.
- `SECURITY.md`, `appsettings.json` och berörda delar av `CLAUDE.md`/`README.md` är uppdaterade.
- Besluten i avsnitt 8 är dokumenterade (även om vissa leder till "behåll nuvarande beteende").
- Inga oavsiktliga ändringar i spelbeteendet; wizard- och världsbygge fungerar som tidigare.

---

## 10. Referenser

- `Mud/Security/SandboxedWorldAccess.cs`, `Mud/Security/ISandboxedWorldAccess.cs`, `Mud/Security/ReadOnlyStateStore.cs`
- `Mud/Security/SecurityPolicy.cs`, `Mud/Security/ForbiddenSymbolValidator.cs`, `Mud/Security/SafeReferences.cs`, `Mud/Security/SafeInvoker.cs`
- `Mud/Network/TelnetServer.cs`, `Mud/Network/TelnetSession.cs`, `Mud/Network/GameServer.cs`, `Mud/Network/GameServer.Login.cs`, `Mud/Network/GameServer.Players.cs`
- `Mud/Network/Ssh/SshListener.cs`
- `Mud/Players/PlayerAuthenticator.cs`, `Mud/Players/LoginThrottle.cs`, `Mud/Players/PlayerAccountService.cs`, `Mud/Players/SshPublicKey.cs`
- `Mud/Configuration/DriverSettings.cs`, `Mud/Configuration/MemorySettings.cs`, `appsettings.json`
- `Mud/AI/NpcMemorySystem.cs`, `Mud/AI/LlmDebugLogger.cs`, `Mud/AI/OllamaLlmService.cs`
- `Mud/Commands/Wizard/WizardFilesystem.cs`
- `SECURITY.md`, `.gitignore`, `README.md`, `CLAUDE.md`

---

## 11. Vad revisionen kontrollerade

**Kontrollerat mot koden:** telnet- och SSH-anslutning och inloggning, indatahantering, throttling, sandboxens referenser och validering (med testkompilering), var `SafeInvoker` används, NPC-kommandotolkningen, `.env` i `.gitignore` och historik, NuGet-paketen (`dotnet list package --vulnerable`, inga träffar).

**Inte kontrollerat:** innehållet i `.env`, FxSsh-bibliotekets inre, wizard-kommandon som skriver filer (utöver sökvägstolkningen), sparfilens inläsning, `tools/llmbot`, och inget har provats mot en körande server. Radnummer i planen kommer från den första granskningen och har bara delvis kontrollerats.

---

## 12. Genomfört

| ID | Gjort | Avvikelser från planen |
|---|---|---|
| S1 | Den gamla OpenAI-nyckeln är återkallad (bekräftat av ägaren 2026-12-17) | Ingen ny nyckel skapad (JitRealm använder bara Ollama). Ingen skanning med gitleaks/trufflehog. |
| S2 | `MaxConnections` (100) gäller telnet, `LoginTimeoutSeconds` (120) även SSH-registrering, raden högst 4096 tecken, högst 100 väntande rader, ett block läses per anrop | Ingen separat kommandobudget (loopen tar redan högst en rad per session och varv). Ingen idle-timeout. Radlängden är en konstant. |
| S3 | Samma registreringsgräns för telnet och SSH, kontrollerad även strax före kontot skapas | Inget totalt tak för nya konton. |
| S4 | Kontospärr (10 fel/15 min ger 5 min), PBKDF2 på trådpoolen med begränsat antal samtidiga | SSH väntar fortfarande synkront på FxSsh-tråden. `password` håller kvar spelloopens varv medan det hashar. |
| S5 | Alternativ A (beslutat 2026-12-16): `SECURITY.md` och `CLAUDE.md` säger att den som skriver i `World/` har serverns rättigheter. `System.Reflection` och `Console` spärrade; drivrutinsklasser enligt tillåtelselista | Klasserna har inte gjorts `internal` (listan täcker det). `Task.Run`, levande objekt och daemons är accepterade. |
| S8 | Namnet reserveras före första `await`, både vid inloggning och registrering | |
| S6 | Efter tre tidsgränser körs hooken inte förrän världskod laddas om; en hängande körning startas inte dubbelt; `perf` visar dem | Anrop utan tidsgräns (`OnLoad`, rumshändelser, kommandon) är bara dokumenterade i `SECURITY.md`. Tidsgränserna körs fortfarande på trådpoolen. |
| S7 | Telnet: klienten kopplas från när mer än 1 MiB väntar (SSH hade redan en begränsad kö); oobserverade task-undantag loggas | `async void`-metoderna har kvar sina try/catch. |
| S9 | Nekad nyckel för bannat konto loggas med orsaken | Kontot nekades redan (testet `ABannedPlayerCannotLogInWithAKey` fanns); bara loggraden saknades. |
| S10 | Gränsen dokumenterad i `SECURITY.md`; test att nya konton inte blir wizard | Ingen admin-lista, audit-logg eller ändring av filrättigheter. |
| S11 | `DebugVerbose` av i `appsettings.json`; `SECURITY.md` säger vad loggen innehåller | Ingen rödaktion eller ändring av loggfilens rättigheter. |
| S12 | Utan `VerifyFull` mot en annan maskin startar minnessystemet inte (`Memory.AllowUnverifiedRemote` undantar) | Servern startar ändå, utan NPC-minne. |
| S14 | Telnet mot andra maskiner kräver `Server.AllowPlaintextRemote=true` (beslutat 2026-12-17) | SSH berörs inte. |
| S15 | Version 0.28 som standard, portar och negativa gränser kontrolleras vid start, `README.md` och `SECURITY.md` uppdaterade | |
| S13 | Prefixkontrollen kräver katalogavgränsare | Hålet gick att nå på Windows med bakåtsnedstreck (`..\\World2`). |
| S19 | Styrtecken stoppas i inmatningen och rensas ur meddelanden som visas för andra (även NPC:ers) | Post och profil rensas inte vid utskrift; de matas in via radredigeraren. |
| S16 | `cmd:`, `goal:`, `plan:` och `step:` bryts upp i händelser, senaste händelser och minnen; högst två kommandon per svar | Förbudslistan finns kvar: `DispatchAsync` är redan en tillåtelselista (okända ord går bara till rummets lokala kommandon). Mål var redan begränsade till ett per svar. En NPC kan fortfarande övertalas att själv skriva ett kommando. |
| S17 | 3 samtidiga anrop, 8 i kö (äldsta släpps), 12 svar per spelare och minut, information i `guide` och `help social` | Ingen information vid varje inloggning. Gränserna har inte provats mot en riktig modell. |
| S18 | `Server.ReservedNames` vid nya konton; inloggning påverkas inte | Inga befintliga konton krockar. |
