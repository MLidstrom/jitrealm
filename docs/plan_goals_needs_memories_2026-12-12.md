# Plan: Granskning av goals, needs och memories

Datum: 2026-12-12
Status: 2026-12-12 13:48. A–H, J och L genomförda, committade och pushade (senast 617257f; 539 tester gröna inklusive Postgres). I: räknat, bara nio föräldralösa spelarrader raderades i databasen; ingen automatisk rensning byggd. K följde med varje steg. Inget kvar i planen.
Metod: kodläsning av `Mud/AI/` (lagring, minnessystem, kampanjregler, mål och planer, evaluatorer, kunskapsbas), `Mud/MudContext.cs` (goal-, need- och minnesmetoderna och `BuildNpcContextAsync`), `World/std/living.goals.cs`, `living.cs` och de tester som finns. De 24 Postgres-testerna kördes i dag mot egna tillfälliga databaser (de skapas och tas bort av `PostgresFixture`; databasen som servern använder rördes inte): alla gick igenom. Inget av felen nedan är provkört i spelet; varje punkt anger var i koden den syns. Där något bara är misstänkt står det "att verifiera".

## 1. Sammanfattning

Lagringslagret fungerar: scheman, migrationer, gränsvärden (nivå 1–5, importance 1–100), retention, rensning, gräns per NPC, upsert och återkallning mot Postgres med pgvector klarar sina tester. Felen sitter i logiken ovanpå: vilka händelser som blir minnen, hur planer avslutas, vad som händer när ett mål sätts om, vilka förvalda mål och behov som tillämpas, och hur minnen rangordnas vid återkallning.

Allvarligast, i den ordning de bör tas:
1. **F1** Åskådare får minne av strid och gåvor som gällde någon annan. Sedan rummets händelser infördes (`kill` skickar Combat till alla i rummet) skriver varje NPC som står bredvid "Was attacked by Mats", 80 i vikt och 90 dagars livslängd.
2. **F2** En plan med ett blockerat eller överhoppat sista steg kan aldrig avslutas, och NPC:n trampar på det steget.
3. **F3** Om modellen skriver `[goal:typ]` för ett mål som redan finns raderas planen och vikten återställs.
4. **F4** Ändrar man `DefaultNeeds` eller målet i källkoden får befintliga NPC:er inte ändringen.
5. **F5** Köade minnesskrivningar går förlorade när servern stängs.

## 2. Funna problem

### Fel (bekräftade i koden)

