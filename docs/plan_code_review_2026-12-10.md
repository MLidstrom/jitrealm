# Åtgärdsplan – kodgranskning 2026-12-10

**Skapad:** 2026-12-10
**Underlag:** [code_review_findings_2026-12-10.md](code_review_findings_2026-12-10.md) (faktagranskad mot commit `609c714`)
**Utgångsläge:** `dotnet build` 0 varningar och 0 fel, 332/332 tester
**Tidigare plan:** `plan_code_review_actions.md` (2026-12-08) är genomförd och borttagen; den finns i git-historiken. Nyckeln i det strukna fyndet H1 togs ur `.env` och spärrades 2026-12-09. Det som var öppet i den planen står i avsnitt 12.

---

## 1. Översikt

| Steg | Innehåll | Fynd | Prio | Storlek | Beror på | Status |
|---|---|---|---|---|---|---|
| 0 | Utgångsläge och säkerhetskopia | – | – | S | – | Klar 2026-12-10 |
| 1 | Testmiljö för PostgreSQL | M9 (del 1) | P1 | M | 0 | Klar 2026-12-10 |
| 2 | Rensning och retention av minnen | M3, M4 | P1 | M | 1 | Klar 2026-12-10 |
| 3 | Versionshanterade migreringar | M7 | P2 | M | 1 | Klar 2026-12-10 |
| 4 | Villkor i databasen och embedding-dimension | M5, M6, L9 | P2 | M | 3 | Klar 2026-12-11 |
| 5 | Atomiska filskrivningar | M8 | P2 | S | – | Klar 2026-12-11 |
| 6 | `JsonElement` i stället för `JsonDocument` | M2 | P2 | M | 1 | Klar 2026-12-11 |
| 7 | Återstående tester | M9 (del 2), L13 | P2 | M | 5 | Klar 2026-12-11 |
| 8 | Mindre rättningar | L4, L6, L7, L8, L11 | P3 | S | – | Klar 2026-12-11 |
| 9 | Kodstruktur och beslut utan akut åtgärd | M1, L1, L2, L3, L5 | P3 | M | 7 | Klar 2026-12-11 |

Storlek: **S** = några filer, ett arbetspass. **M** = ny mekanism eller många filer.

L10 och L12 är redan rättade.

### Beslut som behövs före start

| Nr | Fråga | Förslag i planen | Behövs i |
|---|---|---|---|
| D1 | Hur länge ska olika minnen leva, och hur många per NPC? | Se tabellen i steg 2 | Steg 2 |
| D2 | Ska `status` för mål och behov begränsas till fasta värden? | Nej, inte nu. Världskod kan i dag sätta valfri text | Steg 4 |
| D3 | Ny minsta lösenordslängd? | 8 tecken, högst 128. Gäller bara nya lösenord | Steg 8 |

### Arbetssätt för varje steg

1. Stoppa servern före bygge och notera PID. Starta den igen efteråt.
2. Skriv testet först där det går.
3. `dotnet test JitRealm.Tests` ska vara grönt och bygget varningsfritt.
4. En commit per steg. Uppdatera statuskolumnen ovan i samma commit.
5. `World/std` kompileras i runtime: ändringar i gränssnitt som basklasserna använder måste göras i både drivern och `World/std` i samma commit.

---

## 2. Steg 0 – Utgångsläge och säkerhetskopia

**Mål:** veta vad databasen innehåller innan något raderas eller begränsas.

1. Säkerhetskopiera: `pg_dump -Fc -d jitrealm -f jitrealm_before_plan.dump` (lagra utanför repot).
2. Kör och spara resultatet:

