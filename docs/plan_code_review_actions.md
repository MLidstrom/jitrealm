# Åtgärdsplan – kodgranskning JitRealm

**Skapad:** 2026-12-08
**Uppdaterad:** 2026-12-09 (1.1: raden borttagen ur `.env`)
**Baseras på:** kodgranskning av `Mud/` (169 filer, ~23 200 rader exkl. tomrader) och `World/`
**Utgångsläge:** `dotnet build` OK (0 varningar, 0 fel), 3/3 tester passerar

Syftet med planen är att åtgärda fynden från granskningen i prioriterad ordning.
Faserna är ordnade så att säkerhetsrisker tas först och strukturella förbättringar
därefter. Varje punkt har en definition av klart (DoD).

---

## Fas 1 – Säkerhet (hög prioritet)

### 1.1 Rotera API-nyckel och säkra hemligheter
- **Status 2026-12-09:** Klar. Appen använder inte längre `OPENAI_API_KEY` (LLM går via
  Ollama), raden är borttagen ur `.env` och användaren har spärrat den gamla nyckeln hos
  OpenAI. Någon ny nyckel behövs inte.
- **Problem:** `.env` innehåller en levande OpenAI-nyckel (`sk-proj-…`) och
  Postgres-uppgifter i klartext. Filen är gitignorerad (`.gitignore:572`) men
  nyckeln har legat oskyddad på disk.
- **Åtgärd:**
  1. Rotera/spärra den befintliga OpenAI-nyckeln hos leverantören.
  2. Bekräfta att inga hemligheter finns i spårade filer eller i historiken:
     `git grep -nE "sk-[A-Za-z0-9_-]{20,}"` och
     `git log --all --oneline -G"sk-proj-[A-Za-z0-9_-]{20,}"`.
     Kontrollerat 2026-12-08: inga träffar, och `.env` har aldrig committats.
  3. Komplettera `SECURITY.md` (finns redan) med att hemligheter endast får
     ligga i `.env`/miljövariabler och aldrig committas.
- **Filer:** `.env` (lokal), `SECURITY.md`
- **DoD:** Ny nyckel aktiv, gammal spärrad, inga hemligheter i HEAD eller
  historik, rutin dokumenterad.

### 1.2 Byt lösenordshashning till PBKDF2/Argon2
- **Status 2026-12-08:** Klar (PBKDF2-SHA256, 600 000 iterationer, migrering vid inloggning).
- **Problem:** `HashPassword` (`Mud/Players/PlayerAccountService.cs:238`) använder
  saltad SHA-256 i en runda – snabb och GPU-knäckbar. Verifieringen
  (rad 151) jämför dessutom hasharna med `==`.
- **Åtgärd:**
  1. Inför `Rfc2898DeriveBytes` (PBKDF2-SHA256) med ≥ 210 000 iterationer,
     eller Argon2id om beroende tillåts.
  2. Lagra algoritm + iterationer + salt + hash (versionerat format) så att
     framtida uppgraderingar kan migrera gamla konton vid inloggning.
  3. Behåll 16-byte `RandomNumberGenerator`-salt (redan korrekt).
  4. Jämför med `CryptographicOperations.FixedTimeEquals`.
- **Filer:** `Mud/Players/PlayerAccountService.cs`, `Mud/Players/PlayerAccountData.cs`
- **DoD:** Nya lösenord hashade med PBKDF2/Argon2; inloggning migrerar äldre
  hash transparent; enhetstest för hash/verifiera + migrering.

### 1.3 Koppla `SecurityPolicy` till konfigurationen
- **Status 2026-12-08:** Klar. Config sattes till de värden som redan gällde (5 s, 10 s, 5 s);
  policyn sätts via `SafeInvoker.Policy` vid start.
- **Problem:** `Security.HookTimeoutMs`, `CallOutTimeoutMs` och
  `HeartbeatTimeoutMs` i `appsettings.json` används inte. `SafeInvoker` och
  `LocalCommandDispatcher` läser hårdkodade värden från
  `SecurityPolicy.Default`:

  | Timeout | I config | Gäller i dag |
  |---------|----------|--------------|
  | Hook | 5 s | 5 s |
  | Callout | 5 s | 10 s |
  | Heartbeat | 1 s | 5 s |