| # | Problem | Var |
|---|---------|-----|
| F1 | Kampanjreglerna skriver minne för **alla** observatörer i rummet. `Combat` blir "Was attacked by X" och `ItemGiven` blir "Received Y from X" hos alla NPC:er som ser det, inte bara målet. Regeln ser inte på `Target`. | `MemoryPromotionRules.cs:43-59` |
| F2 | `GoalPlan.SkipCurrentStep()` gör ingenting på sista steget (returnerar false, `CurrentStep` kvar) och räknar aldrig ett överhoppat steg som klart. En evaluator som svarar Blocked på sista steget hoppar över det varje tick utan effekt. Hoppas ett mellansteg över går planen tillbaka till det när övriga är klara, och det blockeras igen. Målet rensas aldrig. | `GoalPlan.cs:54-100`, `MudContext.cs:950-981`, `living.goals.cs:181-184` |
| F3 | `[goal:typ]` för ett mål som redan finns skriver över raden med `Params = {}` och importance 50. Pågående plan och eget prioritetsvärde (urgent, background, förvalt) försvinner. Samma sak i `SetGoalAsync`. | `NpcCommandExecutor.Goals.cs:89-96`, `MudContext.cs:856-865`, `PostgresNpcGoalStore.cs:19-28` |
| F4 | Förvalda behov och mål läggs bara till om de saknas. Ändrad nivå, ändrad vikt, ändrat mål eller borttaget behov i koden når aldrig befintliga NPC:er, tvärtemot regeln i CLAUDE.md om att ändringar i filen ska gälla. Förvalda mål skapas dessutom på två ställen med olika logik (`living.cs` vid `OnLoad`, `MudContext.cs:525` första gången en prompt byggs, och `RestoreDefaultGoalIfNeededAsync`). | `living.cs:325-392`, `MudContext.cs:525-554`, `NpcCommandExecutor.Goals.cs:105-159` |
| F5 | `DisposeAsync` avbryter skrivkön (`_cts.Cancel()`) innan den tömts, så minnen och arbetsminne som ligger i kön vid nedstängning skrivs aldrig. | `NpcMemorySystem.cs:292-311` |
| F6 | Återkallning med embeddings tar de närmaste `topK` bland de 500 senaste, utan hänsyn till vikt eller ålder och utan lägsta likhet, så ovidkommande minnen kommer alltid med. Minnen vars embedding blev null (modellen otillgänglig vid skrivning) hittas aldrig i semantiskt läge. Kunskapsbasen har samma två brister, och dessutom krävs överlappande tagg även i semantiskt läge, så en post utan rummets taggar syns inte vilken likhet den än har. | `PostgresNpcMemoryStore.cs:114-127`, `PostgresWorldKnowledgeBase.cs:131-137,165-176` |
| F7 | Sorteringar utan avgörande nyckel: `ORDER BY importance` för mål och `ORDER BY level` för behov. Vid lika värden är "högsta prioritet" och "översta behovet" slumpmässigt, och därmed vilket mål som härleds. | `PostgresNpcGoalStore.cs:44-61`, `PostgresNpcNeedStore.cs:42-50` |
| F8 | Har en NPC inga mål härleds ett mål ur översta behovet **innan** förvalt mål hunnit skapas, så vilket det blir beror på i vilken ordning anropen kommer. Ett härlett mål som avslutas härleds om direkt vid nästa tick (behovet blir aldrig klart), utan paus eller historik. | `living.goals.cs:64-69,114-131` |
| F9 | `ReachRoomEvaluator` och `FindRoomByName` matchar bara rummets namn och id, inte `Aliases`, medan patrulleringen i `living.wander.cs` använder alias. `FindRoomByName` söker bara bland redan laddade rum. `ExtractTargetRoom` tar första mönstret i listan, inte det som står först i texten, och reservvägen för enordssteg kan aldrig nås (steget måste redan innehålla ett nyckelord). | `GoalEvaluator.cs:132-244` |

### Följder av rummets händelser (mina ändringar i dag)

| # | Problem | Var |
|---|---------|-----|
| F10 | Varje observerad handling skriver en rad i `npc_working_memory` för varje NPC i rummet, även när NPC:n inte reagerar och även vid identiska upprepningar. Skrivningen har ingen takt och ingen avdubblering; kön tappar äldst vid 1000. Prompten visar bara de 10 senaste i 10 minuter, så mycket skrivs i onödan. | `living.events.cs` (`RecordWorkingMemoryAsync`), `MudContext.cs:758-780` |
| F11 | En emote riktad mot en NPC ("pats you on the shoulder") och andra handlingar blir aldrig långtidsminne, bara arbetsminne i 10 minuter. NPC:n minns inte nästa dag att Botolf bjöd på en blomma. Reglerna känner bara gåva, strid, dödsfall och tal. | `MemoryPromotionRules.cs:41-69` |
| F1 (förvärrad) | Se F1: `KillCommand` och `MudContext.Attack` skickar nu Combat till alla i rummet, vilket utlöser det felaktiga minnet hos åskådare. | `Mud/Commands/Combat/KillCommand.cs`, `MudContext.cs` |

### Svagheter

