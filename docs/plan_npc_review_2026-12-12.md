# Plan: NPC-granskning och förbättringar

Datum: 2026-12-12
Status: 2026-12-12 12:45. A–I, J–L, S6 och S3 genomförda, committade och pushade; rummets händelser och personliga emotes (avsnitt 7) också. 476 tester gröna, 21 hoppade över (Postgres). Provat live med boten mot Lily och Tom. G krävde ingen ändring: `NpcCapabilities.Humanoid` innehåller redan `CanFlee`.
Utgångspunkt: `World/Rooms/Homes/m/mats/lily.cs`, jämförd med `World/std/living*.cs`, `World/npcs/villager_tom.cs` och gränssnitten i `Mud/AI/INpcNeedStore.cs`, `INpcGoalStore.cs`.
Metod: enbart kodläsning. Inga tester eller spelkörningar har gjorts.

## 1. Sammanfattning

Motorn (engagemang, mål, planer, vägsökning, blockeringsdetektering) är i grunden sund. Lily själv har tre verkliga fel: hon spawnas aldrig, viskningsfunktionen kan inte fungera, och testvärden är kvar. Dessutom finns generella svagheter i NPC-koden (klockor, `Contains`-matchning, `async void`, ingen skyddslogik mot monster).

## 2. Funna problem

### Fel
| ID | Problem | Plats |
|----|---------|-------|
| F1 | Ingen `ISpawner` skapar Lily. Bara Tom nämner henne. `save/world.json` och `llm_debug.log` saknar henne. Filen ligger i en wizards hemkatalog. | `lily.cs`, `farmhouse.cs` |
| F2 | Viskning hittar spelare via `"players/"` i objekt-ID. Riktiga ID:n är `std/player.cs#000001`, så villkoret matchar aldrig. Repliker är fem hårdkodade flirtiga rader till valfri spelare. Chans 2 % per sekund, kommentaren säger 1 %. | `lily.cs` ca rad 317–362 |
| F3 | Testvärden kvar: `DwellDuration (10,30)` ("reduced for testing"), även hos Tom. Standard är 300–600. `WanderChance` 40 (Lily) och 50 (Tom) ger rastlöst beteende. | `lily.cs`, `villager_tom.cs` |
| F4 | Två klockor: `DateTime.UtcNow` för cooldowns, engagemang och paus, men `ctx.World.Now` för dwell. Svårtestat. | `living.*.cs`, `lily.cs` |

### Svagheter
| ID | Problem | Plats |
|----|---------|-------|
| S1 | Frågor och nyckelord matchas med `Contains` ("who" i "whom", "tom" i "tomato"). `MentionsPhrase` (hela ord) finns men används inte. | `living.events.cs` rad 183, `lily.cs`, `villager_tom.cs` |
| S2 | Ambient-emote anropar LLM direkt utan cooldown, trace eller LLM-logg. Verbfilter via substring. | `lily.cs` `TryAmbientEmoteAsync` |
| S3 | `async void` utanför spelloopen delar tillstånd (`_pendingLlmEvent`, `_engagedWith`) utan lås. | `TryWander`, `ProcessPendingLlmEvent`, `ProcessAutonomousGoalThink`, Lilys metoder |
| S4 | `HasOthersInRoom` räknar alla levande, även katten. | `lily.cs` |
| S5 | Ingen `CanFlee` och `IsHurt` är bara HP ≤ 50 %. NPC:er kan vandra in i ängen med aggressiv goblin. | `lily.cs`, `villager_tom.cs`, `living.goals.cs` |
| S6 | Svar som innehåller "ignores"/"doesn't react" tolkas som "ingen reaktion" och slängs. Fel loggas bara på Debug. | `living.events.cs` rad 350, 385 |
| S7 | Lily och Tom delar nästan identisk kod (reaktionsinstruktioner, nyckelord, patrull). | `lily.cs`, `villager_tom.cs` |
| S8 | Inga tester för NPC-beteende i Lily/Tom-nivå (engagemang, patrull, viskning). | `JitRealm.Tests` |

### Fungerar
- `IHasDefaultNeeds.GetPlanTemplateForGoal` används av `AdvancePlanAsync`; Lilys mall är inte död kod.
- Nyckelplatser matchar rummen: "inn" → The Sleepy Dragon Inn (alias), "post office", "general store".
- Konversation går före målpursuit; NPC-till-NPC-tak; blockeringsdetektering; automatisk vägsökning.