```sql
-- Hur mycket skräp finns?
SELECT count(*) AS total, count(*) FILTER (WHERE expires_at < now()) AS expired FROM npc_working_memory;
SELECT kind, count(*) AS total, count(*) FILTER (WHERE expires_at < now()) AS expired
FROM npc_memories GROUP BY kind ORDER BY total DESC;
SELECT npc_id, count(*) FROM npc_memories GROUP BY npc_id ORDER BY 2 DESC LIMIT 10;

-- Finns rader som de nya villkoren (steg 4) skulle avvisa?
SELECT * FROM npc_needs WHERE level NOT BETWEEN 1 AND 5;
SELECT * FROM npc_goals WHERE importance NOT BETWEEN 1 AND 100;
SELECT key, visibility FROM world_kb WHERE visibility NOT IN ('public', 'system', 'npc');
SELECT DISTINCT status FROM npc_goals UNION SELECT DISTINCT status FROM npc_needs;

-- Vilken dimension har vektorkolumnerna i dag?
SELECT attrelid::regclass AS tabell, format_type(atttypid, atttypmod)
FROM pg_attribute WHERE attname = 'embedding' AND NOT attisdropped;
```

**Klart när:** kopian går att återställa till en tom databas och siffrorna är antecknade här.

### Resultat 2026-12-10

Kopia: `C:/Users/matsl/JitRealm_backups/jitrealm_before_plan_20261210_0924.dump` (26 MB, databasen 73 MB). Återställd till en tillfällig databas med samma radantal i alla fem tabeller.

| Mätning | Värde |
|---|---|
| `npc_working_memory` | 1 913 rader, **alla utgångna** (äldsta 2026-12-08) |
| `npc_memories` | 5 166 rader, varav 5 108 utgångna |
| – `own_dialog` | 5 109 (5 057 utgångna) |
| – `conversation` | 53 (47 utgångna, 1 utan utgångstid) |
| – `speech` | 4 (alla utgångna) |
| Flest minnen per NPC | Lily 3 097, Tom 2 061 |
| Rader som villkoren i steg 4 skulle avvisa | 0 |
| `status` i mål och behov | bara `active` |
| Dimension i `embedding` | `vector(1024)` i båda tabellerna |

**Avvikelser att ta hänsyn till**
- Databasen har indexet `idx_npc_memories_embedding_hnsw`, som inte skapas av koden. Migrering 1 i steg 3 ska ta med det.
- `kind = 'speech'` och en `conversation` utan utgångstid kommer från äldre kod. Inga rader av `combat`, `witnessed_death` eller `gift_received` finns, så engångssatsen i steg 2 punkt 8 påverkar i dag ingenting.

---

## 3. Steg 1 – Testmiljö för PostgreSQL (M9, del 1)

**Mål:** kunna testa SQL, schema och rensning mot en riktig databas. Steg 2–4 bygger på det.

**Val:** miljövariabeln `JITREALM_TEST_PG` pekar på en server. PostgreSQL 17 finns installerat lokalt. Testcontainers väljs bort eftersom det kräver att Docker kör.

1. Ny `JitRealm.Tests/PostgresFixture.cs`: skapar en tillfällig databas (`jitrealm_test_<guid>`), kör schemat och tar bort databasen efteråt.
2. Ny `PostgresFactAttribute` som sätter `Skip` när `JITREALM_TEST_PG` saknas, så att `dotnet test` fortfarande går att köra utan databas.
3. Fixturen får **aldrig** använda databasen i `JITREALM_PG_DATABASE`.
4. Rökprov för varje store: `PostgresNpcMemoryStore`, `PostgresNpcWorkingMemoryStore`, `PostgresNpcGoalStore`, `PostgresNpcNeedStore`, `PostgresWorldKnowledgeBase` (skriv, läs tillbaka, radera).
5. CI (`.github/workflows/ci.yml`): lägg en `postgres`-tjänst med avbilden `pgvector/pgvector:pg17` på Ubuntu-körningen och sätt `JITREALM_TEST_PG` där. Windows-körningen hoppar över testerna.

**Filer:** `JitRealm.Tests/PostgresFixture.cs` (ny), `JitRealm.Tests/Postgres*Tests.cs` (nya), `.github/workflows/ci.yml`, `README.md`.