| # | Problem | Var |
|---|---------|-----|
| S1 | Rader i `npc_goals`, `npc_needs` och `npc_memories` för instanser som inte finns längre rensas aldrig. Monster som återföds eller spawnas om får nya id. `PlayerBase` ärver `LivingBase`, så spelare kan få en `survive`-rad per inloggning. Att verifiera med en räkning i databasen. | `living.cs:325-357`, `PostgresNpcNeedStore.cs` |
| S2 | Planuppdateringar läser alla mål, ändrar och skriver tillbaka (`GetAllAsync` + `UpdateParamsAsync`) med `await` emellan. Två uppdateringar av samma mål (autonom tick och en reaktion på en händelse) kan förlora den ena. Spelloopen kör på en tråd, men `await` släpper in andra. | `MudContext.cs:916-1002`, `NpcCommandExecutor.Goals.cs:217,259` |
| S3 | `ApplyDefaultNeedsIfNeeded` och `ApplyDefaultGoalsIfNeeded` anropar databasen för **varje** levande i `OnLoad`, och en ändring i `std/` laddar om alla. Det blir en skur av anrop vid varje omkompilering. | `living.cs:299-392` |
| S4 | `SetNeedAsync` har nivå 1 som standard och begränsar bara nedåt (`Math.Max(1, level)`); ett anrop utan nivå blir ett Survival-behov. Lagret rättar nivå över 5 med varning. | `MudContext.cs:1006-1022` |
| S5 | Målets `Status` är alltid "active". Fältet och filtren i koden används inte. | `INpcGoalStore.cs`, `living.goals.cs:59` |
| S6 | Dokumentationen stämmer inte med koden: CLAUDE.md nämner katt med behoven hunt/rest och många NPC-exempel, men bara Lily och Tom implementerar `IHasDefaultGoal`/`IHasDefaultNeeds`. Det står också att evaluatorerna matchar rumsalias. | `World/npcs/`, CLAUDE.md |
| S7 | Testtäckning: databaslagret har tester som hoppas över utan `JITREALM_TEST_PG`. Det finns inga tester för kampanjreglerna (F1), planavslut med överhoppade steg (F2), omsättning av ett befintligt mål (F3), nedstängning med fylld kö (F5), rangordning vid återkallning (F6) eller härledning av mål (F8). | `JitRealm.Tests/` |

### Fungerar

- **Lagring:** upsert, hämtning, rensning, gräns per NPC, retention och rensning av utgångna rader. Gränsvärden (behov 1–5, vikt 1–100) och kontroll av kunskapsbasens synlighet finns som databaskrav. Migrationerna körs en gång var i egen transaktion.
- **Markup:** `[goal:...]`, `[plan:...]`, `[step:...]` valideras. Platshållare ("step1|step2|step3"), "survive" och text kopierad från prompten avvisas. `[goal:clear]` och `[goal:done]` återställer förvalt mål med planmall.
- **Evaluatorer:** Complete, Blocked, InProgress och NotApplicable testas. Automatisk vägsökning ("go to X") fungerar via `PATHING_D` när rummet är laddat.
- **Minnen:** egna repliker (`own_dialog`), tal, gåvor, strid och dödsfall skrivs för spelare som aktör. Retention per sort och rensning vid start och med intervall fungerar. Anslutningssträngen maskeras i loggen.

## 3. Åtgärder

Storlek: liten (någon timme), medel (en halv dag), stor (längre).

### A. Rätt åskådarminne (F1, delvis F11) – liten
Genomförd. `RoomEvent.TargetId` (satt av `kill`, `give`, `MudContext.Attack` och NPC:ernas attack) avgör vem som är målet; saknas id matchas namnet exakt. Åskådare får `witnessed_combat` (vikt 40, `WitnessedCombatDays` = 7); gåvor minns bara mottagaren.

`TryCreateObserverMemory` ska bara skriva "Was attacked by" och "Received … from" för den som är målet (`Target` matchar NPC:ns namn eller alias, eller id). Åskådare får i stället `witnessed_combat` med lägre vikt och kort livslängd (ny retention-inställning och ett nytt fall i `MemoryRetentionSettings.ExpiresAt`). Test: tre livings i ett rum, bara målet får "Was attacked by".

### B. Planer som går att avsluta (F2) – liten
Genomförd. `GoalPlan.SkippedSteps` lagras i `params.plan.skippedSteps`; att hoppa över sista steget avslutar planen, och ett överhoppat steg besöks inte igen.

