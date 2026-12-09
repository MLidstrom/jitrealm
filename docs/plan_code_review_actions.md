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
- **Status 2026-12-08:** Klar för drivern och `World/std`. `lily.cs` klar 2026-12-09, se Fas 5.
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
  tvåhandsvapen reserverade inte vänsterhanden. Åtgärdat 2026-12-09, se Fas 5.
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
  stoppad). Inget kvar i listan.
  Tvåhandsvapen åtgärdat 2026-12-09: `TwoHandedWeaponBase` implementerar nya `ITwoHanded`; regeln ligger i
  `EquipmentRules.Check` och används av `equip` (spelare), NPC-kommandot `equip` och återställning vid
  inloggning. Att ta på ett tvåhandsvapen tar först av en sak i vänsterhanden (den ligger kvar i
  inventariet); en vänsterhandssak går inte att ta på så länge ett tvåhandsvapen hålls ("You are holding X
  in both hands."). 5 nya tester. Enhandsvapen och sköld fungerar som förut. Återställning av enkelspelarläget
  (`CommandLoop`) kontrollerar inte regeln.  `lily.cs` åtgärdad 2026-12-09: den hade inga blockerande anrop kvar, bara två `async void`-metoder utan
  skydd (`TryWhisperToPlayer` helt utan `try`, och reservutspelet i `TryAmbientEmoteAsync` utanför
  `try`), där ett undantag stoppar hela serverprocessen. Båda fångar nu och loggar via nya
  `LivingBase.LogNpcProblem` (världskod får inte använda `Microsoft.Extensions.Logging`; `std/` kompileras
  in i drivern). Filen är privat och ospårad; kompilering kontrollerad mot riktig `ObjectManager`.
  Sparfilen åtgärdad 2026-12-09: `save/` (världen och banlistan) låg under `bin/{config}/{framework}/` och
  försvann vid städning eller ramverksbyte (gamla sparfiler finns kvar under `bin/Debug/net8.0` och
  `net10.0`). Relativa sökvägar tas nu från arbetskatalogen, som `players/` (`DataPath.Resolve`), och
  `/save/` är gitignorerad. Provat: `save` skrev `save/world.json` i startkatalogen, inget under `bin/`.
  Flytta en gammal sparfil för hand till `./save/` om den ska behållas.
  `Llm.TimeoutMs` åtgärdat 2026-12-09: `HttpClient.Timeout` var max(TimeoutMs, StoryTimeoutMs), så NPC-svar
  väntade i praktiken lika länge som story (120 s). Nu har varje anrop sin egen gräns: NPC-svar och
  embeddings `TimeoutMs`, story `StoryTimeoutMs` (`OllamaLlmService`, 5 nya tester). Följd: ett NPC-svar
  som tar över 15 s ger nu inget svar i stället för att vänta.


### 5.1 Kryptera anslutningen (SSH)

**Problem.** Telnet går i klartext, även lösenord (inloggning, kontoskapande, `password`). Det är
acceptabelt bara medan servern lyssnar på `127.0.0.1`. Fjärrspelare (`--bind` annat än loopback)
kräver transportkryptering. Vägen är SSH (Steg 2), inte TLS runt telnet.

**Teknisk förutsättning (läst i koden 2026-12-09).** [TelnetSession.cs](../Mud/Network/TelnetSession.cs)
läser genom polling: `_client.Available` styr `PumpAvailableBytes`, `PumpAvailableChars` och
`HasPendingInput` och läser sedan synkront från `NetworkStream`. `SslStream` har inget
`Available`, så TLS direkt i sessionen kräver en ny läsmodell (bakgrundsläsare som fyller en
buffert). [TelnetServer.cs](../Mud/Network/TelnetServer.cs) skapar `TelnetSession(TcpClient, id)`
direkt och `GameServer` (1203 rader) tar emot färdiga sessioner via `OnClientConnected`.
Därför delas arbetet i två steg: ett billigt först, det riktiga därefter.

#### Steg 1 – Skydda och dokumentera (liten, gör först)
1. **Varning vid oskyddad fjärrlyssning.** `GameServer` skriver redan en varning när adressen inte
   är loopback. Skärp texten: "lösenord skickas i klartext, lägg TLS framför".
2. **README och SECURITY.md.** Avsnitt "Fjärrspelare": kör JitRealm på `127.0.0.1` och terminera
   TLS i en proxy (t.ex. stunnel eller HAProxy med `mode tcp`) som lyssnar på den publika
   adressen. Ta med en fungerande `stunnel.conf`-skiss. Telnet-sessionen ser då bara loopback.
3. **Klar när:** dokumentationen finns och varningen nämner klartext.
   **Status 2026-12-09:** gjort. Varningen kommer från `TelnetServer.PlaintextWarning` (testad),
   avsnittet "Remote players (TLS)" finns i SECURITY.md och länkas från README. `stunnel.conf`-skissen
   är inte körd mot servern (stunnel finns inte installerat här).

#### Steg 2 – SSH-server i drivern (beslutat 2026-12-09)

**Beslut.** Den grafiska klienten ska kräva kryptering, och SSH behövs även om telnet-protokollet
byts ut. Därför bygger vi en SSH-server i JitRealm i stället för TLS runt telnet. PuTTY (och
OpenSSH-klienten) fungerar då direkt, och klienten får samma krypterade kanal. Steg 1 ligger kvar
som skydd medan telnet finns.

**Principer.**
- SSH är *transporten*. Vad som går över kanalen (dagens textkonsol, senare ett strukturerat
  protokoll för klienten) är en separat fråga och ska inte bakas in i SSH-lagret.
- Ingen egen kryptokod. Vi använder ett granskat bibliotek och begränsar vad servern tillåter.
- Ett konto, en inloggning: SSH-användarnamnet är spelarnamnet och lösenordet kontrolleras mot
  `PlayerAccountService` (PBKDF2). Spelet frågar inte om lösenord en gång till.

**2.0 Förstudie – klar 2026-12-09.** Första bedömning: Microsoft.DevTunnels.Ssh (se nedan);
ersatt av FxSsh när kravet på PQC bekräftades. Båda har MIT-licens.

| | Microsoft.DevTunnels.Ssh | FxSsh |
|---|---|---|
| Ramverk | netstandard2.1 och net6–net10; fungerar på net10 | 1.5.0 bara net11.0; 1.4.0 net8.0 (fungerar på net10, utan ML-KEM i README) |
| Serverlösenord | ja, `SessionAuthenticating` | ja, `UserAuth` |
| Skal/PTY | inget inbyggt OS-skal; kanalförfrågningar hanteras av oss | startar OS-skal, SFTP, git, vidarebefordran (mer yta än vi vill ha) |
| PQC | ingen dokumenterad | `mlkem768x25519-sha256` (bara 1.5.0, net11) |
| Underhåll | Microsoft, uppdaterad för ca 3 månader sedan | aktiv, ny version för 12 dagar sedan |

**Uppdaterat beslut 2026-12-09: net11 och FxSsh.** Kravet är PQC (hybrid-ML-KEM) i SSH-lagret
eftersom den grafiska klienten ska kräva kryptering, och bara FxSsh 1.5.0 har
`mlkem768x25519-sha256`. Den kräver net11.0. Därför:
1. **2.0b Uppgradera till .NET 11** (före all SSH-kod): installera SDK 11.0.x (finns i winget som
   `Microsoft.DotNet.SDK.11`, stabil 11.0.101 sett 2026-12-09), byt `TargetFramework` i
   [JitRealm.csproj](../JitRealm.csproj) och testprojektet, `dotnet-version` i
   `.github/workflows/`, uppdatera paket som har net11-versioner, README, CONTRIBUTING och
   CLAUDE.md ("net10" nämns på flera ställen). Kör testsviten och CI på båda plattformarna.
   Samma arbetssätt som uppgraderingen till net10; en commit.
   **Status 2026-12-09:** gjort lokalt (SDK 11.0.101, `net11.0` i båda projekten, CI, README,
   CONTRIBUTING; bygget 0 fel/0 varningar; testsviten 226/226). `MLKem.IsSupported` är `True` på
   utvecklingsmaskinen (Windows). Kvar: CI på ubuntu och windows efter push. `Microsoft.Extensions.*`
   ligger kvar på 10.0.16 (fungerar på net11; byts när 11.x-versioner behövs).
   **PQC och SSH verifierade 2026-12-09 med en spik** (FxSsh 1.5.0 på net11, ECDSA-värdnyckel,
   loopback:2222, lösenord, bara `shell` godkänd): OpenSSH 10.6p2 och PuTTY/plink 0.83 förhandlade
   båda `mlkem768x25519-sha256` (hybrid ML-KEM-768 + X25519) med `aes128-gcm@openssh.com`.
   Lösenordsinloggning, PTY och shell fungerade; fel lösenord nekades; `exec` nekades ("exec request
   failed"). Windows egen OpenSSH 9.5 är för gammal för ML-KEM (använd `ssh` från Git eller en
   nyare version). Obesvarat än: Linux/CI (OpenSSL-version för `MLKem`), `none`-auth och övriga
   kanaltyper, samt vår egen klient.
2. **FxSsh 1.5.0** ersätter DevTunnels i 2.1–2.4. Spiken för DevTunnels ovan visar att
   PuTTY-flödet fungerar i princip; upprepa den mot FxSsh (`SshServer`, `UserAuth`,
   `PtyReceived`, `CommandOpened` med `ShellType == "shell"`) innan 2.1 börjar.
3. **Attackyta.** FxSsh levereras med SFTP, git, vidarebefordran och en OS-terminal. Anslut
   bara `UserAuth`, `PtyReceived`, `CommandOpened` (shell) och `WindowChange`; lämna
   `SubsystemRequested`, `TcpForwardRequest*`, `EnvReceived` och `exec` obesvarade (= nekade), och
   koppla aldrig `TerminalFactory`. Lägg tester som bevisar att de nekas (2.7). Stäng av
   `EnableNoneAuth`.
4. **PQC-krav att verifiera, inte anta:** .NET:s `MLKem` använder systemets kryptobibliotek
   (Linux: OpenSSL 3.5 eller senare). Kontrollera `MLKem.IsSupported` vid start och logga om
   hybridutbytet är tillgängligt; PQC-testerna hoppas över där det saknas (troligen ubuntu i CI).
   Visa den förhandlade KEX:en i en loggrad per anslutning. Påstå PQC i dokumentationen först när
   en riktig klient (OpenSSH 9.9, PuTTY om den stödjer det, och vår egen klient) har förhandlat den.

Spiken ligger i scratchpad och tas inte med i repot; den byggs om som riktig kod i 2.1–2.4.

**2.1 Transportabstraktion.** Inför `ISessionTransport` (läs byte-ström, skriv, `Available`,
stäng) med `TcpTransport` (dagens beteende, inklusive telnet-IAC) och `SshTransport` (en
SSH-kanal). `TelnetSession` heter då egentligen `TextSession`; byt namn först när det behövs.
Den pollande läsmodellen (`_client.Available`) ersätts av en buffert som transporten fyller.
Telnet-förhandlingen (IAC, eko) hör till `TcpTransport`; över SSH sköter PTY:n eko-läget och
servern ekar själv (som `EnableLineEditMode` redan gör).

**Status 2.1, 2026-12-09:** gjort för TCP. `ISessionTransport` (`IsConnected`, `Available`, `Stream`,
`SpeaksTelnet`) och `TcpTransport` finns; `TelnetSession` tar en transport (konstruktorn med
`TcpClient` finns kvar) och de två nästan identiska läsfunktionerna delar nu `ReadChunk`. Telnet-IAC
läses och skickas bara när `SpeaksTelnet` är sant. 15 nya tester i `TelnetSessionTests` (loopback-TCP
och en minnestransport utan telnet); smoke-test mot riktig server. Hittat och rättat: servern skickade
en UTF-8 BOM (EF BB BF) som första tre byte till varje telnet-klient (StreamWriter på en
nätverksström); den skickas inte längre. `SshTransport` skrivs i 2.4 när FxSsh-kanalen finns.
`TelnetSession` har inte döpts om till `TextSession` än.

**2.2 Värdnyckel.**
- Skapas vid första start och sparas utanför `World/` (t.ex. `Ssh.HostKeyPath`, standard
  `hostkeys/`, gitignorerad). Filrättigheter begränsas på Linux.
- Fingeravtryck (SHA256) skrivs ut vid start så att spelare kan verifiera första anslutningen.
- Algoritmer: de som biblioteket stöder, helst ECDSA/ed25519; RSA minst 3072 bitar om den behövs.

**Status 2.2, 2026-12-09:** gjort. `SshHostKey.LoadOrCreate` i `Mud/Network/Ssh/` skapar en
ECDSA P-256-nyckel (`ecdsa-sha2-nistp256`, samma PEM-format som FxSsh tog i spiken) vid första
användning, sparar den atomiskt (tempfil, sedan flytt) och kräver att filen alltid är läsbar: en trasig
eller annan-kurva-fil ersätts aldrig, felet beskriver det. På Linux skapas filen med rättighet 600;
på Windows ärver den mappens rättigheter (begränsa mappen vid drift). Fingeravtrycket
(`SHA256:...`) stämmer med `ssh-keygen -l` (testvektor i `SshHostKeyTests`, 7 tester). Inställning
`Ssh.HostKeyPath` (standard `hostkeys/ssh_host_ecdsa_key.pem`, mappen är gitignorerad). Kvar:
skriva ut fingeravtrycket vid start sker när SSH-servern startar (2.4). Ed25519 och RSA erbjuds
inte: FxSsh stöder dem inte som värdnyckel respektive behövs inte.

**2.3 Inloggning.**
- Lösenord mot `PlayerAccountService.VerifyPassword` (finns). Samma spärr mot gissning som
  telnet: max antal försök per anslutning, fördröjning efter fel, tidsgräns för hela inloggningen.
- Publik nyckel: spelaren registrerar en nyckel i spelet (`sshkey add <nyckel>`), lagras i
  kontots JSON. Behövs av den grafiska klienten; kan komma efter lösenord.
- Nya konton: avgörs här. Förslag: användarnamn `new` startar dagens registreringsdialog i
  sessionen, i stället för att tillåta okända namn i SSH-autentiseringen.
- Avstängda spelare (`ban`) nekas redan i autentiseringen.

**Status 2.3 (lösenord), 2026-12-09:** själva beslutet är gjort och delas med telnet; kopplingen
till SSH-servern görs i 2.4. `PlayerAuthenticator` (`Mud/Players/`) är den enda platsen som avgör om
namn och lösenord får logga in: först gränsen mot gissning, sedan uppgifterna, sedan bannlistan.
`LoginThrottle`: fem misslyckanden per adress inom tio minuter ger fem minuters spärr, även för rätt
lösenord; en lyckad inloggning nollställer. Okänt namn och fel lösenord ger samma svar
(`InvalidCredentials`), och en spärrad spelare får veta att den är bannad först när lösenordet är
rätt. `ISessionTransport` har fått `RemoteAddress`. **Hittat och rättat:** `ban` sparade bara
bannlistan, men ingen inloggning läste den, så en bannad spelare kunde logga in igen. Telnet-inloggningen
använder nu autentiseraren (bannad spelare nekas, spärr efter upprepade fel). 13 nya tester och en
live-körning (spärr efter sex misslyckanden, bannad spelare nekas). Kvar i 2.3: publik nyckel och
registrering av nya konton över SSH, samt att koppla `UserAuth` till autentiseraren (2.4).

**2.4 Vad servern tillåter.** Endast en `session`-kanal med PTY och `shell`. Neka `exec`,
subsystem (SFTP), `direct-tcpip`/`tcpip-forward`, agent- och X11-vidarebefordran och `env`.
`window-change` skickas vidare till radredigeraren. Begränsa antal samtidiga anslutningar
(`Ssh.MaxConnections`) och per IP.

**Status 2.4, 2026-12-09:** gjort och provat live (OpenSSH 10.6, PuTTY plink). `SshListener`
(`Mud/Network/Ssh/`) kör FxSsh 1.5.0: lösenordsinloggning mot `PlayerAuthenticator`, en `session`-kanal
(`MaximumChannels = 1`), bara `shell` godkänns. `SshTransport` är kanalen som byte-rör: indata
buffras för spelslingan, utdata köas och skickas av en bakgrundsuppgift så en långsam klient aldrig
blockerar spelslingan (full kö eller för mycket indata kopplar bort klienten). SSH-inloggningar lämnas
till spelslingan via en kö (`TakePendingLogins`), eftersom spelet inte får röras från SSH-trådarna;
`GameServer` går direkt in i världen (`CompleteLoginAsync`, delas med telnet). Fönsterstorlek och
`window-change` går till `TelnetSession.TerminalSize`. Provat: inloggning, `look`/`say`/`quit`;
`exec`, SFTP-delsystem och port-vidarebefordran nekas; tre fel lösenord kopplar bort; PuTTY loggar in
och förhandlar `mlkem768x25519-sha256`; serverloggen visar händelserna och fingeravtrycket skrivs ut
vid start. Inställningar finns under `Ssh.*` (`Enabled` är av som standard). Kvar: automatiska
tester (2.7), publik nyckel, dokumentation (2.8), och att välja strängare algoritmlista (2.9). OBS:
`UserAuth` blockerar en SSH-arbetstråd medan lösenordet hashas (inte spelslingan).

**2.5 Inställningar** i `ServerSettings` (eller ny `SshSettings`) och
[appsettings.json](../appsettings.json): `Ssh.Enabled` (false tills klar), `Ssh.Port` (2222),
`Ssh.BindAddress` (loopback som standard, samma varning som telnet vid annat), `Ssh.HostKeyPath`,
`Ssh.AllowPassword`, `Ssh.AllowPublicKey`, `Ssh.MaxAuthAttempts`, `Ssh.LoginTimeoutSeconds`.
Hemligheter (till exempel lösenord till en krypterad värdnyckel) via `.env`, aldrig i filen.

**2.6 Telnet.** Behåll telnet för lokalt bruk och utveckling. Lägg `Server.TelnetEnabled` (true)
så att en driftsatt server kan köra bara SSH. Varningen från Steg 1 gäller telnet.
**Status 2.6 (2026-12-09): klar.** `Server.TelnetEnabled` (standard true) i DriverSettings, appsettings.json och README. Med false startas ingen telnetlyssnare; om SSH också är av vägrar servern starta. Provat live: bara port 2222 lyssnade, loggen sa "Telnet is disabled". Ingen enhetstest (logiken ligger i GameServer.RunAsync).

**2.7 Tester** (xUnit; SSH.NET som *test*-beroende och klient):
- inloggning med rätt lösenord och kommandot `look` ger rumstext;
- fel lösenord nekas, och efter max försök stängs anslutningen;
- exec, SFTP och port-vidarebefordran nekas;
- `password`-kommandot och `quit` fungerar över SSH;
- `window-change` ändrar radbredden;
- avstängd spelare nekas;
- värdnyckeln är densamma efter omstart (samma fingeravtryck).
- Manuellt: PuTTY och `plink`/OpenSSH mot lokal server; anteckna versionerna här.
**Status 2.7 (2026-12-09): klar utom två punkter.** `JitRealm.Tests/SshListenerTests.cs` kör en riktig `SshListener` på loopback mot SSH.NET 2026.0.1 (17 testfall, hela sviten 281 gröna): inloggning och `look`, värdnyckelns fingeravtryck, avvisad värdnyckel, KEX (ML-KEM-hybrid när `MLKem.IsSupported`), fel lösenord/okänd spelare/`../`, avstängd spelare, spärr efter 5 fel, exec, SFTP och port-vidarebefordran nekas, bara ett skal, fönsterstorlek, klient som stänger, inloggningstimeout och MaxConnections. Exec-testet har en tidsgräns på 3 s: servern svarar inte på exec, så klienten väntar tills tiden går ut (inget körs). **Saknas:** `password`/`quit` över SSH (kräver GameServer-slingan) och samma fingeravtryck efter omstart (täcks av SshHostKeyTests, inte via lyssnaren).


**2.8 Dokumentation.** README (alternativ, PuTTY-guide: Connection type SSH, port 2222,
Terminal: "Implicit CR in every LF" av), SECURITY.md (värdnyckel, fingeravtryck, vad som är
avstängt), CLAUDE.md. Ta bort stunnel-skissen eller markera den som endast för telnet.
**Status 2.8 (2026-12-09): klar.** README (SSH-avsnitt, PuTTY/OpenSSH, PQC-verifiering), SECURITY.md (SSH först, stunnel markerad som endast telnet) och CLAUDE.md uppdaterade. Terminalinställningen "Implicit CR in every LF" nämns inte: servern skickar CRLF och den är inte provad.

**2.9 PQC.** Se 2.0b punkt 4. Verifiera med en riktig klient vilken KEX som valdes och skriv
bara det som är kontrollerat. Lösenordshashen (PBKDF2-SHA256) behöver ingen PQC-åtgärd.
**Status 2.9 (2026-12-09): klar, ingen kodändring behövdes.** Serverns egen lista (FxSsh 1.5.0, från loggen vid start) är redan smal: KEX `mlkem768x25519-sha256` först, sedan curve25519, ecdh-nistp256/384/521 och DH group14-sha256/16/18-sha512; chiffer aes256-ctr, aes256-gcm, aes128-gcm; MAC sha2 (ETM först); ingen komprimering; värdnyckel ecdsa-sha2-nistp256. Inga sha1-, CBC-, 3des- eller sntrup-alternativ. Kontrollerat med riktiga klienter: OpenSSH 10.6p2 och PuTTY 0.85 valde `mlkem768x25519-sha256`; SSH.NET-testet kräver det när `MLKem.IsSupported` och kräver annars att det *inte* väljs. CI (Ubuntu och Windows) är grön för SSH-testerna. Kvarstår: ML-KEM kräver OpenSSL 3.5+ på Linux, så en server på en äldre distribution faller tillbaka till curve25519 (klassiskt) utan att det syns för spelaren. Signaturen (ECDSA P-256 på värdnyckeln) är inte kvantsäker; ingen PQC-värdnyckel finns i FxSsh.
**Status publik nyckel (2026-12-09): klar.** Spelaren loggar in med lösenord och kör `sshkey add|list|remove` (högst 10 nycklar, lagras i kontofilen). `SshListener` godkänner en nyckel som finns hos den spelaren; FxSsh verifierar signaturen (test med förfalskad signatur nekas). Missar räknas inte som gissningar men begränsas till 20 per anslutning. **Begränsning:** FxSsh stöder bara ECDSA och RSA, inte ed25519, så `sshkey add` avvisar ed25519 med ett tydligt fel. Provat live med OpenSSH 10.6 och en ECDSA-nyckel (ML-KEM valdes). PuTTY med nyckel är inte provat (kräver .ppk).
**Status kontoregistrering (2026-12-09): klar.** `ssh new@värd` (valfritt lösenord) godkänns av `SshListener` och leder till den vanliga skapa-spelare-dialogen (`HandleCreatePlayerAsync`); namnet `new` är reserverat. `Ssh.AllowRegistration` (standard true) stänger av det; högst 3 nya konton per adress och timme (`PlayerAuthenticator.IsRegistrationBlocked`). Provat live med OpenSSH: skapa, logga in igen, och `new` som spelarnamn avvisas. Kvar: ed25519-stöd i FxSsh, PuTTY med nyckel.

**Ordning:** 2.0 → 2.0b (net11) → 2.1 → 2.2 → 2.3 (lösenord) → 2.4 → 2.5 → 2.7 → 2.8, därefter publik nyckel
(2.3) och 2.6. Varje delsteg lämnar testsviten grön och committas för sig.

**Risker.** Ett SSH-bibliotek är ny attackyta mot okända klienter: låt det lyssna på loopback
tills 2.7 är klar, håll det uppdaterat, och logga misslyckade inloggningar. Omskrivningen av
läsmodellen (2.1) rör all indata och bör göras med de befintliga telnet-testerna som skydd.

#### Utanför telnet
- Kontrollera `SslMode` i Postgres-anslutningen när databasen inte är lokal.
- Ollama går via den lokala instansen; ingen åtgärd i drivern.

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