**Klart när:** testerna körs lokalt och i Ubuntu-CI, och hoppas över med tydlig orsak när variabeln saknas.

**Resultat 2026-12-10:** `PostgresFixture.cs` och `PostgresStoreTests.cs` (7 tester). Lokalt: 339/339 med databasen, 332 gröna och 7 överhoppade utan. Inga testdatabaser blir kvar. CI grön 2026-12-10: Ubuntu 339/339, Windows 332 gröna och 7 överhoppade.

---

## 4. Steg 2 – Rensning och retention (M3, M4)

**Mål:** tabellerna slutar växa utan gräns.

### Retention (beslut D1, godkänt 2026-12-10)

| `kind` | I dag | Förslag |
|---|---|---|
| `own_dialog` | 24 timmar | oförändrat |
| `conversation` | 7 dagar | oförändrat |
| `combat` | för alltid | 90 dagar |
| `witnessed_death` | för alltid | 180 dagar |
| `gift_received` | för alltid | 180 dagar |
| Tak per NPC | inget | 1 000 rader; lägst `importance` och äldst tas bort först |

### Genomförande

1. Lägg till `Task<int> PurgeExpiredAsync(CancellationToken)` i `INpcWorkingMemoryStore` och `INpcMemoryStore`.
2. Postgres: radera i omgångar (t.ex. 5 000 rader per sats, upprepa tills 0) för att undvika långa lås.
3. Lägg till `Task<int> TrimPerNpcAsync(int maxPerNpc, CancellationToken)` för taket.
4. Index:
   - `npc_working_memory (expires_at)`
   - `npc_memories (expires_at) WHERE expires_at IS NOT NULL` (befintligt index börjar på `npc_id` och hjälper inte en global rensning)
5. `NpcMemorySystem`: en bakgrundsloop med `PeriodicTimer`, en körning vid start och därefter enligt intervall. Fel loggas och stoppar inte loopen. `DisposeAsync` väntar in den som de två skrivlooparna.
6. `MemorySettings` och `appsettings.json`: `PurgeIntervalMinutes` (60, 0 stänger av), `MaxMemoriesPerNpc` (1 000, 0 = inget tak), retention i dagar per `kind`.
7. Flytta utgångstiderna från `MemoryPromotionRules.cs` och `NpcCommandExecutor.Actions.cs` till inställningarna.
8. Befintliga rader utan utgångstid: engångssats i steg 3:s migrering som sätter `expires_at = created_at + retention` för `combat`, `witnessed_death` och `gift_received`. Fram till dess rör rensningen dem inte.
9. Uppdatera `InMemoryNpcMemory` i testerna med de nya metoderna.

**Tester:** utgångna rader försvinner och giltiga finns kvar; taket behåller viktigast och nyast; fler utgångna rader än en omgång rensas; intervall 0 startar ingen loop.

**Klart när:** en körande server loggar antalet rensade rader, och andra körningen av frågorna i steg 0 visar 0 utgångna.

**Risk:** radering går inte att ångra. Kör inte mot den riktiga databasen innan kopian i steg 0 är tagen.

### Resultat 2026-12-10

- Ny kopia före rensningen: `C:/Users/matsl/JitRealm_backups/jitrealm_before_purge_20261210_0947.dump`, provåterställd med samma radantal.
- Serverns logg vid start: `Purged 1913 working memory entries, 5108 expired memories and 0 over the per-NPC limit`.
- Efteråt: 0 rader i `npc_working_memory`, 58 i `npc_memories`, inga utgångna.
- Lokalt: 350/350 med databasen, 340 gröna och 10 överhoppade utan. Bygget utan varningar.

**Avvikelser från genomförandet ovan**
- Loopen startas med `StartPurging()` från `Program.cs` när spelet startar, inte i konstruktorn. Då raderar `--seed-kb` ingenting.
- Retention anges i `Memory.Retention` (`OwnDialogHours`, övriga i dagar; 0 = för alltid).
- Punkt 8 återstår till steg 3.

