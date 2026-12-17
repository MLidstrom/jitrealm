# Plan: livings uppfattar det som händer i rummet

**Skapad:** 2026-12-17
**Status:** Förslag, väntar på granskning. Bara de dolda utgångarna (3.5) är rättade.
**Underlag:** Genomgång av koden på `main` (`5ad5480`). Inget är provkört för den här planen.

---

## 1. Mål

1. Allt som händer i ett rum går genom **en väg**, och varje living i rummet får det.
2. En NPC uppfattar samma sak som en spelare som står bredvid, både det som händer och hur rummet ser ut.
3. LLM-NPC:er sparar det de uppfattar i databasen, med NPC:n som nyckel och med datum och tid.
4. Prompten visar händelserna i tidsordning, så att NPC:n vet vad som hände och när.

**Spelarna märker en skillnad.** I dag får bara NPC:er veta att någon tittar, undersöker, läser, utrustar, tar av, äter, dricker eller viskar (`ObservedActions`). Andra spelare ser ingenting. Med en gemensam väg ser de det också, och den som handlar får en du-rad. Det som inte syns utifrån (`score`, `help`, `who` med flera) förblir privat. Innehållet i en viskning hörs bara av mottagaren.

---

## 2. Nuläget

Spelare och NPC:er ärver båda `LivingBase`, men det som händer når dem på olika vägar: text till spelare går via `MessageQueue` eller direkt till sessionen, händelser till NPC:er går via `RoomEvents.BroadcastAsync`.

| Källa | Spelare ser | NPC får veta |
|---|---|---|
| Spelarnas kommandon (`say`, `emote`, `get`, `drop`, `give`, gång, `kill`) | ja | ja |
| NPC:ers tal, emote, förflyttning, plocka upp, släppa, attack | ja | ja |
| NPC:er som utrustar, tar av eller använder saker (`NpcCommandExecutor.Items.cs`) | ja | nej |
| `ctx.Say` och `ctx.Emote` från världskod (föremål, rum, NPC:er) | ja | nej |
| Stridsronder (`CombatScheduler`) | ja | nej, bara stridens början och död |
| Utloggning (`GameServer.Players.cs`), wizard som teleporterar (`GotoCommand`) | ja | nej |

Vad som sparas i dag:

| Lager | Innehåll | Lagring |
|---|---|---|
| `RoomEventLog` | bara NPC:ers handlingar och `ctx.RecordEvent`, 5 min | RAM |
| `npc_working_memory` | det som riktas till NPC:n eller fångar den, plus egna handlingar, 10 min | Postgres |
| `NpcRecentActions` | egna repliker och emotes, för att stoppa upprepningar | RAM |
| `npc_memories` | långtidsminnen, bland annat `own_dialog` | Postgres |

`npc_memories` har redan `created_at`, men tidpunkten visas inte i prompten.

---

## 3. Förslag

### 3.1 En väg in

```
något händer i rummet
        │
   RoomNotifier.Publish(händelse)          (drivrutinen)
        │
   för varje living i rummet:
        ├── formulera raden för just den
        ├── spelare: skriv till sessionen (ignore-listan gäller här)
        └── living.Perceive(händelse)      (World/std)
                ├── LLM-NPC: spara i historiken, avgör om den reagerar
                └── övriga: inget, om inte klassen gör något eget
```

**Händelsen** innehåller tid, rum, typ (tal, emote, ankomst, avfärd, strid, föremål, död, övrigt), vem som gör något, eventuellt mål, och texten.

- **Vem som gör något behöver inte vara en living.** Föremål och rum använder också `ctx.Say` och `ctx.Emote`.
- **Raden formuleras per mottagare.** Den som handlar får ”du säger …”, den som pekas ut får ”… dig”, övriga får namnen. Det bygger på `MessageText`, `Names` och det `Mentions` redan gör.
- **Den som handlar ser sin handling i du-form**, till exempel ”You look around.”, aldrig sitt eget namn. Andra ser ”Mats looks around.” Raden skrivs en gång: kommandon som redan svarar så (till exempel ”You say: …”) använder händelsens rad i stället för en egen. Kommandots övriga svar (rumsbeskrivningen efter `look`) kommer efter raden.
- **Drivrutinen skriver till sessionen**, eftersom världskod inte kommer åt sessioner.
- **Utskriften sker direkt** som i dag. `Perceive` får inte fördröja den, och den körs med samma tidsgräns som andra hooks (`SafeInvoker`).
- `ILiving` utökas med `IPerceiver` (metoden `Perceive`). `IRoomObserver.OnRoomEventAsync` tas bort när Lily, Tom och värdshusvärden är anpassade.

**Inte rumshändelser:** `whisper`, `gt`, `chat`, post och `ctx.Notify` till en enskild spelare. `tell` är en rumshändelse, precis som i dag. `shout` hörs så långt det hörs för spelare.

### 3.2 Historiken

Ny tabell i en ny migrering (`PostgresMigrations`):

```
npc_events(id, npc_id, occurred_at timestamptz, kind, actor_name,
           target_name, room_id, text)
index (npc_id, occurred_at)
```

- Bara **LLM-NPC:er** sparar. Spelare har sin skärm, och övriga varelser använder inget minne.
- Skrivningar köas som övriga minnesskrivningar.
- All text neutraliseras med `PromptText.Neutralize` innan den sparas.
- Lagras i **7 dagar** (`Memory.Retention.EventDays`), högst 2 000 rader per NPC.
- Likadana rader i tät följd slås ihop, så att en lång strid inte fyller historiken.
- **Utan databas** behåller varje NPC de senaste händelserna i RAM.

