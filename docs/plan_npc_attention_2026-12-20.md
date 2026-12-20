# Plan: NPC:er som tystnar när ingen ger dem uppmärksamhet

**Skapad:** 2026-12-20
**Status:** Genomförd 2026-12-20 i `0e7ea8f` (uppmärksamhet) och `eae9a5c` (köp och uppdrag). Besluten i avsnitt 8 togs med mina rekommendationer. Ändrat mot planen: köp, sälj och uppdrag räknas som uppmärksamhet (butikernas och Marens `ctx.Act` pekar ut handlaren); en spelare som redan står i rummet efter en serverstart får ett öppningsinitiativ (avsnitt 9 sa motsatsen); postkontoret (`mail`, i drivern) är inte täckt. Inte gjort: livetestet i spelet (avsnitt 10, punkt 5). Släktskap (`IHasRelations`) och skydd i regn och natt kom till efteråt och beskrivs i `ROADMAP.md`.
**Underlag:** Läsning av `World/std/living.cs`, `living.ambient.cs`, `living.events.cs`, `living.engagement.cs`, `living.goals.cs` (början), `World/npcs/lily.cs`, `villager_tom.cs` och de ställen där `IdleEmote` anropas (blacksmith, cat, goblin, hollow_keeper, innkeeper, postmaster, shopkeeper). Jag har inte läst `CallLlmForGoalAsync`, `ExecuteLlmResponseAsync`, `ObservedActions`, `AwayStatus` och hållningskoden (sit/sleep) i detalj, och inte `buy`/`sell`-kommandona i `shop.cs`. De ställen som rör dem står som "kontrolleras vid bygget".

---

## 1. Problemet

En NPC som gör en liten gest eller säger något, och som inte får något gehör, ska inte fortsätta. Idag fortsätter den. Lily var det tydligaste exemplet: hon gjorde en gest efter i princip varje svar hon gav, och Tom, katten, smeden och de andra gör små gester så länge någon spelare står i rummet, även om spelaren bara står där och inte gör något.

Målet är att en NPC märker om den får uppmärksamhet. Utan uppmärksamhet håller den tyst och stilla mot rummet. Med uppmärksamhet är den som den är idag.

## 2. Hur det fungerar idag

Det som en NPC gör **av sig själv** (alltså inte som svar på något) kommer från fem ställen:

| Källa | Var | Villkor idag |
|---|---|---|
| Tomgångsgest, NPC utan LLM | `IdleEmote` i `living.ambient.cs`, anropas från `Heartbeat` i sju NPC-filer | Slump per hjärtslag (3–5 %), minst en spelare i rummet, 30 s paus |
| Tomgångsgest, NPC med LLM | `AmbientEmoteAsync` i `living.ambient.cs`, anropas från Toms och Lilys `Heartbeat` | Tom: 1 % per hjärtslag. Lily: 25 % efter varje svar hon gav (min ändring 2026-12-20, ocommittad). Båda: minst en spelare i rummet, 30 s paus |
| Viskning | `TryWhisperToPlayer` i `lily.cs` | 1 % per hjärtslag inom 2 minuter efter en interaktion, en gång per spelare och halvtimme |
| Hälsning och reaktion på något spelaren gör | `QueueLlmEvent` och `ProcessPendingLlmEventAsync` i `living.events.cs` | Ankomst ger en hälsning om NPC:n inte är ensam. Handlingar som inte är riktade mot NPC:n fångar dess intresse med `AmbientReactionChance` (0,2) och 30 s mellanrum |
| Målstyrt tal och gester | `PursueGoalAsync` i `living.goals.cs` | Var 10:e sekund när NPC:n är sysslolös, 30 s paus efter ett samtal. Modellen får tala och göra gester fritt |

Det finns redan ett begrepp som liknar det jag vill ha: **engagemang** (`IsEngagedWith`, `living.engagement.cs`). Det betyder "jag pratar just nu med den här spelaren" och gäller 60 sekunder efter senaste svaret. Det räcker inte som underlag: det styr bara vem som får svar, inte om NPC:n får börja prata. Det sätts först när NPC:n har svarat, och en spelare som aldrig säger något får aldrig engagemang. Jag föreslår därför ett eget, fristående begrepp, **uppmärksamhet**, och låter engagemanget vara som det är.