---

## 5. Steg 3 – Versionshanterade migreringar (M7)

**Mål:** ett misslyckat schemasteg syns och lämnar inte databasen halvvägs.

1. Tabell `schema_version (version int PRIMARY KEY, applied_at timestamptz NOT NULL DEFAULT now())`.
2. Ny `Mud/AI/PostgresMigrations.cs`: en ordnad lista av (nummer, SQL). Varje steg körs i en egen transaktion tillsammans med sin rad i `schema_version`.
3. `pg_advisory_lock` runt hela körningen, så att två processer (server och `--seed-kb`) inte migrerar samtidigt.
4. Migrering 1 är dagens schema. Satserna är redan idempotenta, så en befintlig databas klarar den.
5. Fel kastas vidare med migreringens nummer. `Program.cs` fortsätter redan utan minnessystem och loggar orsaken.
6. Ta bort `ExecMigrationAsync`. Enda undantaget är ivfflat-indexet, som får vara frivilligt men då loggar en varning.
7. `CREATE EXTENSION vector` ligger kvar utanför kedjan, eftersom den får misslyckas när pgvector saknas. Vektorkolumnerna läggs till efter kedjan, som i dag.

**Tester:** tom databas når senaste version; databas med dagens schema (utan `schema_version`) migreras utan dataförlust; en andra körning gör ingenting; ett trasigt steg rullas tillbaka.

**Klart när:** inga tysta `catch` finns kvar i schemakoden.

### Resultat 2026-12-10

- `PostgresMigrations.cs`: migrering 1 är schemat, migrering 2 sätter utgångstid på gamla `combat`-, `witnessed_death`- och `gift_received`-rader (steg 2 punkt 8).
- Ny kopia före körningen: `C:/Users/matsl/JitRealm_backups/jitrealm_before_migrations_20261210_1717.dump`, provåterställd.
- Den riktiga databasen: version 1 och 2 körda, samma radantal före och efter (8 mål, 28 behov, 38 minnen, 32 fakta). Inga rader träffades av migrering 2.
- Lokalt: 355/355 med databasen, 340 gröna och 15 överhoppade utan. Bygget utan varningar.

**Avvikelser från genomförandet ovan**
- Även `idx_npc_memories_embedding_hnsw` skapas utanför kedjan och är frivilligt, som ivfflat-indexet.
- Typerna läses in på nytt efter att `vector`-tillägget skapats. Förut kunde en helt ny databas inte ta emot embeddings förrän servern startats om.
- `idx_npc_memories_embedding_hnsw` har aldrig använts (`idx_scan` = 0): återsökningen väljer först de senaste raderna och sorterar sedan, så indexet kan inte användas. Att ta bort det är en senare fråga.
- Tillägg 2026-12-11: mätt och borttaget i migrering 4, tillsammans med ivfflat-indexet på `world_kb`. Det senare gav fel träffar (cirka 2 av 5 rätt vid 1 000 poster) när databasen valde det.

---

## 6. Steg 4 – Databasvillkor och embedding-dimension (M5, M6, L9)

### Villkor (M5), som migrering 3

1. Rätta först eventuella rader som steg 0 hittade.
2. `npc_needs.level BETWEEN 1 AND 5`
3. `npc_goals.importance BETWEEN 1 AND 100`
4. `world_kb.visibility IN ('public', 'system', 'npc')`
5. Lägg varje villkor med `NOT VALID` och kör sedan `VALIDATE CONSTRAINT`.
6. Gör samma kontroll i koden, så att ett felaktigt värde ger ett begripligt meddelande i stället för ett databasfel: `goal`-kommandot (`GoalCommand.cs` accepterar i dag valfritt heltal), `MudContext.SetGoalAsync`/`SetNeedAsync` och NPC-markup.
7. `status` lämnas fri (beslut D2).

### Embedding-dimension (M6, L9)

