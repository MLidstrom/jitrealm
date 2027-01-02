# Plan: Klient 2.0, isometrisk vy

**Datum:** 2026-12-21
**Status (2027-01-02):** Att gå med piltangenterna är byggt sedan 2026-12-30. WASD utgår, för S och E används redan. Ett klick på marken öppnar sedan 2026-12-31 en meny i stället för att man går dit direkt. Grafikmålet på 1,5 MB gäller de två första rummen (Mats beslut) och håller: 1,4 MB, mätt 2027-01-02.
**Status (2026-12-30):** Alla sex punkterna i avsnitt 11 är byggda och testade. Grafiken är målad. Av besluten i avsnitt 2 är ett inte byggt: att gå med WASD och piltangenter. Kodmålet i avsnitt 7 håller (ungefär 131 KB av 200 KB). Grafikmålet på 1,5 MB håller bara för de två första rummen.
**Status (2026-12-28):** Sedan 2026-12-27 har alla rum golvplan, det finns fler platshållarrutor och scenen visar regn och dimma.
**Status (2026-12-27):** Till stor del byggd: golvplaner, position, gång, protokoll och scen (fas 1 till 4), samt pratbubblor och meny på personer och föremål. Kvar: grafiken, tangentstyrning (WASD och piltangenter) och härdning. Aktuell status står i [plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md). Resten av dokumentet är planen så som den skrevs.
**Målgrupp:** utvecklare, designers och världsbyggare i JitRealm
**Bygger på:** [plan_web_mobile_client_2026-12-21.md](plan_web_mobile_client_2026-12-21.md) (kallas 1.0 här)
**Se även:** [plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md) (gränssnitt enligt mockupen, egen grafik, fasplan G0 till G8)

## 1. Sammanfattning

Klient 2.0 lägger en isometrisk scen ovanpå webbklienten. Varje rum får en egen golvplan av
rutor. Spelare och NPC:er har en position som servern håller, så alla ser samma sak. Texten,
kommandona och spelreglerna är desamma som i dag, och telnet och SSH fungerar som förut.

## 2. Fattade beslut

| Fråga | Beslut |
|---|---|
| Förhållande till 1.0 | Påbyggnad i samma app. Texten finns kvar och scenen går att stänga av. |
| Världen | Ett rum är en scen. Man byter scen genom en utgång. |
| Position | Servern håller den. Den påverkar inga spelregler. |
| Förflyttning | Klick eller tryck på en ruta, och dessutom piltangenter/WASD. |
| Telnet och SSH | Figuren placeras och flyttas automatiskt. Inga nya kommandon. |
| Golvplaner | Text i rummets `.cs`-fil, omladdning när filen sparas. |
| Grafik | ~~Fria CC0-paket.~~ Ändrat 2026-12-23: egen grafik i målad stil enligt [plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md). CC0-paket får fylla luckor om licensen är i ordning. |
| Första målet | En liten del av byn: gå runt, se andra, klicka för att prata. |

### 2.1 Ingår inte i första versionen

- Räckvidd för strid, tal eller föremål.
- En sammanhängande byggd karta över flera rum.
- Stridsanimationer.
- NPC:er som vandrar omkring inom ett rum av sig själva.
- Editor för golvplaner i klienten.
- Ljud och musik. (Egen grafik ingår från 2026-12-23, se [plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md).)

## 3. Upplevelsen

- **Ankomst:** figuren står vid den dörr man kom in genom. Kommer man utan dörr (`goto`,
  `summon`, `join`, inloggning) hamnar man på rummets startplats.
- **Gå:** klick på en golvruta ger en väg dit. Ett nytt klick byter mål.
- **Byta rum:** klick på en dörr gör att figuren går dit, och därefter körs `go <riktning>`.
  Den som skriver `go north` förflyttas direkt, som i dag.
- **Prata och handla:** klick på en person visar en meny (Look, Talk, Give, Attack efter
  samma regler som i dag). Valet skickar ett vanligt textkommando eller fyller kommandofältet.
- **Tal:** repliker i rummet visas som pratbubblor och står kvar i textflödet.
- **Rum utan golvplan:** scenen döljs och klienten fungerar som 1.0.