### 3.3 Prompten

De senaste 30 händelserna i tidsordning, med ett tak för antalet tecken. Prompten är på engelska, liksom spelet:

```
[What you have seen and heard, oldest first:]
- [yesterday 18:42] Mats says: hello Tom
- [yesterday 18:42] You say: Morning. Fine day for it.
- [2 min ago] Mats arrives from the north.
- [just now] Mats says: remember me?
```

Långtidsminnena visas också med tidpunkt, och sorteras i tidsordning efter att de valts ut.

### 3.4 Vad historiken ersätter

| Tas bort | Ersätts av |
|---|---|
| `RoomEventLog` och `ctx.RecordEvent` | historiken |
| `npc_working_memory` och `ctx.RecordWorkingMemoryAsync` | historiken |
| `own_dialog` i `npc_memories` | historiken |
| `NpcRecentActions` | samma spärr mot upprepningar, läst ur historiken |

Långtidsminnena `conversation`, `gift_received`, `combat`, `witnessed_*` och `interaction` finns kvar och skapas av händelserna.

**Vad NPC:n reagerar på ändras inte.** Att den sparar allt betyder inte att den anropar modellen oftare.

### 3.5 Samma rumsbild som `look`

Det man ser med `look` är inte händelser utan rummets läge just nu. NPC:n får det direkt i prompten, men i dag byggs det på ett eget sätt (`MudContext.BuildNpcContextAsync`) och skiljer sig från spelarens:

| Del | Spelarens `look` | NPC:ns prompt i dag |
|---|---|---|
| Tid och väder utomhus | ja | nej |
| Dolda utgångar (`HiddenExits`) | visas inte | visas inte (rättat 2026-12-17, `NpcRoomViewTests`) |
| Vilka som är där och vad som ligger där | formulerat av rumslistningen, med till exempel `pose` | egen lista med namn |

- Rumsbilden byggs på **ett ställe**, som både `LookCommand` och NPC-prompten använder: namn, beskrivning, tid och väder, utgångar, levande och föremål.
- NPC:n får den som ren text utan färger.
- Det NPC:n behöver för att handla (egna saker, rummets lokala kommandon, strid) läggs till utöver rumsbilden.
- Spelarens `look` ändras inte.

---

## 4. Genomförande

### Fas 1 — den gemensamma vägen

1. Händelsen, `IPerceiver` och `RoomNotifier`. Tester för formuleringen per mottagare.
2. Flytta källorna dit, en i taget: kommandon, `ctx.Say`/`Emote`, NPC-kommandon, strid, död, förflyttning, utloggning, `goto`.
3. Anpassa `LivingBase`, Lily, Tom och värdshusvärden.
4. Ett test som stoppar kod som skickar rumstext förbi `RoomNotifier`.
5. Enspelarläget (`CommandLoop`) går samma väg.
6. Gemensam rumsbild för `look` och NPC-prompten (3.5).

**Klart när:** spelarnas utskrifter är oförändrade utom de nya raderna för handlingar (befintliga tester och nya för varje flyttad källa), den som handlar ser du-form, en NPC och en spelare i samma rum får samma händelser, och NPC:ns rumsbild innehåller samma saker som `look`.

### Fas 2 — historiken och prompten

1. Migrering, lagring, rensning och RAM-varianten.
2. `LivingBase.Perceive` sparar.
3. Ny händelselista i prompten och tidpunkter på långtidsminnena.
4. Ta bort det som ersätts. Gamla tabellen `npc_working_memory` tas bort i en egen migrering.
5. Uppdatera `SECURITY.md` (mer av det spelarna säger sparas), `help social` och `CLAUDE.md`.

**Klart när:** en NPC kan återge vad en spelare sa före en omstart, med rätt tidpunkt, och hela testsviten är grön.

### Uppskattning

Fas 1 är den största delen, eftersom många filer rörs. Varje fas committas för sig.

---

## 5. Risker

| Risk | Åtgärd |
|---|---|
| Spelarnas texter ändras av misstag | Fånga dagens utskrifter i tester innan en källa flyttas |
| Längre prompt ger långsammare eller dyrare svar | Tak för antal rader och tecken; mät före och efter med `DebugEnabled` |
| Många databasrader i livliga rum | Bara LLM-NPC:er sparar, sammanslagning, tak per NPC |
| NPC:er börjar reagera på mer | Reaktionsreglerna lämnas orörda och testas |
| Egen världskod (wizards NPC:er) slutar kompilera | Lista ändringarna i `CLAUDE.md`; filen som inte kompilerar rapporteras och den gamla versionen körs vidare |

---

## 6. Beslut att ta vid granskningen

1. **Lagringstid för händelser:** 7 dagar (förslag).
2. **Utan databas:** enkel historik i RAM (förslag) eller ingen alls.
3. **Stridsronder:** spara varje slag, ihopslagna (förslag), eller bara början och slut.
4. **Föremål som använder `ctx.Say` för handlingar** (till exempel `leather_vest.cs` och `iron_helm.cs`: `ctx.Say("puts on the iron helm.")`). Av koden att döma visas det som att föremålet *säger* något. Ska de rättas i samma arbete? Det ändrar texten spelaren ser. Förslag: ja, som en egen commit.
5. **`tell` till en annan:** en NPC bredvid uppfattar det, liksom spelare gör i dag. Förslag: behåll så.

## 7. Utanför planen

- Att mörker, sömn eller dövhet begränsar vad en living uppfattar. Den gemensamma vägen gör det möjligt senare.
- Sammanfattningar av vad en NPC vet om en viss spelare.