1. Efter att kolumnerna säkrats: läs dimensionen med `format_type` för båda tabellerna.
2. Vid avvikelse från `EmbeddingDimensions`: logga ett fel som anger båda värdena och hur man byter, och kör vidare **utan** vektorsökning. Ingen data tas bort automatiskt.
3. Kontrollera även längden på vektorn från `EmbedAsync` och hoppa över den med en varning om den inte stämmer, så att minnet ändå sparas.
4. Ändra standardvärdet i `MemorySettings.EmbeddingDimensions` från 1536 till 1024.
5. Dokumentera bytet av modell i `docs/PGVECTOR_WINDOWS.md` (ta bort kolumnen, lägg till den med ny dimension, bädda in på nytt).

**Tester:** varje villkor avvisar ett ogiltigt värde; avvikande dimension stänger av vektorsökningen utan att skrivningar misslyckas.

**Klart när:** databasen själv avvisar ogiltiga värden och ett byte av embedding-modell ger ett tydligt fel vid start.

### Resultat 2026-12-11

- Migrering 3 körd på den riktiga databasen: tre villkor, alla validerade, och samma radantal före och efter (8 mål, 28 behov, 6 minnen, 32 fakta).
- Kopia före körningen: `C:/Users/matsl/JitRealm_backups/jitrealm_before_constraints_20261211_0748.dump`, provåterställd.
- Lokalt: 365/365 med databasen, 344 gröna och 18 överhoppade utan. Bygget utan varningar.

**Avvikelser från genomförandet ovan**
- Intervallen kontrolleras i `PostgresNpcGoalStore` och `PostgresNpcNeedStore`, så att alla vägar in täcks: värdet flyttas till närmaste tillåtna och en varning loggas. `goal`-kommandot avvisar i stället med ett meddelande.
- Villkoren läggs till direkt, utan `NOT VALID`: allt sker i en transaktion, så uppdelningen gav ingenting. Tal utanför intervallet rättas först; en okänd `visibility` stoppar migreringen.
- Längden på embeddings kontrolleras i en gemensam klass, `MemoryEmbedder`.

---

## 7. Steg 5 – Atomiska filskrivningar (M8)

1. Ny `Mud/Persistence/AtomicFile.cs`: skriv till en unik temporärfil i samma mapp, sedan `File.Move(..., overwrite: true)`. Ta bort temporärfilen om något går fel.
2. Använd den i `PlayerAccountService.SavePlayerDataAsync`, `BanManager` (skriver i dag direkt med `File.WriteAllText`) och `JsonPersistenceProvider`.
3. Ett lås per spelarnamn (`SemaphoreSlim`) runt läs-ändra-skriv i `PlayerAccountService`, så att t.ex. `sshkey add` och uppdaterad inloggningstid inte skriver över varandra.
4. Editor- och byggkommandon (`edit`, `ledit`, `dig`, `link`) behöver inte ändras: `WorldWatcher` väntar tills filen är stilla.

**Tester:** avbruten skrivning lämnar den gamla filen orörd; samtidiga uppdateringar av samma konto behåller båda ändringarna; inga `.tmp`-filer blir kvar.

**Klart när:** alla filer med spel- eller kontodata skrivs via `AtomicFile`.

### Resultat 2026-12-11

- `AtomicFile` används för spelarkonton, bannlistan och sparfilen. Innehållet skrivs till disk innan det byter plats med den gamla filen.
- Kontoändringar går genom `PlayerAccountService.UpdateAsync`, med ett lås per kontofil som delas av alla instanser.
- Prov mot en separat server (port 4999, tillfälliga mappar): nytt konto, utloggning och ny inloggning; kontot sparades och inga `.tmp`-filer blev kvar.
- Kopia av `players/` före ändringen: `C:/Users/matsl/JitRealm_backups/files_before_atomic_20261211_0753/`.
- Lokalt: 371/371 med databasen. Bygget utan varningar.