## 3. Åtgärder

Prioritet: A–D först (små, rättar det trasiga), sedan E–G, därefter H–I.

### A. Spawna Lily och flytta filen (F1) – liten
1. Flytta `World/Rooms/Homes/m/mats/lily.cs` till `World/npcs/lily.cs` (wizardkatalogen är fel plats för en spelvärlds-NPC).
2. Gör `farmhouse.cs` till `ISpawner` med `["npcs/lily.cs"] = 1` (sökvägen med `.cs`).
3. Kontrollera att nyckelplatserna fortfarande matchar, att `GetPlanTemplateForGoal`-planen går att köra och att `RealWorldCompileTests` är gröna.
Verifiering: starta en testserver, gå till gården, `where lily`, `trace lily`.

### B. Viskningen (F2) – liten till medel
1. Hitta spelare med `ctx.World.GetObject<IPlayer>(id)` istället för ID-text.
2. Alternativ att välja: (a) ta bort funktionen helt, (b) låt LLM skriva repliken i karaktär, högst en gång per spelare och session, i samma flöde som övriga LLM-anrop.
3. Ta bort de fem hårdkodade flirtiga replikerna oavsett alternativ.
4. Rätta chansen så att kod och kommentar stämmer.
**Beslut (Mats, 2026-12-12): alternativ (b).** LLM skriver replikerna i karaktär.

### C. Riktiga värden (F3) – liten
1. `DwellDuration => (300, 600)` för Lily och Tom (eller ta bort överstyrningen så standarden gäller).
2. `WanderChance` 2–5 för patrullerande NPC:er.
3. Ta bort kommentarerna om testvärden.
Obs: för att prova patrullen snabbt vid test, använd tillfälligt en testkopia, inte checkad kod.

### D. Matcha hela ord (S1) – liten
1. Byt `Contains` mot `MentionsPhrase` i frågedetekteringen (`living.events.cs`) och i nyckelordsmatchningen hos Lily och Tom.
2. Lägg till enhetstester för "whom", "tomato", "start".

### E. En klocka (F4) – medel
1. Inför en hjälpare i `LivingBase` som läser spelklockan (`ctx.World.Now`) och ersätt `DateTime.UtcNow` i `living*.cs` och `lily.cs`.
2. Fält som `[KeepOnReload]` DateTime ska fortsatt överleva omladdning.
3. Kontrollera att befintliga NPC-tester (`NpcHeartbeatTests`, `NpcChatterTests`) fortfarande går igenom.

### F. Ambient-emote via vanliga vägen (S2, S4) – medel
1. Flytta ambient-emote in i basklassen, så att den delar cooldown, `trace` och LLM-logg med övriga anrop.
2. Räkna bara spelare (inte NPC:er) som publik.
3. Ersätt substringfilter med ordgränsmatchning.

### G. Säkerhet för NPC:er (S5) – medel
1. Ge Lily och Tom `CanFlee`.
2. Låt patrull och slumpvandring undvika rum med aggressiva monster (kräver en säker fråga i sandlådan; `ISandboxedWorldAccess` har idag ingen sådan, så driverändring kan behövas).
**Beslut (Mats, 2026-12-12): ge Lily och Tom `CanFlee`.** Rumsundvikande införs inte; punkt 2 utgår och ingen driverändring behövs.

### H. Tester (S8) – medel
Nya tester för: viskning (rätt mottagare), patrull (dwell, nästa plats), nyckelordsmatchning, engagemang och spawn av Lily. Testprojektet kompilerar `World/std`, men typerna skiljer sig från runtime; testa via driverns gränssnitt och state-store.

### I. Gemensam kod (S7) – större
Flytta delade reaktionsinstruktioner och nyckelordshjälpare från Lily/Tom till basklassen. Görs efter D–F så att samma kod inte flyttas två gånger.

### Övrigt (ingår inte i A–I)
- S3 (`async void`): genomförd som egen plan, se [plan_async_void_2026-12-12.md](plan_async_void_2026-12-12.md).
- S6: genomförd. "Ingen reaktion" gäller bara när hela svaret säger det (`IsNoReaction`).

## 4. Ordning och beroenden

1. A, C, D (oberoende, snabba)
2. B (kräver beslut)
3. E, F (E före F)
4. G (kan kräva driverändring)
5. H efter varje steg som ändrar beteende, I sist

## 5. Genomförande

