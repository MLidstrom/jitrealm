# Kodgranskning JitRealm — fynd och rekommendationer

**Datum:** 2026-12-10
**Uppdaterad:** 2026-12-10, faktagranskad mot koden i commit `609c714`
**Version:** 0.28
**Omfattning:** `Mud/` (drivrutin, 197 `.cs`-filer), `World/` (JIT-kompilerad världskod), `Program.cs`, konfiguration samt datamodeller och PostgreSQL-schema.
**Princip:** Inga kodändringar har utförts. Detta dokument är en ren fyndlista.

---

## 1. Sammanfattning

JitRealm är genomgående välstrukturerat för att vara ett hobby-/kärnprojekt av denna storlek:

- Nullable reference types är påslaget och bygget är varningsfritt.
- XML-dokumentationen är omfattande (över 1 300 `<summary>`-taggar).
- Testsviten omfattar **332 tester, alla gröna** (31 `.cs`-filer i `JitRealm.Tests`, inkl. hjälpare).
- Säkerhetslagret (Roslyn-baserad symbolvalidering, förbjudna namnrymder, timeouts) är genomtänkt, men är enligt `SECURITY.md` **inte** en säkerhetsgräns mot fientlig världskod.
- SQL mot PostgreSQL är parametriserat.
- Lösenord lagras med **PBKDF2-SHA256, 600 000 iterationer**, med automatisk uppgradering av äldre SHA-256-konton.
- Tidigare strukturella problem (monolitiska `NpcCommandExecutor`/`living`) är nu uppdelade i partial-filer med rimliga storlekar, och en delad `LivingFinder` används. Även `ObjectManager` är uppdelad, och världen (inklusive `World/std`) laddas om i runtime via `WorldWatcher`/`WorldCompiler`.

Kvarvarande risker är främst av **datamodell- och driftkaraktär**: obegränsad tillväxt i minnestabellerna, otydligt ägande av `JsonDocument`, svag schemavalidering, avsaknad av migrationsramverk samt en del dokumentationsdrift. Inga fynd av hög allvarlighetsgrad.

**Bedömning:** Produktionsmässigt robust kärna; data- och driftmognad är nästa steg.

---

## 2. Granskningsunderlag

- Statisk läsning av datamodeller, persistens, PostgreSQL-schema/stores, spelarlagring, säkerhetslager samt `Program.cs`.
- Sökningar efter: `Console.WriteLine`, `Log.For`, `ILogger<T>`, `async void`, `GetAwaiter().GetResult()`, `.Result`, tomma `catch`, `JsonDocument`, SQL-interpolation, `SecurityPolicy`-koppling, minnesretention.
- Efterkontroll av commit `609c714` (diff, radantal, tester och bygge).
- `dotnet test JitRealm.Tests` → **Failed: 0, Passed: 332, Skipped: 0, Total: 332**; `dotnet build` → 0 varningar, 0 fel.
- Faktagranskning: varje fynd kontrollerat mot koden (se avsnitt 5).

> Not: Tidigare granskningsanteckningar om "endast 3 tester", "enbart SHA-256 utan iterationer", "SecurityPolicy ej kopplad till config" och "duplicerad FindLivingInRoom" **stämmer inte längre** och har därför inte upprepats här.

---

## 3. Fynd per allvarlighetsgrad

### 3.1 Hög

Inga fynd.

> Det tidigare fyndet H1 (en OpenAI-nyckel i klartext i `.env`) är **struket**. `.env` innehåller ingen API-nyckel, bara PostgreSQL-variabler och en kvarlämnad kommentarsrad om OpenAI. Filen har inte ändrats sedan 2026-12-09 00:02, är ignorerad av git och finns inte i git-historiken. `appsettings.json` (spårad) har ingen anslutningssträng eller lösenord. Hemlighetsrutinen är redan dokumenterad i `SECURITY.md`.

---

### 3.2 Medel

#### M1. Världskod får levande objekt via `GetObject<T>`
`ISandboxedWorldAccess.GetObject<T>(id)` och `GetDaemon<T>` returnerar **levande** instanser (`SandboxedWorldAccess.cs:18–21`), inte snapshots. Världskod kan därför anropa muterande metoder i objektens gränssnitt och basklasser utan att gå via `IMudContext`.

`GetStateStore` är däremot **skrivskyddad** (returnerar `IReadOnlyStateStore`), och daemonernas `SetTime`/`SetWeather` finns bara på de konkreta klasserna, inte i `ITimeDaemon`/`IWeatherDaemon`.