Layout: på dator ligger scenen ovanför textflödet. På mobil tar scenen högst 45 % av höjden
och går att fälla ihop. När mobilens tangentbord är uppe fälls den ihop av sig själv.

## 4. Golvplaner

### 4.1 Format

Ett rum som vill ha en scen implementerar ett nytt gränssnitt i drivrutinen. Det använder
bara vanliga typer, så sandlådan behöver inga nya undantag.

```csharp
// Mud/IHasFloorPlan.cs
public interface IHasFloorPlan : IRoom
{
    IReadOnlyList<string> FloorPlan { get; }                  // en sträng per rad
    IReadOnlyDictionary<char, string> Legend { get; }         // tecken -> namn på tile
    IReadOnlyDictionary<char, string> Doors { get; }          // tecken -> utgång
    IReadOnlyDictionary<char, string> Spots { get; }          // tecken -> blueprint som står där
}
```

Exempel för krogen (utkast):

```csharp
public IReadOnlyList<string> FloorPlan => new[]
{
    "####N#####",
    "#........#",
    "#.T..T...#",
    "#........#",
    "#..@.....F",
    "#.T......#",
    "#....BBBB#",
    "#.......i#",
    "##########",
};

public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
{
    ['#'] = "wall_wood", ['.'] = "floor_wood", ['T'] = "table",
    ['B'] = "bar", ['F'] = "fireplace",
};

public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north" };

public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
{
    ['i'] = "npcs/innkeeper.cs",
    ['@'] = "start",            // startplats utan dörr
};
```

### 4.2 Tile-listan

`World/data/tiles.json` beskriver varje namn: sprite i bildarket, om rutan går att gå på och
höjd (för ritordning). Servern läser den för gångbarhet och klienten för utseende.
`WorldWatcher` ska även bevaka filen.

### 4.3 Kontroller vid laddning

- Alla rader är lika långa, högst 32 × 32.
- Byns rum är 15 × 15 rutor, väggarna inräknade, alltså 13 × 13 innanför (beslut 2026-12-26).
  Ett test kontrollerar det; laddningen godtar andra mått.
- Varje tecken finns i `Legend`, `Doors` eller `Spots`.
- Varje synlig utgång har en dörr, och varje dörr går att nå från startplatsen.
- Varje namn i `Legend` finns i `tiles.json`.

En felaktig plan ger rummet ingen scen. Rummet fungerar i övrigt, och wizards får veta
varför, på samma sätt som vid kompileringsfel.

### 4.4 Dolda utgångar

En dörr till en utgång i `HiddenExits` skickas aldrig till klienten. Rutan skickas som vägg.
Utan det skulle vyn avslöja hemliga gångar. Det får ett eget test.

## 5. Server

Ny mapp `Mud/Spatial/`. Allt körs på spelloopens tråd.

| Del | Ansvar |
|---|---|
| `FloorPlanReader` | Tolkar och kontrollerar planen, byter vid omladdning. |
| `PositionService` | `objectId -> (rum, x, y)`. Bara i minnet. |
| `PathFinder` | BFS i fyra riktningar över gångbara rutor. |
| `WalkService` | Flyttar varje gående ett steg var 250:e ms. Ett nytt mål ersätter det gamla. |
| `SceneBuilder` | Bygger scenen för en webbspelare. |

### 5.1 Hur position följer förflyttning

Alla förflyttningar går genom `ContainerRegistry` (`Add` och `Move`). Den får en händelse
`Moved(objectId, från, till)`. `PositionService` lyssnar:

- Ingångsdörren är den utgång i det nya rummet som leder tillbaka till det gamla.
- Finns ingen sådan används startplatsen.
- Ett föremål som släpps hamnar på den släppandes ruta.
- En NPC med plats i `Spots` ställs där, övriga på närmaste lediga ruta.

Så fungerar `go`, NPC:ers vandring, `flee`, `follow`, `summon` och spawn utan att ändras.
En sparad världsfil får inga nya fält. Positioner räknas fram på nytt efter omstart.

Två figurer stannar inte på samma ruta, men kan gå förbi varandra. Föremål blockerar inte.

### 5.2 Automatisk förflyttning