- **Åtgärd:**
  1. Bestäm vilka värden som är rätt. När config börjar gälla skärps heartbeat
     från 5 s till 1 s och callout från 10 s till 5 s.
  2. Skapa `SecurityPolicy` från `DriverSettings.Security` vid start.
  3. Skicka in policyn till `SafeInvoker` (statisk klass som anropas från
     `CommandLoop`, `GameServer`, `GoCommand`, `GotoCommand` och `PerfHarness`)
     och till `LocalCommandDispatcher` (skapas i `CommandLoop`, `GameServer`
     och `HelpCommand`).
  4. Synka standardvärden mellan config och kod.
- **Filer:** `Mud/Security/SecurityPolicy.cs`, `Mud/Security/SafeInvoker.cs`,
  `Mud/LocalCommandDispatcher.cs`, ovanstående anropare, `Program.cs`,
  `appsettings.json`
- **DoD:** Ändrade timeout-värden i config slår igenom vid körning; test som
  verifierar att konfigurerad timeout används.

### 1.4 Tydliggör sandboxens skrivrättigheter
- **Status 2026-12-09:** Klar enligt (b) i minimal form. `GetStateStore` ger en
  `IReadOnlyStateStore` (omslag som inte går att kasta tillbaka till `IStateStore`). Smedjan och
  tavernan använder `GetCopperValue`/`AddCoinsAsync`/`DeductCoinsAsync` i stället för egen
  myntkod (som dessutom tappade mynt när spelaren saknade hög), och brunnen fyller hinken via
  nya `IFillable`. `GetObject<T>` ger fortfarande levande instanser; ingen världskod ändrar
  genom den, och `SECURITY.md` säger att sandlådan inte är en säkerhetsgräns. Tester i
  `WorldCodeAccessTests`.
- **Problem:** `ISandboxedWorldAccess.GetStateStore` returnerar läs-/skrivbar
  `IStateStore`, och `GetObject<T>` ger levande muterbar instans – motsäger
  dokumentationen om "read-only world queries".
- **Åtgärd:** `CLAUDE.md` och `SECURITY.md` säger båda att världskod är
  obetrodd. Antingen (a) ändra det beslutet och dokumentera världskod som
  betrodd, eller (b) ge skrivskyddad åtkomst: en `IReadOnlyStateStore` och
  ingen muterbar instans från `GetObject<T>`.
  Rekommendation: (b) om servern ska köra kod från andra än ägaren, annars (a).
  Kontrollera först vilken världskod som i dag skriver via dessa anrop.
- **Filer:** `Mud/Security/SandboxedWorldAccess.cs`,
  `Mud/Security/ISandboxedWorldAccess.cs`, `SECURITY.md`, `CLAUDE.md`
- **DoD:** Dokumentation och verklighet överensstämmer; beslut noterat.

---

## Fas 2 – Struktur och underhållbarhet (medel)

Beskrivningarna under varje punkt gäller läget före åtgärd (radnummer och storlekar).

### 2.1 Bryt upp gudklasser
- **Status 2026-12-08:** Klar. Båda klasserna är delade i `partial`-filer (5 för
  `NpcCommandExecutor`, 6 för `LivingBase`); längsta filen är 493 rader och längsta
  metoden 74. Ingen separat strategiklass per verb infördes. Utdata för systemprompt
  och LLM-svar var identisk före och efter. Målförföljelse, vandring och mål-/planmarkup
  granskades rad för rad och fick tester i Fas 4.
- **`Mud/AI/NpcCommandExecutor.cs` (1 963 rader):** separera
  - markup-parsning (`[cmd:]`, `[goal:]`, `[plan:]`, `[step:]`),
  - en `ICommand`-liknande `Execute<Verb>`-strategi per verb,
  - mål- och planhantering.
  Målsättning: ingen metod > ~80 rader, ingen fil > ~600 rader.
- **`World/std/living.cs` (1 895 rader):** bryt upp
  `ProcessAutonomousGoalThink` (rad 692–1007, ~316 rader) i
  `DeriveGoalFromNeeds`, `EvaluatePlanSteps`, `ExecutePathing`,
  `CallLlmIfNeeded`. Filen byggs in i drivern, så den kan delas med
  `partial class`.
- **Utanför denna punkt:** även `GameServer.cs` (1 142), `MudContext.cs` (993),
  `CommandLoop.cs` (805), `TelnetSession.cs` (734), `TextEditor.cs` (639) och
  `ObjectManager.cs` (634) är över 600 rader.
- **DoD:** Uppdelade i fokuserade filer/klasser, beteende oförändrat
  (verifieras med tester från Fas 4).