Låt `GoalPlan` hålla en egen mängd `SkippedSteps`. Ett överhoppat steg räknas som avslutat för att planen ska bli klar, men syns som överhoppat i sammanfattningen. `SkipCurrentStep` på sista steget avslutar planen. När ett steg hoppas över går planen vidare i stället för att gå tillbaka till det. Ingen ny databaskolumn behövs: mängden ligger i `params.plan` och äldre planer läses som utan överhoppade steg. Tester: skippa sista steget, skippa mellansteg, blockerat sista steg via evaluator.

### C. Bevara mål som sätts om (F3) – liten
Genomförd i `SetGoalFromMarkupAsync` (behåller plan, vikt och, om inget nytt anges, målperson) och `MudContext.SetGoalAsync` (behåller plan).

`[goal:typ]` och `SetGoalAsync` för ett mål som redan finns ska bara uppdatera mål (target, status) och behålla `Params` och `Importance`, om inte anroparen anger vikten. Gör det i lagret (`UpsertAsync` med `ON CONFLICT` som inte rör `params` när ingen ny plan skickas) eller genom att läsa först. Test: sätt om ett mål med plan, planen finns kvar.

### D. En väg för förvalda behov och mål (F4, F8, S3) – medel
Samla all tillämpning av `IHasDefaultNeeds`/`IHasDefaultGoal` på ett ställe. Förvalda behov och mål ska **synkas** mot källan: nivå, vikt och mål följer koden, och behov som tagits bort från koden tas bort (men inte det som en wizard eller modellen satt, se nedan om märkning). Förvalt mål går före härlett; härledning bara om inget förvalt mål finns, med en paus (en inställning, förslag 5 minuter) efter att ett härlett mål avslutats. Synkningen sker vid första laddning efter ändring, inte vid varje `OnLoad` (jämför med en hash av förvalda värden i tillståndet). Beslut behövs: hur märks vad som kommer från koden respektive från en wizard eller modellen (förslag: ett fält `source` i `params`).

### E. Töm köerna vid nedstängning (F5) – liten
Genomförd. `DisposeAsync` stänger köerna, väntar högst `ShutdownDrainTimeout` (5 s) och avbryter först därefter.

`DisposeAsync` ska stänga köerna (`TryComplete`), vänta på att skrivarna tömmer dem (med en tidsgräns, förslag 5 s) och först därefter avbryta. Tester: lägg 50 skrivningar i kön, stäng, kontrollera att alla finns.

### F. Bättre återkallning (F6, F7) – medel
- Rangordna minnen och kunskapsposter på en poäng av likhet, vikt och ålder (förslag: likhet 0,6, vikt 0,25, färskhet 0,15) och lägg på en lägsta likhet. Mått och gräns görs till inställningar under `Memory`.
- Poster utan embedding tas med via vikt och färskhet i stället för att utelämnas. Ett kommando (`kb`/`--seed-kb`-variant) kan fylla på embeddings i efterhand.
- Taggfilter i kunskapsbasen blir en förstärkning (poäng), inte ett krav, så att allmän kunskap utan rummets taggar kan hittas.
- Avgörande nyckel i alla sorteringar (F7): `importance, updated_at DESC, goal_type` och `level, need_type`.
Beslut behövs: vikterna och gränsen. Mät mot riktiga frågor (Lilys och Toms prompter) innan de låses.

### G. Rummets händelser och arbetsminne (F10, F11) – medel
- Skriv inte arbetsminne för handlingar NPC:n inte reagerar på; skriv det när NPC:n tar emot en riktad händelse eller faktiskt reagerar (ambient-utlösning).
- Slå ihop identiska rader inom en minut ("Botolf looks at young woman" ×5 blir en rad med antal).
- Ny sort `interaction` i `MemoryPromotionRules` för emotes riktade mot NPC:n (vikt 40, retention 7 dagar), så NPC:n minns det nästa dag. Beslut behövs: ska det gälla alla riktade emotes eller bara de som utlöste en reaktion?

### H. Evaluatorer med alias (F9) – liten
`ReachRoomEvaluator` och `FindRoomByName` ska matcha rummets `Aliases` (samma hjälpare som `living.wander.cs`), välja det mönster som står först i texten och ta bort den döda reservvägen. Föreslå en laddning av målrummet när det inte är laddat.

