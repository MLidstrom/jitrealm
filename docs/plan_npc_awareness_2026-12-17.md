# Plan: livings uppfattar det som händer i rummet

**Skapad:** 2026-12-17
**Reviderad:** 2026-12-17 (byggd om kring händelsetyper och meddelandemallar, efter genomgång av luckor och av hur LPMud gör)
**Status:** Genomförd 2026-12-17 (fas 1 i `512aed9`, fas 2 i `fc42007`, prompten rättad i `5d39acd`). Se 8.
**Underlag:** Läsning av koden på `main`.

---

## 1. Mål

1. Allt man kan uppfatta med sina sinnen i ett rum går genom **en kanal**, och varje living i rummet får det.
2. En NPC uppfattar samma sak som en spelare som står bredvid, både det som händer och hur rummet ser ut.
3. Den som handlar ser sin handling i du-form (”You look around.”), aldrig sitt eget namn. Andra ser ”Mats looks around.”
4. LLM-NPC:er sparar det de uppfattar i databasen, med NPC:n som nyckel och med datum och tid.
5. Prompten visar händelserna i tidsordning.

**Spelarna märker en skillnad.** I dag får bara NPC:er veta att någon tittar, undersöker, läser, utrustar, tar av, äter, dricker eller viskar (`ObservedActions`). Andra spelare ser ingenting. Med en gemensam kanal ser de det också. Det som inte syns utifrån (`score`, `help`, `who` med flera) förblir privat. Innehållet i en viskning får bara mottagaren.

---

## 2. Nuläget

Spelare och NPC:er ärver båda `LivingBase`, men det som händer når dem på olika vägar. Spelarens living är inte inblandad: spelet skriver direkt till sessionen.

| Väg | Används till |
|---|---|
| Kommandots egen utskrift | svar till den som skrev kommandot |
| `MessageQueue` till sessionerna i rummet | `say`, emotes, `ctx.Say`/`Emote`, NPC:ers handlingar |
| Direkt till sessionen | stridsronder, utloggning, `goto` |
| `RoomEvents.BroadcastAsync` till `IRoomObserver` | det NPC:er får veta |

| Källa | Spelare ser | NPC får veta |
|---|---|---|
| `say`, emotes, `get`, `drop`, `give`, gång, `kill` | ja | ja |
| `look`, `equip`, `eat` med flera (`ObservedActions`) | bara den som handlar | ja |
| NPC:ers tal, förflyttning, saker i golvet, attack | ja | ja |
| NPC:er som utrustar, tar av eller använder saker | ja | nej |
| `ctx.Say`/`Emote` från rum och NPC:er | ja | nej |
| `ctx.Say`/`Emote` från **burna föremål** | troligen nej, se nedan | nej |
| Stridsronder | ja | nej, bara start och död |
| Utloggning, `goto` | ja | nej |
| Flykt (NPC) och förflyttning via `ctx.Move` | delvis | nej |

**Burna föremål.** En kontext för ett föremål får föremålets behållare som rum (`WorldState.CreateContext`). För ett buret föremål är det spelaren, så meddelandet går till ett ”rum” där ingen session finns. Texterna i `ale_mug.cs`, `leather_vest.cs`, `iron_sword.cs` med flera når därför troligen ingen. Första steget i fas 1 är ett test som visar om det stämmer.

Vad som sparas i dag:

| Lager | Innehåll | Lagring |
|---|---|---|
| `RoomEventLog` | NPC:ers handlingar och `ctx.RecordEvent`, 5 min | RAM |
| `npc_working_memory` | det som riktas till NPC:n eller fångar den, egna handlingar, 10 min | Postgres |
| `NpcRecentActions` | egna repliker och emotes, mot upprepningar | RAM |
| `npc_memories` | långtidsminnen, bland annat `own_dialog` | Postgres |

---

## 3. Förslag

### 3.1 Så gör LPMud