### 2.2 Extrahera duplicerad målsökning (DRY)
- **Status 2026-12-08:** Klar. `Mud/LivingFinder.cs` används av alla kommandon ovan.
- **Problem:** `FindLivingInRoom` finns i `GiveCommand.cs:131`,
  `HealCommand.cs:90`, `ZapCommand.cs:86`, `NpcCommandExecutor.cs:1463`;
  liknande sökningar i `GotoCommand`/`SummonCommand`
  (`FindLivingByNameOrAlias`, hela världen), `MoveCommand`
  (`FindLivingOrContainerInRoom`) och `ForceCommand` (`FindNpc`).
- **Åtgärd:** Flytta till en delad hjälpare, t.ex.
  `CommandContext.FindLivingInRoom(name, roomId, excludeId)` med stöd för
  namn, alias och `session:`-id.
- **Filer:** `Mud/Commands/CommandContext.cs` + ovanstående kommandon.
- **DoD:** En implementation, alla anropare använder den, tester för
  namn/alias/exkludering.

### 2.3 Inför strukturerad loggning (`ILogger`)
- **Status 2026-12-08:** Klar (`Mud/Diagnostics/Log.cs`, nivåer under `Logging` i
  `appsettings.json`). Spelarvänd konsolutskrift i `CommandLoop` och serverns
  startbanner är kvar.
- **Problem:** ~120 `Console.WriteLine` spridda över körtiden (bl.a.
  `CommandLoop.cs` 40, `GameServer.cs` 15, `WorldState.cs` 5); ingen
  loggningsabstraktion.
- **Åtgärd:**
  1. Lägg till paketen `Microsoft.Extensions.Logging` och en konsol-provider
     (i dag finns bara `Microsoft.Extensions.Configuration.*`).
  2. Ersätt `Console.WriteLine` i `Mud/` med `ILogger` på lämplig nivå
     (`Information`/`Warning`/`Error`). `Program.cs` får behålla konsolutskrift.
  3. Knyt loggnivåer till `appsettings.json`.
- **DoD:** Ingen loggning via `Console.WriteLine` i `Mud/`. Avsiktlig
  konsolutskrift får vara kvar (`ConsoleSession`, `PerfHarness`, `KbSeeder`);
  loggnivå konfigurerbar; fel loggas med kontext och undantag.

### 2.4 Åtgärda sync-over-async
- **Status 2026-12-08:** Klar för drivern och `World/std`. Kvar: `lily.cs`, som är en
  privat, ospårad fil och inte har ändrats.
- **Problem:** `…Async(...).GetAwaiter().GetResult()` i
  `Mud/MudContext.cs:165`, `NpcCommandExecutor.cs:1035` och `:1052`.
- **Åtgärd:**
  1. `NpcCommandExecutor`: `await` på `LoadAsync` i `ExecuteGoAsync`.
  2. `MudContext.Move` är synkron och ingår i API:t mot världskod. Att göra den
     async ändrar `IMudContext` och alla anropare; alternativet är att skjuta
     upp `DestructAsync` till spelloopen.
  3. Fånga och logga undantag i `async void`-metoderna: `living.cs` (rad 596,
     633, 692, 1008, 1527), `GameServer.cs:185` och
     `World/Rooms/Homes/m/mats/lily.cs` (rad 219, 288).
- **DoD:** Inga blockerande `.GetAwaiter().GetResult()`/`.Wait()` kvar i
  körtidsflödet, förutom `task.Wait(timeout)` i `SafeInvoker` som utgör själva
  timeouten; `async void`-metoderna loggar fel.

### 2.5 Begränsa statiska cachar
- **Status 2026-12-08:** Klar (`Mud/AI/NpcRecentActions.cs` på `WorldState`, med test).
- **Problem:** `_recentSpeech`/`_recentEmotes` (`NpcCommandExecutor.cs:25`
  och `:31`) är `static Dictionary`. Listan per NPC är begränsad och rensas,
  men NPC-id-nycklarna tas aldrig bort, så tillväxten följer antalet skapade
  NPC-instanser. Liten läcka; det större problemet är att statisk muterbar
  state försvårar testning.
- **Åtgärd:** Flytta till instansmedlemmar på `WorldState` och ta bort NPC:ns
  poster när instansen förstörs.
- **DoD:** Poster försvinner med sin NPC; state kan nollställas mellan tester.

---

## Fas 3 – Konfiguration och dokumentation (låg)