### I. Städning av föräldralösa rader (S1) – liten till medel
Räkna först (en fråga mot databasen). Rensa sedan mål, behov och minnen vars `npc_id` inte finns i världen, vid start och med intervall tillsammans med övrig rensning. Spelare ska inte få `survive`-rader: hoppa över `IPlayer` i `ApplyDefaultNeedsIfNeeded`.

### J. Atomiska planuppdateringar (S2) – liten
Ersätt läs-ändra-skriv med en uppdatering i databasen som slår ihop `params` (`jsonb ||`) eller med ett versionsfält som avvisar en gammal skrivning.

### K. Tester (S7) – medel, löpande
Lägg tester för A–J i samma ändringar. Kampanjreglerna, planlogiken, härledning och synkning behöver inte Postgres (de använder `InMemoryNpcMemory`), så de körs alltid. Återkallningens rangordning och nedstängningen testas mot Postgres.

### L. Dokumentation (S6, S4, S5) – liten
Rätta CLAUDE.md (vilka NPC:er som har mål och behov, att evaluatorerna matchar alias först efter H, kampanjreglerna efter A och G). Ta bort `Status` som fält eller använd det. `SetNeedAsync` får tydlig standardnivå (3) och klampar uppåt.

## 4. Ordning och beroenden

1. A, B, C, E (oberoende, snabba, åtgärdar de allvarligaste felen)
2. H, J, L (små)
3. D (före F, eftersom F ändrar vad som läses; kräver beslut)
4. F (kräver beslut om vikter; mät först)
5. G, I (efter A)
6. K följer med varje steg

## 5. Genomförande

- Ändra bara det Mats godkänner.
- Bygg bara när servern är stoppad; håll reda på PID.
- Efter varje steg: `dotnet test JitRealm.Tests`, och kör Postgres-testerna mot en tillfällig databas (`JITREALM_TEST_PG` mot `postgres`-databasen på servern; testerna skapar och tar bort egna databaser).
- Prova i spelet med boten och `DebugEnabled` på efter steg som ändrar NPC:ernas beteende (A, D, F, G).
- Commit och push endast när Mats ber om det. Inga `Co-Authored-By`-rader.

## 6. Beslut som behövs

1. **D:** hur ska förvalda mål och behov skiljas från sådana en wizard eller modellen satt (fält `source`)?
2. **D:** pausen innan ett avslutat härlett mål härleds om, och om förvalt mål alltid ska gå före.
3. **F:** vikterna för likhet, vikt och färskhet, och lägsta likhet; om kunskapsbasens taggar ska bli en förstärkning i stället för ett krav.
4. **G:** ska alla riktade emotes bli långtidsminne, eller bara de som NPC:n reagerade på, och med vilken livslängd?

## 7. Genomfört enligt besluten (D, F, G)

1. **D:** `NpcDefaults` synkar behov och förvalt mål mot koden, märkta med `source` (`code`, `wizard`, `llm`, `need`). Förvalt mål går före härlett; paus 300 s (`DerivedGoalPauseSeconds`) efter ett avslutat härlett mål. Spelare får inga rader.
2. **F:** poäng av likhet 0,6, vikt 0,25, färskhet 0,15, lägsta likhet 0,45 (uppmätt: relaterat 0,68-0,77, löst relaterat 0,46-0,55, orelaterat 0,32-0,51), inställningar under `Memory.Recall`. Poster utan embedding tas med. Kunskapsbasens taggar förstärker bara vid sökning på mening. Avgörande nycklar i alla sorteringar. Kommandot `--backfill-embeddings` fyller på embeddings i efterhand (`EmbeddingBackfill.cs`).
3. **G:** arbetsminne skrivs bara för riktade händelser och för sådant som fångar NPC:ns uppmärksamhet; samma rad inom en minut skrivs en gång (utan antal, upprepningar släpps). Ny minnessort `interaction` (vikt 40, 7 dagar) för riktade emotes som NPC:n reagerade på.