Beteendet är känt och dokumenterat i `SECURITY.md` och `CLAUDE.md`.

**Rekommendation:** Behåll som medveten design så länge bara betrodda personer skriver världskod. Ska otrodda få göra det krävs en separat process eller ett smalare API.

#### M2. `JsonDocument` i datamodeller ägs inte och disposas aldrig
Följande modeller bär `JsonDocument`:

- `NpcGoal.Params` (`INpcGoalStore.cs:47`)
- `NpcNeed.Params` (`INpcNeedStore.cs:19`)
- `WorldKbEntry.Value` (`IWorldKnowledgeBase.cs:41`)
- `GoalPlan.ToParams()` skapar nya dokument (`GoalPlan.cs:167–193`)

Ingen `Dispose()` finns i `Mud/AI` för dessa dokument (verifierat). `JsonDocument` hyr poolade buffrar och bör disposas när den inte längre används. Oklart ägande ger ökad GC-press och risk för "use after dispose" om en anropare disposar ett dokument som lagrats i en record.

**Rekommendation:** Byt till `JsonElement`/`string` i långlivade modeller, eller gör ägandet explicit (t.ex. `IDisposable` på ägaren och dokumenterad livstid).

#### M3. `npc_working_memory` rensas aldrig
Tabellen har `expires_at NOT NULL` och läses med `expires_at > now()`, men det finns **ingen purge** av utgångna rader. Enda delete är per NPC (`ClearAsync`). Rader ackumuleras därför obegränsat över tid.

**Rekommendation:** Periodisk `DELETE FROM npc_working_memory WHERE expires_at < now();` (bakgrundsjobb eller pg_cron), gärna med index på `expires_at`.

#### M4. `npc_memories` saknar rensning och full retentionspolicy
Två sorters minnen får utgångstid: `conversation` (7 dagar, `MemoryPromotionRules.cs:82`) och `own_dialog` (24 timmar, `NpcCommandExecutor.Actions.cs:87`). Övriga minnen från `MemoryPromotionRules` får `NULL` och lever för evigt. Utgångna rader filtreras bort vid läsning men **raderas aldrig**, och det finns ingen gräns per NPC och inget arkivupplägg.

**Rekommendation:** Definiera retention per `kind`, inför periodisk purge och överväg partitionering eller arkivering när volymen växer.

#### M5. Svag schemavalidering i databasen
- `npc_needs.level` saknar `CHECK` (förväntat 1–5).
- `npc_goals.importance` saknar `CHECK` (memories har `0–100`).
- `npc_goals.status`, `npc_needs.status` och `world_kb.visibility` är fri text utan enum-constraint (koden filtrerar visserligen `visibility IN ('public','system','npc')`).

**Rekommendation:** Lägg `CHECK`-constraints eller PostgreSQL-enumtyper så att databasen själv avvisar ogiltiga värden.

#### M6. Ändrad embedding-dimension hanteras inte
`PostgresMemorySchema` använder `ALTER TABLE … ADD COLUMN IF NOT EXISTS embedding vector({settings.EmbeddingDimensions})`. Om kolumnen redan finns med en annan dimension ändras den **inte**; ett byte av embedding-modell (t.ex. 1024 → 1536) ger insert-fel vid körning. Ingen validering jämför konfigurerad dimension mot faktisk kolumndefinition.

**Rekommendation:** Läs `pg_attribute`/`format_type` vid uppstart och jämför med `EmbeddingDimensions`; inför en `schema_version`-tabell och en explicit migrering när dimensionen ändras.

#### M7. Tysta migreringar kan ge schema-drift
`ExecMigrationAsync` (`PostgresMemorySchema.cs:210–221`) fångar **alla** undantag utan loggning. Kommentaren säger "best-effort", men i praktiken kan t.ex. PK-byte eller kolumnmigrering misslyckas utan att någon märker det.

**Rekommendation:** Logga minst varning med SQL och felorsak, och inför en versionshanterad migrationskedja i stället för idempotenta "try-and-forget"-satser.

#### M8. Kontofiler skrivs icke-atomiskt
Världens save-fil skrivs korrekt till temp + `File.Move(overwrite: true)` (`JsonPersistenceProvider.cs:33–41`). `PlayerAccountService.SavePlayerDataAsync` skriver däremot direkt med `File.WriteAllTextAsync` (`PlayerAccountService.cs:274–284`). En krasch eller strömavbrott mitt i skrivningen kan lämna ett trunkerat konto.