- `say()` anropar en funktion i varje living i rummet utom den som handlar ([LDMud say](https://github.com/ldmud/ldmud/blob/master/doc/efun/say)).
- En spelare får texten på skärmen, en NPC får samma text i `catch_tell()` ([LDMud tell_object](http://abathur.github.io/ldmud-doc/build/html/efun/tell_object.html)).
- I FluffOS kan meddelanden ha en typ, så att mottagaren kan filtrera ([message](https://github.com/fluffos/fluffos/blob/61d11f53e4998072ee106aeb0638ce3f81d839ec/docs/concepts/general/message_doc.md), [receive_message](https://www.fluffos.info/apply/interactive/receive_message/)).
- Flera mudlibs skriver meddelanden som mallar (`"$N $vsmile at $t."`). Det sista bygger på allmän kunskap och är inte kontrollerat mot en källa.

Skillnaden här: en klassisk NPC matchar mönster i texten, medan en LLM-NPC sparar och tolkar den. Därför skickas **både den färdiga texten och strukturen**, så att drivrutinen aldrig behöver tolka engelska.

### 3.2 En kanal

```
något händer i rummet
        │
   RoomNotifier.Publish(händelse)          (drivrutinen)
        │
   för varje living i rummet, även den som handlar:
        ├── formulera raden för just den
        ├── spelare: skriv till sessionen (ignore-listan gäller här)
        └── living.Perceive(händelse)      (World/std)
                ├── LLM-NPC: spara, avgör om den reagerar
                └── övriga: inget, om inte klassen gör något eget
```

**Ordningen bevaras.** Alla händelser levereras genom samma kö i den ordning de skapas, så att historiken aldrig säger att ett svar kom före frågan. I dag skickas vissa meddelanden direkt och andra först vid nästa varv.

**Händelsen** innehåller tid, rum, typ, vem som handlar (kan vara tom), mål, föremål, mall eller fri text, och för tal det som sägs.

| Typ | Exempel |
|---|---|
| Tal | `say`, `tell`, rop |
| Handling | emote, titta, äta, utrusta |
| Förflyttning | ankomst, avfärd, flykt, teleport |
| Föremål | plocka upp, släppa, ge |
| Strid | start, slag, miss |
| Död | |
| Omgivning | rummets och föremålens egna ljud och rörelser |

**Saker som dyker upp eller försvinner** (en varelse som spawnar eller återvänder, ett föremål som skapas, förstörs eller delas ut av en affär) är händelser när det märks i rummet.

**Väntrum uppfattar inget.** `Rooms/limbo.cs` och lager som `shop_storage.cs` undantas, så att döda monster som väntar på att återvända inte uppfattar och sparar varandra. Rummet anger det själv med ett gränssnitt i drivrutinen.

**Inte rumshändelser:** innehållet i `whisper`, `gt`, `chat`, post och `ctx.Notify` till en enskild spelare.

### 3.3 Meddelandemallar

Nytt anrop i `IMudContext`:

```csharp
ctx.Act(actorId, "$N $vtear off a chunk of $o and $veat it.", object: breadId);
```

| Tecken | Den som handlar | Övriga |
|---|---|---|
| `$N` | You (först i raden), annars you | Mats |
| `$vtear` | tear | tears |
| `$p` | your | their |
| `$t` | målet; ”you” för den det gäller | namnet |
| `$o` | föremålet | föremålet |
| `$q` | målets: ”your” för den det gäller | ”Toms”, ”the farmer's” |

`$o` tar med artikel och antal (”a loaf of bread”, ”5 arrows”).

**Fri text tolkas aldrig som mall.** Det en spelare eller modell skriver (tal, fri `emote`, titlar, föremålsnamn satta av spelare) sätts in som det är, efter att mallen har tolkats. `say $N $vdie` ska komma fram exakt så.

- Böjningen byggs på `Grammar` (`Grammar.Verb` finns) och namnen på `Names`.
- `ctx.Say` fungerar som förut för den som talar: ”You say: …” och ”Mats says: …”.
- `ctx.Emote` med fri text finns kvar för sådant som inte har någon som handlar (vinden, ett rum, ett monsters dödsskrik).
- **Föremål låter användaren handla.** `OnEquip`, `OnUse` med flera anropar `ctx.Act(userId, …)`, inte `ctx.Emote`. Världskoden i `World/Items` och `World/std` skrivs om.
- **En rad per handling.** Standardraden (”Mats equips the iron sword.”) kommer från en metod på föremålet som kan ersättas. Ett föremål med egen text ger alltså inte två rader.
- **Kommandots egen kvittens ersätts.** Där ett kommando i dag skriver ”You equip the iron sword (MainHand).” eller ”You get …” kommer du-raden från händelsen i stället. Det kommandot vill säga utöver det (plats, rumsbeskrivning, fel) skrivs efter raden.
- **Fri `emote`** från spelare och LLM-NPC:er kan inte böjas om säkert, se beslut 6.1.
- **Den som nämns i en fri `emote`** får fortfarande sin egen rad med ”you” i stället för namnet (`Mentions`), och för en NPC räknas händelsen som riktad till den.

### 3.4 `Perceive`

- `ILiving` utökas med `Perceive`. `IRoomObserver.OnRoomEventAsync` tas bort när Lily, Tom och värdshusvärden är anpassade.
- `Perceive` körs **på spelloopen**. `SafeInvoker` kör på en annan tråd och används därför inte här. Metoden ska bara spara och köa, och får aldrig vänta på modellen eller databasen.
- **Mot loopar:** händelser som skapas inuti `Perceive` köas och levereras efteråt, med ett tak för antal led. Utöver det gäller dagens tak för svar mellan NPC:er.

**Vad en NPC reagerar på** (avgörs av typen, så att fler händelser inte ger fler anrop):

| Händelse | Anropar modellen |
|---|---|
| Tal eller handling riktad till NPC:n | ja, som i dag |
| Stridens start | ja, som i dag |
| Slag och missar | nej, bara sparas |
| Ankomst | som i dag |
| Spelares övriga handlingar | som i dag (`AmbientReactionChance`) |
| Omgivning och NPC:ers orelaterade handlingar | nej, bara sparas |
| NPC:ns egna | aldrig |

### 3.5 Historiken

```
npc_events(id, npc_id, occurred_at timestamptz, kind, actor_name,
           target_name, room_id, text)
index (npc_id, occurred_at)
```

- **Prompten läser ur minnet, inte ur databasen.** Skrivningar köas, så händelsen som väckte NPC:n finns annars kanske inte med. Varje NPC har de senaste händelserna i RAM, databasen är lagringen och läses in vid start.
- Bara LLM-NPC:er sparar.
- All text neutraliseras med `PromptText.Neutralize`.
- **7 dagar** (`Memory.Retention.EventDays`), högst 2 000 rader per NPC.
- Likadana rader i tät följd slås ihop.
- Utan databas finns bara historiken i RAM.
- **En spelares rader kan raderas** ur alla NPC:ers historik, i databasen och i RAM: där spelaren handlar, är målet eller nämns i texten. Kommandot körs av en wizard eller från kommandoraden.

### 3.6 Prompten

De senaste 30 händelserna, med ett tak för antalet tecken:

```
[What you have seen and heard, oldest first:]
- [yesterday 18:42] Mats says: hello Tom
- [yesterday 18:42] You say: Morning. Fine day for it.
- [2 min ago] Mats arrives from the north.
- [just now] Mats says: remember me?
```

Långtidsminnena visas med tidpunkt och i tidsordning. Ett långtidsminne om något som redan står i händelselistan tas inte med.

| Tas bort | Ersätts av |
|---|---|
| `RoomEventLog`, `ctx.RecordEvent` | historiken |
| `npc_working_memory`, `ctx.RecordWorkingMemoryAsync` | historiken |
| `own_dialog` i `npc_memories` | historiken |
| `NpcRecentActions` | samma spärr mot upprepningar, läst ur historiken |

Långtidsminnena `conversation`, `gift_received`, `combat`, `witnessed_*` och `interaction` finns kvar och skapas av händelserna.

### 3.7 Samma rumsbild som `look`

Det man ser med `look` är rummets läge, inte händelser. NPC:ns prompt byggs i dag på ett eget sätt (`MudContext.BuildNpcContextAsync`).

| Del | Spelarens `look` | NPC:ns prompt |
|---|---|---|
| Tid och väder utomhus | ja | nej |
| Dolda utgångar | visas inte | visas inte (rättat 2026-12-17, `NpcRoomViewTests`) |
| Vilka och vad som är där | rumslistningen, med till exempel `pose` | egen lista med namn |

- Rumsbilden byggs på **ett ställe**, som både `LookCommand` och prompten använder. NPC:n får den utan färger.
- Egna saker, rummets lokala kommandon och strid läggs till utöver rumsbilden.

---

## 4. Genomförande

### Fas 1 — kanalen

1. Test som visar om burna föremåls texter når någon.
2. Händelsen, typerna, mallarna, `RoomNotifier` och `Perceive`. Tester för du-form och övrigas form.
3. Fånga dagens utskrifter i tester, och flytta sedan källorna en i taget: kommandon, `ctx.Say`/`Emote`, `ObservedActions`, NPC-kommandon, strid, död, förflyttning (även flykt och `ctx.Move` av livings), rummens lokala kommandon, utloggning, wizard-kommandon (`goto`, `summon`, `zap`, `move`, `destruct`), spawn och försvinnande. Kommandonas egna kvittenser tas bort i samma steg.
4. Skriv om föremålens och `World/std`:s texter till `ctx.Act`.
5. Anpassa `LivingBase`, Lily, Tom och värdshusvärden, med reaktionsreglerna i 3.4.
6. Ett test som stoppar kod som skickar rumstext förbi `RoomNotifier`.
7. Enspelarläget (`CommandLoop`) går samma väg.
8. Gemensam rumsbild (3.7).

**Klart när:** en spelare och en NPC i samma rum får samma händelser, den som handlar ser du-form och bara en rad, spelares text kommer fram oförändrad, väntrummen är tysta, och antalet anrop till modellen för en given händelseföljd inte har ökat.

### Fas 2 — historiken och prompten

1. Migrering, historik i RAM och databas, inläsning vid start, rensning.
2. `LivingBase.Perceive` sparar.
3. Ny händelselista i prompten och tidpunkter på långtidsminnena.
4. Ta bort det som ersätts. `npc_working_memory` tas bort i en egen migrering.
5. Uppdatera `SECURITY.md` (mer av det spelarna säger sparas), `help social` och `CLAUDE.md`.

**Klart när:** en NPC kan återge vad en spelare sa före en omstart, med rätt tidpunkt, och hela testsviten är grön.

Varje fas committas för sig. Fas 1 är den största.

---

## 5. Risker

| Risk | Åtgärd |
|---|---|
| Spelarnas texter ändras av misstag | Fånga dagens utskrifter i tester innan en källa flyttas |
| `Perceive` i egen världskod hänger spelloopen | Ingen tidsgräns gäller där. Undantag fångas och loggas; dokumentera i `SECURITY.md` |
| För många rader för spelarna i livliga rum | Mät efter fas 1; vid behov kan spelare få stänga av vissa typer |
| Längre prompt | Tak för rader och tecken; mät före och efter med `DebugEnabled` |
| Egen världskod slutar kompilera | Lista ändringarna i `CLAUDE.md`; den gamla versionen körs vidare och wizards får veta varför |

---

## 6. Beslut att ta vid granskningen

Alla sex togs som föreslagna.

1. **Fri `emote`** (”emote scratches his head”): den som skriver ser ”You emote: scratches his head” (förslag), eller samma rad som andra, med namnet.
2. **Lagringstid för händelser:** 7 dagar (förslag).
3. **Utan databas:** historik i RAM (förslag) eller ingen alls.
4. **Stridsronder:** spara varje slag (förslag) eller bara start och slut.
5. **`inventory`:** andra ser ”Mats checks what they are carrying.” (förslag, det syns att någon rotar i packningen) eller inget alls.
6. **`tell` till en annan:** andra i rummet uppfattar det, som i dag (förslag).

## 7. Utanför planen

- Att mörker, sömn eller dövhet begränsar vad en living uppfattar. Kanalen gör det möjligt senare.
- Sammanfattningar av vad en NPC vet om en viss spelare.
- En NPC som skapas på nytt får ett nytt id och börjar med tom historik, som i dag.

---

## 8. Utfall

Båda faserna är gjorda, med full testsvit och grön CI efter varje commit. Efter fas 2 återgav Tom vad en spelare sagt före en omstart.

**Annorlunda än planen**

- Historiken sparas i `RoomNotifier` och inte i `LivingBase.Perceive`, så att världskod inte kan hoppa över det. `Perceive` används för att reagera.
- `IRoomObserver` finns kvar och `LivingBase` anropar `OnRoomEventAsync` därifrån, i stället för att tas bort.
- Prompten visar klockslag ("today 20:06:16") i stället för "2 min ago". Provet med Tom visade att grova tider gjorde att rader nära i tid blandades ihop. De äldre minnena står före händelselistan och listan över det NPC:n redan sagt går äldst först.
- Fri text mellan asterisker som är tal ("A boat at the docks, ye say?") sägs nu i stället för att visas som en handling.
- Spelare kan raderas ur historiken (`forgetplayer`, `--forget-player`), men inte ur långtidsminnena.

**Inte mätt**

- Att antalet anrop till modellen för en given händelseföljd inte har ökat (kriteriet för fas 1).
- Hur mycket längre prompten har blivit. `llm_debug.log` med `DebugVerbose` ger underlag.
- Om spelare får för många rader i livliga rum.

**Provat med modellen**

En lista "det spelaren har sagt till dig" före frågan gav ingen förbättring i ett prov om 20 svar och lades inte till.