Riktar någon tal, en gåva eller ett anfall mot någon i samma rum, går den till en ruta
bredvid målet. Regeln gäller alla, oavsett klient. Kroken sitter där händelsekanalen redan
har `ActorId` och `TargetId` (`Happening`, `RoomNotifier`). `look` flyttar ingen. Handlingen
väntar aldrig på att figuren ska komma fram.

### 5.3 Sådant som inte ändras

Strid, tal, räckvidd, `follow`, NPC:ers mål och LLM-prompter. NPC:er får ingen kunskap om
positioner i första versionen.

## 6. Protokoll

Tillägg till `jitrealm.v1`. Klienten får dem bara om `features` i `auth` innehåller `"scene"`.

**Server till klient**

| `type` | Innehåll |
|---|---|
| `scene` | Vid rumsbyte och omladdning: rutor, dörrar, tid, väder och alla entiteter (`id`, `name`, `kind`, `sprite`, `x`, `y`, `posture`). `null` när rummet saknar plan. |
| `scene_update` | `entered`, `left`, `moved` (en ruta), `changed`, `leaving` (vägen till dörren för den som gick ut). |
| `bubble` | `actorId`, `text`. |

**Klient till server**

| `type` | Innehåll |
|---|---|
| `walk` | `x`, `y`, valfritt `exit` (körs vid ankomst till dörren). |
| `step` | `direction`: `north`, `south`, `east` eller `west` i rutnätet. |

- Servern litar aldrig på klienten: mål utanför planen eller på en spärrad ruta avvisas.
- `walk` och `step` får en egen gräns (förslag 10 per sekund), så att gång inte äter upp
  gränsen för kommandon.
- `bubble` följer samma regler som texten: `ignore` gäller, och `whisper` och `chat` ger
  inga bubblor.
- Tysta rum (`IQuietRoom`) har ingen scen.
- `sprite` kommer från ett valfritt `IHasSprite.SpriteKey`, annars en standardfigur per sort.
- En hel `scene` ska rymmas inom 1.0:s gräns på 64 KB.

## 7. Klient

- **PixiJS 8** (WebGL, WebGPU där det finns) i `web/src/lib/scene/`. Svelte äger tillståndet
  och Pixi ritar det.
- **CSP:** `import 'pixi.js/unsafe-eval'` före all annan Pixi-kod. Utan den startar inte
  renderaren under 1.0:s policy. Namnet till trots slår den inte på `eval`.
- **Lat laddning:** Pixi och bildarken hämtas bara när scenen är påslagen, så att 1.0:s
  budget för första sidladdningen håller. Mål, inte mätt: koden högst 200 KB gzip och
  grafiken högst 1,5 MB (Mats beslut 2027-01-02: för de två första rummen).
- **Projektion (2:1):** `sx = (x − y) · b/2`, `sy = (x + y) · h/2`. Klick räknas tillbaka med
  den omvända formeln. Ritordningen följer `x + y`, sedan höjd.
- **Rörelse:** klienten glider mjukt mellan serverns rutor. `prefers-reduced-motion` ger
  hopp i stället.
- **Kamera:** rummet anpassas till ytan. Nyp och dra på mobil.
- **Tangenter:** WASD och piltangenter bara när kommandofältet inte har fokus.
- **Tillgänglighet:** allt som går att göra i scenen går också att göra med text och
  paneler. Canvasen har en textbeskrivning. Skärmläsare följer textflödet som förut.

## 8. Grafik

En sökning 2026-12-21 hittade fria isometriska rutor från Kenney, men inget färdigt paket
för by och krog och få figurer som går i fyra riktningar. **Figurerna är den största
grafiska risken** och avgörs i fas 0.

- Kandidater att prova: Kenneys *Isometric Miniature* (Library, Dungeon), *Isometric
  Prototype Tiles* och *Isometric Dungeon Tiles*. Det sista ska enligt sökningen ha en figur
  i åtta riktningar. Licensen för varje paket kontrolleras före användning.
- Reserv om figurer saknas: enkla spelpjäser i olika färger med namnskylt.
- Källa och licens för varje fil skrivs i `web/static/assets/LICENSES.md`.
- Katt, smed och krögare måste gå att skilja åt, i värsta fall med färg och namnskylt.

## 9. Faser