**Avvikelser från genomförandet ovan**
- Även spelets egen sparning av spelaren (`GameServer` och `CommandLoop`) går genom låset. Den kunde annars skriva över en ändring som gjorts under tiden, till exempel en ny SSH-nyckel.
- Bytet försöker igen en kort stund om Windows har filen öppen.
- `BanManager` loggar nu läs- och skrivfel i stället för att svälja dem.

---

## 8. Steg 6 – `JsonElement` i stället för `JsonDocument` (M2)

**Mål:** inget `JsonDocument` att äga eller glömma att disposa.

1. Ändra typen till `JsonElement` i `NpcGoal.Params`, `NpcNeed.Params`, `WorldKbEntry.Value`, `INpcGoalStore.UpdateParamsAsync` och `GoalPlan.FromParams`/`ToParams`.
2. En hjälpmetod som tolkar text och returnerar en fristående `Clone()`, så att dokumentet kan disposas direkt.
3. Uppdatera anroparna: `Postgres*Store`, `PostgresWorldKnowledgeBase`, `KbSeeder`, `KbCommand`, `GoalCommand`, `MudContext`, `NpcCommandExecutor.Goals`.
4. Uppdatera `World/std/living.goals.cs` och `living.wander.cs` samt testerna.
5. Detta ändrar ett gränssnitt som världskod ser. `RealWorldCompileTests` visar om någon världsfil slutar kompilera; kontrollera även egna filer utanför git, som `lily.cs`.

**Tester:** befintliga mål- och plantester, plus att parametrar överlever en tur till databasen.

**Klart när:** `JsonDocument` bara förekommer som kortlivad lokal variabel med `using`.

### Resultat 2026-12-11

- Alla typer är `JsonElement`. `JsonDocument` förekommer inte längre i drivrutin, världskod eller tester.
- .NET:s `JsonElement.Parse` ger ett fristående värde, så ingen egen hjälpmetod behövdes (punkt 2).
- Ingen världsfil behövde ändras; `RealWorldCompileTests` går igenom, även med filer som inte ligger i git.
- Lokalt: 372/372 med databasen. Bygget utan varningar.

---

## 9. Steg 7 – Återstående tester (M9 del 2, L13)

1. **Persistens:** spara och ladda en värld med föremål, behållare och utrustning; korrupt fil; nyare version avvisas.
2. **GameServer:** starta på en ledig port, skapa en spelare över telnet, kör `look`, `get`, `quit`, logga in igen och kontrollera att inventariet är kvar.
3. **Repo-roten (L13):** låt testprojektet skriva sökvägen som `AssemblyMetadata` från MSBuild (`$(MSBuildThisFileDirectory)..`) och använd en gemensam hjälpmetod i `TestWorld` och `RealWorldCompileTests`. Miljövariabeln `JITREALM_REPO_ROOT` får gå före.

**Klart när:** testerna går även med `--artifacts-path` utanför repot.

### Resultat 2026-12-11

- Nya tester: `WorldPersistenceTests` (6), `GameServerTests` (1, riktig server över telnet), ett för samtidig utdata i `TelnetSessionTests` och ett för defaultsökvägarna i `RealWorldCompileTests`.
- Repo-roten kommer från `AssemblyMetadata` (`Repository.Root`), med `JITREALM_REPO_ROOT` före.
- Lokalt: 381/381 med databasen, 359 godkända och 19 överhoppade utan. Med `--artifacts-path` utanför repot: 359 godkända, 19 överhoppade. Telnet-, session- och persistenstesterna gick 30 gånger i rad. Bygget utan varningar.

Testerna hittade fel som nu är rättade:

1. Efter en omstart från sparfil fick en ny klon samma id som ett återställt objekt och skrev över det.
2. Daemon-registret behöll objekten från före laddningen, så den sparade tiden och vädret syntes inte.
3. En daemon som lagts till efter sparningen försvann ur registret vid laddning.
4. `StartRoom` och `PlayerBlueprint` saknade `.cs` i kodens defaultvärden och gick inte att ladda utan `appsettings.json`.
5. Samtidiga skrivningar till en telnet- eller SSH-session kastade `InvalidOperationException`, vilket kunde koppla ned spelaren eller tappa meddelanden. All utdata går nu genom en kö per session.