**Rekommendation:** Använd samma temp-fil-och-rename-mönster för kontofiler, och överväg enkel fil-låsning per spelare.

#### M9. Testtäckning saknas för persistens och databaslager
332 tester är bra, men följande områden saknar dedikerade tester:

- `WorldStatePersistence` / `JsonPersistenceProvider` (spara/ladda, versionering, korrupt fil).
- Samtliga `Postgres*Store` och `PostgresMemorySchema` (SQL, retention, constraints).
- `CommandLoop` / `GameServer` på integrationsnivå.

Nya tester sedan granskningen täcker runtime-reload (`WorldReloadTests`, 8 fall), att samtliga World-filer kompilerar (`RealWorldCompileTests`) och data-path-upplösning (`DataPathTests`).

**Rekommendation:** Lägg till persistens-tester med temporära filer och databastester mot Testcontainers/PostgreSQL (eller fake-stores för logiken).

---

### 3.3 Låg

#### L1. Stora filer kvarstår i drivrutinen
Efter uppdelningen av `NpcCommandExecutor`, `living` och `ObjectManager` (nu partials) är de största kvarvarande filerna:

| Fil | Rader |
|---|---|
| `Mud/Network/GameServer.cs` | 1 387 |
| `Mud/MudContext.cs` | 997 |
| `Mud/CommandLoop.cs` | 854 |
| `Mud/Network/TelnetSession.cs` | 698 |
| `Mud/Commands/Wizard/TextEditor.cs` | 639 |

`ObjectManager` är delad (496 + 248 rader), och de nya filerna `WorldCompiler.cs` (179) och `WorldWatcher.cs` (105) är små. `ProcessAutonomousGoalThink` är 13 rader (`living.goals.cs:15–27`) och väl decomponerad. De stora filerna är kandidater för vidare uppdelning men utgör ingen akut risk.

#### L2. `async void` förekommer på 9 ställen
Bland annat `living.events.cs:221`, `living.cs:305/343`, `living.wander.cs:230`, `living.goals.cs:15`, `GameServer.cs:238/281` och `lily.cs:219/297` (`lily.cs` är gitignorerad och finns bara lokalt). Flera har uttryckliga skyddskommentarer och intern try/catch, men `async void` gör fel svåra att observera.

**Rekommendation:** Migrera gradvis till `async Task` med observer/continuation, eller säkerställ att varje `async void` har ett dokumenterat toppnivå-skydd.

#### L3. Inkonsekvent loggning
Det finns en fungerande `Log`-abstraktion (`Mud/Diagnostics/Log.cs`) byggd på `Microsoft.Extensions.Logging` med SimpleConsole, använd i 18 filer. Kvarvarande direkta `Console.WriteLine`:

- `CommandLoop.cs`: 40 (mestadels spelarutskrift, acceptabelt)
- `PerfHarness.cs`: 16
- `KbSeeder.cs`: 11
- `GameServer.cs`: 11
- `PasswordTool.cs`: 7
- `Program.cs`: 20 (uppstartsmeddelanden)
- `ConsoleSession.cs` och `SshListener.cs`: 1 vardera

Detta är inte "debugkod" i traditionell mening, men status- och felutskrifter bör vara konsekventa (Log eller sessionsformatering).

#### L4. Tysta `catch`-block
Förutom `ExecMigrationAsync` finns avsiktliga men tysta fallbacks i `PlayerAccountService.AnyPlayersExist` och `GoalPlan.FromParams`. De är defensiva men bör åtminstone logga på Debug-nivå.

#### L5. Blockande async i SSH-autentisering
`SshListener.cs:137` och `:170` använder `GetAwaiter().GetResult()` i FxSsh:s synkrona autentiseringshändelser. Det är sannolikt påtvingat av biblioteket, men blockerar trådar och kan ge trådpool-svält vid många samtidiga inloggningar.

**Rekommendation:** Dokumentera begränsningen; överväg att flytta autentiseringen till en dedikerad tråd/kanal om belastningen ökar.

#### L6. Lösenordspolicy är minimal
PBKDF2-parametrarna är starka, men `ValidatePassword` kräver endast 4 tecken (`PlayerAccountService.cs:38,116–125`) och det finns ingen maxlängd. Låg risk i en MUD, men en höjd minimilängd (8–12) och ett rimligt max är billigt.