Siffrorna är grova uppskattningar i arbetsdagar för en utvecklare. Ingen är mätt.

| Fas | Innehåll | Klart när | Dagar | Kräver |
|---|---|---|---|---|
| 0. Teknikprov | Ett testrum i Pixi utan server, val av grafik, klick till ruta | Grafiken är vald och scenen är läsbar på en riktig telefon | 3 | inget |
| 1. Golvplaner | `IHasFloorPlan`, läsare, kontroller, `tiles.json`, omladdning | Fyra rum laddar, fel rapporteras till wizards | 3 | inget |
| 2. Position och gång | `Moved`, positioner, vägsökning, steg, automatisk förflyttning | Testerna i avsnitt 10 går igenom, telnet oförändrat | 4 | fas 1 |
| 3. Protokoll | `scene`, `scene_update`, `walk`, `step`, `bubble`, gränser | Två webbklienter ser samma rörelser | 3 | fas 2, 1.0 fas 1 |
| 4. Scen i appen | Rendering, kamera, ritordning, layout, lat laddning | Man kan gå mellan fyra rum | 5 | fas 0, 3, 1.0 fas 2 |
| 5. Samspel | Klickmenyer, pratbubblor, tangenter, tillgänglighet | Man kan prata med Bertram utan att skriva kommandot | 3 | fas 4 |
| 6. Byn | Golvplaner och grafik för stigen, torget, krogen och affären | De fyra rummen är genomarbetade | 3 | fas 4 |
| 7. Härdning | Last, mobil, säkerhet, dokumentation | Avsnitt 11 är uppfyllt | 3 | alla |

Summa: 27 dagar, utöver 1.0. Fas 0, 1 och 2 kan göras före 1.0.

## 10. Tester

- Planläsaren: ojämna rader, okända tecken, dörr utan utgång, onåbar dörr.
- Dold utgång finns inte i något meddelande till klienten.
- Position efter `go`, `goto`, `summon`, `follow`, `flee`, spawn, inloggning och omladdning.
- Omladdning där en figurs ruta blir vägg: figuren flyttas till närmaste lediga ruta.
- Vägsökning: spärrat mål, upptaget mål, nytt mål under gång.
- `walk` utanför planen, för många meddelanden, `exit` som inte finns.
- `tell`, `give` och `kill` från telnet flyttar figuren så att webbspelaren ser det.
- Ignorerad spelare ger ingen bubbla.
- Frontend: projektionen fram och tillbaka, ritordning, scen av och på.
- `RoomChannelLintTests` och `LanguageLintTests` går fortsatt igenom.

## 11. Klart för första versionen

1. En webbspelare går från stigen via torget till krogen och affären genom att klicka.
2. En andra webbspelare och en telnetspelare syns där de är.
3. Klick på Bertram och "Talk" ger ett samtal med bubbla och text.
4. Med scenen avstängd beter sig klienten som 1.0.
5. En sparad ändring i en golvplan syns utan omstart.
6. Ingen dold utgång går att läsa ut ur trafiken.

## 12. Risker

| Risk | Följd | Åtgärd |
|---|---|---|
| Passande figurer saknas | Scenen ser ofärdig ut | Avgör i fas 0, spelpjäser som reserv |
| Liten skärm | Scen och text trängs | Hopfällbar scen, prov på riktig telefon i fas 0 |
| Golvplaner är tungt att skriva | Få rum får scen | Rum utan plan fungerar. Överväg generator från mall senare |
| Beskrivning och plan säger olika | Förvirring | Granska texten när planen skrivs |
| Många meddelanden vid gång | Belastning | Bara ändringar skickas, mäts i fas 7 |
| 1.0 blir försenad | 2.0 kan inte visas | Fas 0 till 2 är fristående |

## 13. Öppna frågor

| Fråga | Förslag |
|---|---|
| Ska NPC:er veta var de står? | Inte i första versionen. |
| Ska positionen sparas vid utloggning? | Nej, man börjar på startplatsen. |
| Reser man sig när man går inom rummet? | Ja, på samma sätt som vid `go`. Kontrolleras i koden i fas 2. |
| Ska en wizard kunna skapa en tom plan med ett kommando? | Ja, som tillägg till mallarna i `create room`, efter första versionen. |