**Kvarstår (inte rättat, kräver beslut):**

- ~~Spelarens inventarium sparas bara som blueprint-id.~~ Rättat 2026-12-11, se nedan.
- Om sparfilen inte går att läsa startar servern med en tom värld och skriver över filen vid nästa avstängning.

### Tillägg 2026-12-11: spelarens inventarium

- Spelarfilen (version 2) sparar varje föremåls tillstånd, plats i utrustningen och innehåll (`Items`). Filer i version 1 läses fortfarande. Det som redan gått förlorat går inte att återskapa.
- En bruten anslutning sparar och loggar ut spelaren. Tidigare sparades inget och namnet förblev inloggat till omstart.
- Avstängning av servern sparar inloggade spelare.
- Konsolläget sparar även utan `quit` och skapar inte längre en extra kopia av utrustade föremål.
- Ett föremål vars blueprint inte går att ladda ligger kvar i spelarfilen.
- Startpengar ges bara innan inventariet sparats första gången, inte varje gång det är tomt.
- Lokalt: 389/389 med databasen, 367 godkända och 19 överhoppade utan. Bygget utan varningar.

### Tillägg 2026-12-11: hängningen i SSH-testet

- `SshListenerTests.APlayerLogsInAndTalksToTheGameSession` hängde ibland på Ubuntu i CI (2026-12-09 och 2026-12-11). Återskapad lokalt i WSL och läst ur en minnesdump.
- Orsak: ett dödläge i testklienten SSH.NET 2026.0.1. Servern stängde kanalen samtidigt som klienten stängde sin `ShellStream`, och de två trådarna tog klientens två lås i olika ordning. Serverkoden i JitRealm är inte inblandad.
- Rättning: testsessionen hålls öppen tills klienten stängt sin ström.
- Verifierat: hela sviten 50 gånger i rad på Linux med 4 kärnor utan hängning. Före rättningen hängde den på varv 25.
- Under utredningen visade det sig att `GameServer` aldrig stängde en förlorad anslutning (socket eller SSH-kanal). Det gör utloggningen nu.

---

## 10. Steg 8 – Mindre rättningar

| Fynd | Åtgärd | Filer | Kontroll |
|---|---|---|---|
| L4 | Logga på Debug-nivå i de två tysta fallbacken | `PlayerAccountService.AnyPlayersExist`, `GoalPlan.FromParams` | Bygge |
| L6 | Minst 8 och högst 128 tecken (beslut D3). Inloggning kontrollerar inte längden, så gamla konton fungerar | `PlayerAccountService`, README, CLAUDE.md | Utöka `ValidatePassword_EnforcesRules`; kontrollera testlösenord som är kortare än 8 |
| L7 | `DateTime` → `DateTimeOffset` | `PlayerAccountData`, `PlayerAccountService` | Test som läser en befintlig kontofil |
| L8 | Bygg strängen med `NpgsqlConnectionStringBuilder` och maskera lösenordet via samma klass | `MemorySettings`, `NpcMemorySystem.MaskPassword` | Test med `;` och citattecken i lösenordet |
| L11 | Inför ett uttryckligt steg för äldre sparfiler (`Version < CurrentVersion`), även om det i dag inte behöver ändra något | `WorldStatePersistence` | Test som laddar en version 2-fil |

### Resultat 2026-12-11

- L4, L7, L8 och L11 enligt tabellen. L6 med förslaget i D3: 8–128 tecken för nya lösenord, inloggning kontrollerar inte längden.
- Nya tester: längdgränserna, en kontofil med UTC-tider, en connection string med `;` och citattecken i lösenordet, maskeringen av den och en sparfil i version 2.
- Lokalt: 396/396 med databasen, 374 godkända och 19 överhoppade utan. Bygget utan varningar.