#### L7. Tidsmodell blandas
`PlayerAccountData` använder `DateTime` (`UtcNow`), medan persistens och AI använder `DateTimeOffset`. Båda fungerar, men enhetlighet minskar risken för tidszonsbuggar.

#### L8. Connection string byggs med stränginterpolation
`MemorySettings.GetEffectiveConnectionString()` interpolerar `JITREALM_PG_*` rakt in i en connection string. Ett lösenord med `;` eller citattecken kan bryta strängen. Använd `NpgsqlConnectionStringBuilder`.

#### L9. Kod-default för embedding-dimension avviker
`MemorySettings.EmbeddingDimensions` default är 1 536, medan `appsettings.json` och dokumentationen använder 1 024. Om nyckeln saknas får man en dimension som inte matchar modellen.

#### L10. `GoalImportance.Survival` finns inte (åtgärdad)
`CLAUDE.md` refererar till `GoalImportance.Survival`, men konstanten finns inte i `INpcGoalStore.cs` (där börjar nivåerna på `Combat = 5`). `NeedLevel.Survival = 1` finns däremot. Dokumentationen bör rättas eller konstanten läggas till.

#### L11. Äldre save-versioner migreras inte
`WorldStatePersistence` avvisar endast **nyare** versioner (`data.Version > CurrentVersion`). Äldre versioner (< 3) laddas utan migreringssteg. Det fungerar så länge fälten är valfria, men en explicit migrering vore tryggare.

#### L12. Dokumentationsdrift i `CLAUDE.md` (åtgärdad)
Utöver L10: `CLAUDE.md` anger i listan över `LivingBase`-egenskaper att `SpeechCooldownSeconds` har standardvärdet 0,5 och `LlmCooldownSeconds` 3. I koden är båda **0** (`living.cs`), vilket ett senare avsnitt i samma fil också säger.

**Rekommendation:** Rätta de två raderna.

#### L13. Testinfrastrukturen hittar repo-roten via utdatakatalogen
`TestWorld.FindRepoRoot` (och `RealWorldCompileTests`) utgår från `AppContext.BaseDirectory` och letar upp `JitRealm.csproj`. Byggs eller testas projektet till en katalog utanför repot (t.ex. `--artifacts-path`) faller ett stort antal tester, eftersom World-filerna då inte hittas. Det är ingen produktionsbugg, men gör CI-uppsättningen skör.

**Rekommendation:** Gör repo-roten konfigurerbar (miljövariabel/msbuild-property) eller kopiera de World-filer testerna behöver till testutdatakatalogen.

---

## 4. Positiva fynd (bevaras)

- **Säkerhet:** Roslyn-baserad namnrymds-/typblockering, `SafeInvoker` med timeouts kopplade till `appsettings.json` (`Program.cs:38`), parametriserade SQL-frågor, escaped `CREATE DATABASE`, storleks- och algoritmvalidering av SSH-nycklar, fixed-time-jämförelser för lösenord och nycklar.
- **Lösenord:** PBKDF2-SHA256 med 600 000 iterationer, 16-byte slumpad salt och transparent uppgradering av legacy-hashar.
- **Persistens:** Atomisk temp+rename för världsstate, versionsfält i save-data, tydlig `WorldSaveData.CurrentVersion`.
- **Runtime-reload:** `WorldWatcher` + `WorldCompiler` + `ObjectManager.Reload` laddar om alla `.cs`-filer under `World/`, inklusive `World/std`-basklasserna, med debounce; fel visas för wizards och i loggen i stället för att tystas.
- **Drivrutinsberoenden:** Drivrutinen använder nu `ILiving`/`IPlayer` i stället för konkreta basklasser, och `WorldLog` ger loggning från runtime-kompilerad världskod.
- **Datamodeller:** Genomtänkta records med tydliga ansvar; `timestamptz`, `uuid`-PK genererad i applikationen, GIN-index för taggar, TTL på working memory, NPC-scopad kunskapsbas via `npc_ids`.
- **Kodkvalitet:** Nullable enable, 0 build-varningar, omfattande XML-dokumentation, delad `LivingFinder`, uppdelade partial-klasser, 332 gröna tester. `RealWorldCompileTests` säkerställer att alla World-filer kompilerar trots att serverbygget inte längre kompilerar `World/std`.
- **Återhämtning:** Programmet fortsätter utan minnessystem om PostgreSQL-initiering misslyckas, och loggar orsaken.

---