### 3.1 Synka dokumentation och konfiguration
- **Status 2026-12-08:** Klar. `CLAUDE.md` rättad (lokalt) och defaultporten borttagen
  ur `TelnetServer`. Timeouterna i `CLAUDE.md` stämmer efter 1.3.
- Rätta `CLAUDE.md`: `saves/world.json` → `save/world.json`. Timeouterna där
  (hook 5 s, callout 10 s) stämmer i dag men ska uppdateras efter 1.3.
  `CLAUDE.md` är gitignorerad, så ändringen blir bara lokal.
- Standardvärdena för port och Ollama-URL ligger redan i `DriverSettings`.
  Kvar är defaultparametern i `TelnetServer.cs:19` (`4000`).
- **Filer:** `CLAUDE.md`, `Mud/Network/TelnetServer.cs`
- **DoD:** Dokumentation matchar körtidsbeteende.

### 3.2 Mindre städ
- **Status 2026-12-08:** Klar. Flaggor utan värde och ogiltig port ger en varning.
  `link --hidden` är implementerad. TODO:n i `weapon.cs` är ersatt med en beskrivning:
  tvåhandsvapen reserverar fortfarande inte vänsterhanden (öppen begränsning, ingen
  världskod använder `TwoHandedWeaponBase` i dag).
- `Program.cs`: en flagga utan värde sist på raden (t.ex. `--port`) ignoreras
  tyst. Skriv ut en varning.
- Hantera/avsluta de 2 TODO:na (`LinkCommand.cs:121`, `World/std/weapon.cs:80`)
  eller koppla dem till ärendenummer.

---

## Fas 4 – Testtäckning (hög prioritet, löpande)

- **Status 2026-12-08:** Testerna i punkt 1–5 är skrivna, liksom tester för mål-/planmarkup,
  målförföljelse och vandring (166 tester, 21,7 % radtäckning). CI finns i
  `.github/workflows/ci.yml` (Linux och Windows). Första körningen 2026-12-08 gick igenom.

- **Problem:** Endast 3 tester för ~23 200 LOC.
- **Åtgärd – lägg till enhetstester för:**
  1. Stegutvärderarna i `GoalEvaluator.cs` (Complete/Blocked/InProgress/NotApplicable).
  2. `ForbiddenSymbolValidator` (blockerade namespaces/typer, tillåtna fall).
  3. `CoinHelper` och `StackHelper` (parsning, merge, split, material).
  4. Kommandoparsning (`give`, `drop N`, `exchange`, riktningar).
  5. `PlayerAccountService` (registrering, hash/verifiera, migrering från 1.2).
- **DoD:** Kärnlogik har täckning; `dotnet test JitRealm.Tests` är grönt;
  täckning mäts (t.ex. med `coverlet.collector`) och ökar. CI saknas i dag
  (ingen `.github/workflows`) och behöver sättas upp.

---

## Fas 5 – Rester efter granskningen

- **Status 2026-12-09:** Servern lyssnar som standard bara på `127.0.0.1`
  (`Server.BindAddress`, `--bind`/`-b`; `any` öppnar alla gränssnitt och ger en varning).
  Lösenord byts med `dotnet run -- --set-password <spelare>` (läses utan eko; kräver att servern är
  stoppad). Kvar: `Llm.TimeoutMs` utan effekt, sparfilen under `bin/`, tvåhandsvapen,
  blockerande anrop i `lily.cs`.

---

## Ordning och beroenden

1. **Fas 1** först (säkerhet): 1.1 → 1.2 → 1.3 → 1.4
2. **Fas 4** parallellt från start (tester skyddar refaktoreringen i Fas 2)
3. **Fas 2** därefter: 2.4/2.5 (små, låg risk) → 2.2 → 2.3 → 2.1 (störst)
4. **Fas 3** löpande när närliggande filer ändå rörs

## Acceptanskriterier för hela planen
- Inga hemligheter i spårade filer; API-nyckel roterad.
- Lösenord lagras med PBKDF2/Argon2.
- `SecurityPolicy` styrs av konfiguration.
- `NpcCommandExecutor` och `living.cs` uppdelade: ingen fil > ~600 rader,
  ingen metod > ~80 rader.
- Ingen duplicerad `FindLivingInRoom`.
- `ILogger` i `Mud/`, inga blockerande async-anrop i körtidsflödet.
- Testsvit som täcker kärnlogik, grön i CI.