---

## 11. Steg 9 – Struktur och beslut utan akut åtgärd

| Fynd | Förslag |
|---|---|
| M1 | **Ingen kodändring.** Världskod räknas som betrodd nog att anropa levande objekt, vilket `SECURITY.md` redan säger. Ta upp frågan igen om andra än du ska få skriva världskod; då krävs separat process eller ett smalare API |
| L1 | Dela `GameServer` i partial-filer (inloggning, kontokommandon, spelloop). Därefter `CommandLoop` och `MudContext` om det fortfarande behövs. Rena flyttar utan beteendeändring, efter att steg 7 gett tester |
| L2 | Gå igenom de nio `async void` och bekräfta att var och en har ett yttersta `try/catch` med loggning. Rätta de som saknar. Byt inte signaturer utan skäl |
| L3 | Byt `Console.WriteLine` till `Log` bara för drivrutinens status- och felmeddelanden i `GameServer` och `Program.cs`. Spelarutskrift och kommandoradsverktyg lämnas |
| L5 | **Ingen kodändring.** Skriv en kommentar i `SshListener` om att FxSsh kräver synkront svar. Mät innan något byggs om |

### Resultat 2026-12-11

- M1 och L5: ingen kodändring utöver kommentarerna i `SshListener`. Inget är mätt för L5.
- L1: `GameServer` är delad i `GameServer.cs` (uppstart och huvudslinga), `.Login.cs`, `.Players.cs`, `.Commands.cs` och `.GameLoop.cs`. Ren flytt; oanvända `using` är borttagna. `MudContext` (997 rader) och `CommandLoop` (805) är inte delade, eftersom inget just nu kräver det.
- L2: alla nio `async void` har redan ett yttersta `try/catch` med loggning. Inget ändrat.
- L3: status- och felmeddelanden i `GameServer` och `Program.cs` går via `Log`. Fel loggas nu med hela undantaget. Kommandoradsverktygens utskrifter och svaren på Ctrl+C skrivs direkt som förut.
- De tre öppna punkterna i avsnitt 12, som inte blev gjorda i steg 7 och 8, är gjorda här.
- Lokalt: 410/410 med databasen, 388 godkända och 19 överhoppade utan. Bygget utan varningar. De fyra nya servertesten över SSH kördes tillsammans med telnettesten 30 gånger i rad utan fel (Windows).

---

## 12. Överfört från den tidigare planen

| Punkt | Läge | Hanteras |
|---|---|---|
| `password` och `quit` över SSH saknar automatiska tester | Klar 2026-12-11 | `GameServerSshTests` (steg 9) |
| `Server.TelnetEnabled=false` saknar test | Klar 2026-12-11 | `GameServerSshTests` (steg 9) |
| `SslMode` för PostgreSQL när databasen inte är lokal | Klar 2026-12-11 | `JITREALM_PG_SSLMODE`, och en varning vid start när databasen ligger på en annan dator utan `VerifyFull` (steg 9) |
| PuTTY med publik nyckel (`.ppk`) är inte provat | Öppen | Manuellt prov vid tillfälle |
| FxSsh saknar ed25519 och kvantsäker värdnyckel; ML-KEM kräver OpenSSL 3.5+ på Linux | Begränsningar i biblioteket | Ingen åtgärd |

---

## 13. Klart för hela planen

- [x] Inga utgångna rader samlas i `npc_working_memory` eller `npc_memories`, och varje NPC har ett tak.
- [x] Schemat har ett versionsnummer och inga fel sväljs tyst.
- [x] Databasen avvisar ogiltiga nivåer, vikter och synligheter.
- [x] Konto-, spärr- och sparfiler kan inte bli halvskrivna.
- [x] Postgres- och persistenslagren har tester som körs i CI.
- [x] 0 varningar, alla tester gröna, och fyndlistan uppdaterad med status.