Sedan finns `HasPlayersInRoom` som "publik": alla levande spelare i rummet räknas, även den som är afk eller sover. Det är en lucka som den här planen också täpper till.

## 3. Idén

NPC:n håller reda på **när en spelare senast riktade sig till den**. Det är uppmärksamhet. Allt NPC:n gör av eget initiativ kallas här ett **initiativ**, och det kräver uppmärksamhet.

**Tre regler:**

1. **Uppmärksam:** en spelare har riktat sig till NPC:n de senaste `AttentionSeconds` (förslag 180 s). Då får NPC:n ta initiativ som idag (gester, viskning, målstyrt tal), med de pauser som redan finns.
2. **Öppningsinitiativ:** när en ny spelare kommer in i rummet får NPC:n ta **ett** initiativ, även utan uppmärksamhet. Det är en hälsning eller en gest. Det är det som får en spelare att märka att NPC:n lever. Om spelaren inte svarar förbrukas det, och NPC:n tiger tills någon riktar sig till den.
3. **Tystnad:** annars tar NPC:n inga initiativ mot rummet. Den går kvar, vandrar, vaktar och fortsätter med sina mål, men den talar inte och gör inga gester som bara är till för publiken.

Reglerna gäller initiativ. **Svar** är oförändrade: den som tilltalar en NPC får alltid svar enligt de regler som finns.

## 4. Vad räknas som uppmärksamhet

Uppmärksamhet är en spelares handling som riktar sig till just den här NPC:n. Det ska vara samma bedömning som NPC:n redan gör i `IsEventDirectedAtNpc`, så att det inte finns två definitioner:

- tal som riktar sig till den: `tell`, namn eller alias i texten, ensam med spelaren i rummet, pågående engagemang
- en gest eller social emote som nämner den (`smile Lily`)
- att ge den något
- att slåss mot den eller hjälpa den
- lokala kommandon i rummet som är riktade till en NPC (till exempel `buy` hos en butiksägare, `quest take` hos Maren, `mail` hos postmästaren): kontrolleras vid bygget om de skickar en händelse med `Target`, annars behövs en rad i varje lokalt kommando

Förslag som jag vill att du bestämmer om (avsnitt 8): att **titta på NPC:n** (`look lily`, `examine`, `consider`) räknas som uppmärksamhet.

Räknas **inte**: att spelaren kommer in i rummet (det är öppningsinitiativets fall), att spelaren pratar med någon annan, att spelaren gör något för sig själv, att en annan NPC pratar med den.

## 5. Vem räknas som publik

`HasPlayersInRoom` och `PlayersInRoom` räknar idag varje levande spelare. Ändringen:

- en spelare som är **afk** (`AwayStatus`) eller **sover** (hållningen från `sleep`) är ingen publik. Finns bara sådana i rummet tar NPC:n inget initiativ och öppningsinitiativet sparas till nästa som kommer. Kontrolleras vid bygget hur hållningen och afk läses från världskoden (`IPlayer`-egenskaper eller `State`).

## 6. Genomförande

### 6.1 Ny fil `World/std/living.attention.cs`

En `partial class LivingBase`, ungefär 80 rader, med:

- fält (alla `[KeepOnReload]`): `_lastAttentionAt`, `_openingBidsLeft`, `_lastAudience` (mängden spelarnamn som var i rummet vid förra kontrollen)
- `protected virtual double AttentionSeconds => 180.0;` och `protected virtual int OpeningBids => 1;` så att en NPC kan ändra sig
- `protected void NoteAttention()`: sätter `_lastAttentionAt = GameNow`
- `protected bool MayTakeInitiative(IMudContext ctx)`: returnerar sant om rummet har en publik och (NPC:n är uppmärksam, eller ett öppningsinitiativ finns kvar). Funktionen sköter också bokföringen av publiken: kommer en spelare in som inte fanns i `_lastAudience` fylls `_openingBidsLeft` på till `OpeningBids`, och `_lastAudience` uppdateras
- `protected bool TakeInitiative(IMudContext ctx)`: samma som `MayTakeInitiative`, men förbrukar ett öppningsinitiativ om NPC:n inte är uppmärksam. Det är den som anropas när NPC:n verkligen gör något