- Ändra bara det Mats godkänner.
- Bygg bara när servern är stoppad; håll reda på PID.
- Efter varje steg: `dotnet test JitRealm.Tests`, kontrollera att `World/` kompilerar, och prova i en isolerad testserver.
- Commit och push endast när Mats ber om det. Inga `Co-Authored-By`-rader.

## 6. Fortsättning (2026-12-12)

- J: IdleEmote i living.ambient.cs; katt, goblin, värdshusvärd, handlare, posthållare och smed använder den (bara när en spelare ser det).
- K: Tom använder AmbientEmoteAsync (1 % per sekund, modellen skriver, hans egna rader som reserv).
- L: blacksmith granskad (samma idle-mönster, nu delad). barrow_wight och wolf är rena. Monster attackerar bara spelare, så punkt S5 var onödig.

## 7. Rummets händelser och emotes (2026-12-12)

Tillkom efter granskningen, på Mats begäran: allt en spelare gör "i spelet" ska ge livings i rummet en händelse så att de kan reagera.

**Händelser (`Mud/AI/RoomEvents.cs`, `Mud/Commands/ObservedActions.cs`)**
- `RoomEvents.BroadcastAsync` skickar en `RoomEvent` till alla `IRoomObserver` i rummet utom den som gjorde något. `ILlmNpc` ärver `IRoomObserver`; en non-LLM-living kan implementera det direkt men inget gör det än.
- `ObservedActions` är en tillåtelselista med bara spelhandlingar: `look`, `examine`, `read`, `consider`, `inventory`, `equipment`, `equip`, `unequip`, `eat`, `drink`, `flee`, `exchange`, `whisper` (utan innehåll), samt lokala kommandon från rum och föremål (`buy`, `sell`, `quest`, `spells`, `cast`). Meta- och wizardkommandon (`save`, `load`, `goto`, `score`, `who`, `help`, `time`, `colors`, `password`) ger ingen händelse. Ett nytt kommando är tyst tills det läggs till i listan.
- Ett kommando riktat mot något som inte finns (`examine dragon`) skickas inte. `look around` och `look at X` formuleras rätt.
- Strid (`kill`, `attack`) ger en Combat-händelse och dödsfall en Death-händelse (`CombatRewards.HandleDeath`).
- `say`, `go`, `get`, `drop` och `give` skickade redan egna händelser och dubbleras inte.

**NPC:ernas reaktion (`World/std/living.events.cs`)**
- En handling som inte riktas till NPC:n fångar dess uppmärksamhet med `AmbientReactionChance` (0,2) och minst `AmbientReactionCooldownSeconds` (30) mellan reaktionerna. Då behandlas den som en ankomst: svaras bara om NPC:n inte är ensam. `Speech` och `Departure` räknas inte.
- Utlöses en sådan reaktion skrivs en `AMBIENT:`-rad i `llm_debug.log` (`WorldLog.Note`).
- Death behandlas som riktad, som Combat och ItemGiven.

**Emotes som nämner någon (`Mud/Commands/Social/Mentions.cs`)**
- `emote` och de färdiga socialerna med mål (`smile Lily`) matchar namn och alias för spelare och livings i rummet, som hela ord, med eller utan "'s".
- Den som nämns ser texten som riktad mot sig ("Mats pinches your butt."); alla andra ser den som skriven ("Mats pinches Lily's butt."). Spelare får egna `Notice`-rader; när ingen nämns går det som förut som en `Emote`-rad.
- En NPC som nämns får "you"-versionen som riktad händelse (`Target` satt) och prompten kräver en reaktion: ett kort emote, och en kort replik om den vill ("Detta görs TILL DIG. Du MÅSTE reagera…").

**Begränsningar**
- Ersättningen är ren textersättning: "Lily" blir "you", "Lily's" blir "your". "Mats thinks Lily is fun" blir "thinks you is fun" och "tips a hat to Lily and wishes her well" blir "to you and wishes her".
- Upprepningsspärren (`BLOCKED_EMOTE_REPEAT`) tystar en NPC:s emote när den liknar den förra; repliken kommer ändå fram.
- Non-LLM-livings tar emot händelser via `IRoomObserver` men reagerar inte.
- Siffrorna 20 % och 30 s är ett förslag, inte något Mats har fastställt.

**Tester:** `RoomObservationTests` och två tester i `GameServerLoopThreadTests` (handlingar över telnet; emotes med tre spelare och en Lily-lik NPC).