## 5. Ändringar i dokumentet efter faktagranskning (2026-12-10)

Granskningen gjordes mot commit `74dd9ed` och uppdaterades efter `609c714` (*Reload the world at runtime, base classes included*). Därefter har varje fynd kontrollerats mot koden:

| Punkt | Rättelse |
|---|---|
| H1 | Struket: ingen API-nyckel finns i `.env` |
| M1 | `GetStateStore` är skrivskyddad och daemon-gränssnitten saknar `Set…`-metoder; `CLAUDE.md` beskriver beteendet korrekt |
| M4 | Även `own_dialog` har utgångstid (24 h); utgångna rader raderas aldrig |
| L1 | `TextEditor.cs` tillagd bland de största filerna |
| L2, L3 | Antal träffar och filer korrigerade |
| L12 | Ersatt allmänna påståenden med den konkreta avvikelsen |

Övriga fynd (M2, M3, M5–M9, L4–L11, L13) stämmer.

L10 och L12 är därefter rättade i `CLAUDE.md`. Beskrivningarna ovan avser läget före rättningen.

M3 och M4 rättades 2026-12-10 (steg 2 i `plan_code_review_2026-12-10.md`): periodisk rensning, retention per `kind` och tak per NPC. Partitionering eller arkivering är inte infört.

M7 rättades 2026-12-10 (steg 3): numrerade migreringar i `schema_version`, och ett fel kastas vidare i stället för att sväljas.

M5, M6 och L9 rättades 2026-12-11 (steg 4): villkor för `level`, `importance` och `visibility`, kontroll av embedding-dimensionen och standardvärdet 1 024. `status` är fortfarande fri text (beslut D2).

M8 rättades 2026-12-11 (steg 5): konton, bannlista och sparfil skrivs via temporärfil och byte, och kontoändringar låses per fil.

M2 rättades 2026-12-11 (steg 6): `JsonElement` i stället för `JsonDocument`, så det finns inget att disposa.

M9 och L13 rättades 2026-12-11 (steg 7). Testerna hittade fel i omladdning från sparfil, defaultsökvägar och samtidig utdata till sessioner, som rättades i samma steg.

L4, L6, L7, L8 och L11 rättades 2026-12-11 (steg 8).

Steg 9 (2026-12-11): L1 delvis (`GameServer` delad i fem partial-filer; `MudContext` och `CommandLoop` är kvar), L3 rättad för drivrutinens status- och felmeddelanden. L2 kontrollerad: alla `async void` har `try/catch` med loggning. M1 och L5 lämnas medvetet oförändrade.

**Nytt fynd 2026-12-11 (rättat samma dag):** spelarens inventarium och utrustning sparades bara som blueprint-id, så mängd, material och annat tillstånd gick förlorat vid utloggning. En bruten anslutning och en avstängning sparade dessutom ingenting.

---

## 6. Prioriterad åtgärdsordning

| Prioritet | Åtgärd | Fynd |
|---|---|---|
| P1 | Inför purge/retention för `npc_working_memory` och `npc_memories` | M3, M4 |
| P2 | Klargör `JsonDocument`-ägande eller byt till `JsonElement`/`string` | M2 |
| P2 | Versionshanterad migrering + loggning i stället för tysta catch | M6, M7 |
| P2 | `CHECK`-constraints för level/importance/status/visibility | M5 |
| P2 | Atomisk skrivning av kontofiler | M8 |
| P2 | Tester för persistens och Postgres-lager | M9 |
| P3 | Se över `GetObject<T>` om otrodda ska få skriva världskod | M1 |
| P3 | Dela upp `GameServer`/`MudContext`/`CommandLoop` där det är naturligt | L1 |
| P3 | Migrera `async void` gradvis, enhetlig loggning, lösenordslängd, tidsmodell, connection string | L2–L9, L11, L13 |

---

## 7. Slutsats

Kärnan i JitRealm — JIT-kompilering, objektmodell, kommandosystem, NPC-AI och säkerhetslager — håller hög kvalitet och har förbättrats påtagligt sedan tidigare granskningar. Runtime-reload av hela världen, inklusive basklasser, är nu på plats. De viktigaste kvarvarande bristerna ligger i **datans livscykel**: retention av minnen, ägande av JSON-dokument, schemavalidering och migrationsdisciplin. Med P1–P2 ovan adresserade är kod och datamodeller i gott skick för vidare utveckling.

*Inga kodändringar utfördes i samband med denna granskning.*