Att öppningsinitiativet går åt av **den som tar det** (inte av att tid går) är med flit: ett initiativ som inte blev av, till exempel för att slumpen sa nej, ska inte användas upp.

### 6.2 Uppmärksamheten noteras

I `Perceive` i `living.events.cs`. Den körs för **alla** livings, även utan LLM, så en butiksägare utan modell kan också bli uppmärksammad. Där finns redan `perception.Event` (händelsen) och `perception.IsOwn`. Om händelsen kommer från en spelare och `IsEventDirectedAtNpc` säger att den riktar sig till NPC:n anropas `NoteAttention()`. `IsEventDirectedAtNpc` ligger i samma klass och behöver bara göras tillgänglig för den vägen. Ordningen i `QueueLlmEvent` ändras inte.

### 6.3 Initiativen styrs

Allt som tar initiativ går genom en och samma grind. `TakeAmbientEmoteTurn()` i `living.ambient.cs` är redan den gemensamma punkten för gester (både `IdleEmote` och `AmbientEmoteAsync` anropar den), så den får anropa `TakeInitiative(ctx)` först. Det kräver att `ctx` skickas dit (idag har den ingen parameter).

- **Gester (`IdleEmote`, `AmbientEmoteAsync`):** via `TakeAmbientEmoteTurn`, ovan.
- **Viskning (Lily):** `TryWhisperToPlayer` anropar `TakeInitiative(ctx)` innan den ber modellen om något. Då sparas också ett LLM-anrop.
- **Hälsning och ambient reaktion:** i `ProcessPendingLlmEventAsync`, i grenen där en ankomst eller en ambient fångad händelse (`!isDirected`) bearbetas, anropas `TakeInitiative(ctx)`. Misslyckas den slängs händelsen precis som andra icke riktade händelser redan görs. Hälsningen till en ny spelare går alltså på öppningsinitiativet.
- **Målstyrt tal:** `PursueGoalAsync` anropar redan `ExecuteLlmResponseAsync` med `canSpeak` och `canEmote`. När det finns en publik men NPC:n inte får ta initiativ skickas båda som `false`, och prompten får en rad: "Ingen uppmärksammar dig: tala inte och gör inga gester, utför bara handlingen." Om publiken saknas ändras ingenting (NPC:n pratar ändå inte med någon). Kontrolleras vid bygget i `CallLlmForGoalAsync` hur parametrarna förs vidare.

### 6.4 Det som redan finns ändras inte

- Svar på tilltal: oförändrade.
- Engagemanget, `GoalPauseAfterConversationSeconds` och vandringens paus: oförändrade.
- Min ändring av Lily (25 % efter varje svar) står kvar tills du bestämt. Med uppmärksamhet kan den vara kvar som den är eller tas bort; den ger fortfarande en mindre pratig Lily mitt i ett samtal.

### 6.5 Dokumentation

Ett avsnitt i `CLAUDE.md` under "NPC Engagement System" (filen är gitignorad, så den uppdateras lokalt) och en rad i `docs/ROADMAP.md`.

## 7. Tester

Nya `JitRealm.Tests/NpcAttentionTests.cs` med `TestWorld` och `ManualClock`, efter mönstret i `CharacterNpcTests`. En NPC utan LLM (till exempel katten, med `IdleEmote`-chans 1,0 genom att anropa `Heartbeat` många gånger) och Lily med den LLM-ersättning testerna redan har:

1. Ny spelare kommer in: första gesten kommer (öppningsinitiativet).
2. Spelaren står kvar och säger inget: ingen mer gest, hur länge tiden än går.
3. Spelaren tilltalar NPC:n: gester kommer igen, med 30 s mellanrum.
4. 181 s efter senaste tilltalet tystnar NPC:n igen.
5. En spelare som är afk eller sover räknas inte som publik; ingen gest.
6. En ny spelare kommer in medan den första är kvar: öppningsinitiativet fylls på.
7. Svar på tilltal påverkas inte: en tilltalad NPC svarar som förut.
8. Målstyrt tal: med publik men utan uppmärksamhet körs målsteget utan tal och gest (modellsvaret med `say` och `emote` ignoreras).
9. Viskningen: Lily viskar inte till en spelare som inte har tilltalat henne.

Befintliga tester som antar att NPC:n gör något av sig själv ändras så att de först riktar sig till NPC:n. Det gäller säkert `AmbientEmotesComeAtLeastThirtySecondsApart` i `CharacterNpcTests.cs`.

Hela sviten ska vara grön före commit (idag 953 godkända, 0 fel, 31 hoppade över). Servern stoppas före bygget, som alltid.

## 8. Beslut som jag vill att du tar

| # | Fråga | Min rekommendation |
|---|---|---|
| 1 | Hur länge är en NPC "uppmärksam" efter att ha blivit tilltalad? | 180 sekunder |
| 2 | Hur många öppningsinitiativ får en ny spelare (en NPC som hälsar eller gör en gest innan någon har sagt något)? | 1. Noll gör världen helt stum för den som bara kommer in, två börjar likna problemet igen |
| 3 | Räknas `look <npc>` och `examine` som uppmärksamhet? | Ja. Spelaren tittar på just den NPC:n, och en NPC som bara står och blir betraktad kan gärna svara med en blick |
| 4 | Gäller regeln alla NPC:er (butiksägare, katt, goblin) eller bara de som pratar (Tom, Lily)? | Alla. Det är samma sak för spelaren, och koden är en gemensam grind |
| 5 | Ska NPC:n fortfarande kunna reagera på sådant spelare gör som inte riktar sig till den (ambient reaktion, 0,2)? | Nej, enligt 6.3: reaktionen är ett initiativ. Det följer ditt önskemål att NPC:n inte ska agera utan gehör. Vill du hellre behålla den för bättre stämning blir det en undantagsrad |
| 6 | Ska Lilys 25 % efter varje svar stå kvar? | Ja, men det är lätt att ta bort när uppmärksamheten är på plats |

## 9. Risker

- **Stumma NPC:er i en tom värld.** Världen ska kännas levande. Med öppningsinitiativ och 180 sekunders uppmärksamhet ska en spelare ändå möta liv, men det går bara att veta i spelet. Siffrorna ligger som egenskaper så att de är lätta att justera.
- **Lokala kommandon utan `Target`.** Om `buy` och liknande inte skickar en händelse som riktar sig till NPC:n räknas köp inte som uppmärksamhet. Det syns direkt i test 3 och rättas med en rad per kommando.
- **Hållningen och afk är nya (2026-12-19).** Jag har inte läst hur de nås från världskoden. Det kan visa sig kräva ett litet tillägg i gränssnittet `IPlayer` (till exempel `IsAway`) eller att man läser `State`. Det är den enda delen som kan beröra drivern och inte bara `World/std`.
- **Omladdning.** Fälten är `[KeepOnReload]`, så en omladdning av `std` nollställer inte uppmärksamheten. Efter en omstart av servern börjar alla utan uppmärksamhet, och en spelare som redan står i rummet får inget öppningsinitiativ förrän någon ny kommer. Det är med flit: ingen ska märka en omstart som en svärm av gester.

## 10. Omfattning och ordning

Ungefär 150 rader kod och 200 rader tester, en commit. Ordning:

1. Beslut i avsnitt 8.
2. Läs de ställen som står som "kontrolleras vid bygget" och rätta planen om något visar sig vara annorlunda.
3. `living.attention.cs`, noteringen i `Perceive`, grinden i de fyra initiativställena.
4. Tester. Hela sviten.
5. Livetest över telnet: gå in, stå still (en gest, sedan tystnad), tilltala NPC:n (gester kommer igen), vänta ut 3 minuter, `afk` (tystnad).
6. Commit. Push först när du säger det.
