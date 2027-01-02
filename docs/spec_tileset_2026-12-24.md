# Specifikation: tile-set för rummen

**Datum:** 2026-12-24
**Status:** förslag, väntar på Mats godkännande.
**Målgrupp:** den som ritar eller sätter ihop ett tile-set, och den som bygger scenen i klienten.
**Bygger på:** [stilguiden](style_guide_graphics_2026-12-23.md) (stil, färg, ljus), `World/data/tiles.json`, `Mud/Spatial/FloorPlanReader.cs` och `tools/art/check_assets.py`.

Stil, färger och ljus står i stilguiden och upprepas inte här. Klienten ritar sedan 2026-12-28 målade bilder, och en ruta utan bild ritas som en enkel form. Bilderna gjordes på en annan väg än den som föreslås här: de skrivs av `tools/art/materials/pack.py` och ligger i `web/static/assets/materials/`. Ljusets räckvidd i exemplet i avsnitt 4 och framåt är från 2026-12-24; de gällande värdena står i `World/data/tiles.json` (noterat 2027-01-02).

## 1. Vad ett tile-set är

Ett set består av **tiles** (golv, väggar, väggovansida, dörrar, fönster) och **möbler** (allt som ställs eller läggs i rummet, även mattor). Det är en mapp med alla bilder för en miljö, till exempel `dungeon` (biblioteket), `tavern` eller `village` (utomhus). Den levereras, kontrolleras och läggs in som en enhet:

```
web/static/assets/scene/sets/<set>/
  manifest.json
  floor_stone_0.png ...
  wall_stone_left_0.png ...
  obj_table_front_right.png ...
```

- En platt mapp, lösa PNG-filer med alfa (RGBA). Ingen färdig atlas: klienten bygger den.
- Filnamnet börjar med bildens typ. Setnamn och material skrivs med små bokstäver utan understreck.
- `manifest.json` har en post per PNG med filnamnet som nyckel:

```json
{ "floor_stone_0.png": { "source": "egen", "tool": "FLUX.2-klein-4B", "licence": "...", "created": "2026-12-24", "seed": 1234 } }
```

`seed` kan bytas mot `prompt_file`. Licensen måste tillåta att filen sprids vidare, eftersom repot är publikt.

## 2. Geometri (gemensam för allt)

Alla mått är pixlar i filen. Klienten visar dem i halv storlek. Ett rum är 15 × 15 rutor,
väggarna inräknade.

| Mått | Värde |
|---|---|
| Projektion | isometrisk 2:1, en enda kameravinkel |
| En ruta i golvplanen | diamant 256 × 128 |
| Höjdenhet 1 (en kubs lodräta kant) | 128 |
| En kub, 1 × 1 ruta med höjd 1 | 256 × 256 (visas 128 × 128) |
| Hög vägg, höjd 2 | 256 |
| Låg vägg, höjd 1 | 128 |
| Ljus i bilden | jämnt, från övre vänster, inga kastskuggor och ingen glöd |

Ruta `(x, y)` i golvplanen hamnar på skärmen vid `sx = (x − y) · 128`, `sy = (x + y) · 64`. Rad 0 är alltså rummets bakre högra sida och kolumn 0 den bakre vänstra.

**Kubmåttet är en pixelkonvention** (beslutat 2026-12-24), inte en exakt projektion: en exakt kub med en 256 px bred diamant skulle ha 157 px lodrät kant. Rita därför efter måtten här och inte efter en 3D-kamera.

## 3. Bilderna i ett set

`<m>` är materialet, `<n>` numret från 0.

| Del | Filnamn | Storlek | Antal |
|---|---|---|---|
| Golv | `floor_<m>_<n>.png` | 256 × 128 | 3 varianter per material |
| Hög vägg | `wall_<m>_left_<n>.png`, `wall_<m>_right_<n>.png` | 129 × 320 | 4 per sida, en sammanhängande remsa |
| Låg vägg | `wallLow_<m>_left_<n>.png`, `..._right_<n>.png` | 129 × 192 | 4 per sida |
| Väggens ovansida | `wallCap_<m>_<n>.png` | 256 × 128 | 1 till 3 |
| Dörr, fönster | `door_<m>_left_<n>.png`, `window_<m>_right_<n>.png` | 129 × 320 | 1 per sida |
| Möbel | `obj_<namn>_front_right.png`, `obj_<namn>_back_right.png` | se avsnitt 5 | 1 per vy |
| Effekt | `fx_<namn>.png` + `.json` | 4 × 64 × 64 | per ljuskälla med flamma |

**Former**
- Golv och väggovansidor fyller en diamant. Inget utanför den. Golv och ovansidor ska gå ihop utan söm mot grannrutan.
- En väggbit är ett parallellogram: 128 brett plus 1 px överlapp. `left` stiger åt höger, `right` faller åt höger, båda med lutningen 1:2. Filen är 64 px högre än väggen.
- Väggbit 0 till 3 följer på varandra utan söm, och 3 går ihop med 0.

**Effekter:** JSON-filen är `{"frames": 4, "w": 64, "h": 64, "fps": 8, "loop": true}`. Basen står stilla i nedre mitten (högst 3 px rörelse).

Figurer och ikoner hör inte till ett rums-set. De följer stilguiden, avsnitt 11.

## 4. Så sätter klienten ihop ett rum

1. **Ett tecken i golvplanen är en ruta**, och en ruta har en sak. En sak kan ta upp flera rutor (avsnitt 5).
2. **Golv under allt.** Under möbler, dörrar och platser ritas rummets vanligaste golv. Därefter de platta möblerna i listordning, och sist allt som står på golvet.
3. **En väggruta är ett block:** en `right`-bit på den nedre vänstra sidan, en `left`-bit på den nedre högra och `wallCap` överst. En sida som gränsar mot en annan väggruta ritas inte. Då behövs inga hörnbitar.
4. **Höjd efter läge:** sista raden och sista kolumnen får låg vägg, resten hög.
5. **Dörr i bakre vägg:** `door`-biten ersätter sidan mot rummet (`right` på rad 0, `left` i kolumn 0). **Dörr i främre vägg** ritas som en öppning med golv.
6. **Varianter:** golvet väljs ur rutans koordinater, så att alla ser samma rum. Väggbitarna tas i ordningen 0, 1, 2, 3 längs väggen.
7. **Möblernas riktning:** för en avlång möbel avgör blockets form (avsnitt 5). För en kvadratisk vänds framsidan från närmaste vägg. Med väggen bakom till vänster används `front_right`, med väggen bakom till höger samma bild speglad. Utan vägg intill används `front_right`.
8. **Väggmonterat** (fackla): rutan ritas som vägg, och möbeln hängs på sidan mot rummet. Flamman läggs i fästets topp.

## 5. Möbler

### Höjd

`height` räknas i rutsidor, där 1 är 128 px i filen: stol och bord 1, garderob och vägg 2. **Höjd 0 betyder platt:** man går över den och saker kan stå på den. `walkable` ska vara `true` för en möbel med höjd 0 och `false` för en högre, annars underkänns `tiles.json`.

### Storlek i rutor

En möbel tar upp en rektangel av hela rutor. Storleken står i `tiles.json` som `"size": [b, d]`, där `b` räknas längs `x` och `d` längs `y`, så som möbeln står i bilden `front_right`. Utan `size` är den `[1, 1]`.

I golvplanen fyller man rektangeln med möbelns tecken. Här är `B` en bokhylla (`[1, 2]`) mot vänstra väggen och `T` ett bord (`[2, 1]`):

```
"########",
"#......#",
"#B..TT.#",
"#B.....#",
"########",
```

- För en möbel större än `[1, 1]` är varje sammanhängande område med samma tecken **en** möbel, och området ska vara exakt `b × d` eller `d × b`.
- `d × b` betyder att möbeln är vriden: klienten speglar bilden.
- Två likadana möbler intill varandra får varsitt tecken i `Legend`, båda med samma namn.
- Möbler på `[1, 1]` räknas en per ruta, som förut.
- `walkable` gäller alla rutor som möbeln tar upp.

### Platta möbler (mattor)

De skrivs inte i golvplanen utan i rummets `FlatThings`, så att annat kan stå på dem. Varje post är namnet, den övre vänstra rutan och om möbeln är vriden:

```csharp
public IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings =>
    [("rug", 2, 2, false)];
```

Hela möbeln ska ligga inom planen och inte på en vägg. Överlappar två ligger den senare överst.

### Bilden

- Bredden är exakt fotavtryckets: `(b + d) · 128` px. Höjden är fri, och tomrum runt möbeln är genomskinligt.
- Bildens underkant ligger i fotavtryckets nedersta hörn, `b · 128` px från vänsterkanten. Möbler mindre än sina rutor centreras i dem.
- Stående möbler har två vyer. Fram- och bakvy är lika höga (±5 %) och lika breda (±12 %). Vänstervyerna fås genom spegling.
- Platta möbler har en vy.

| Sak | `size` | Bildens bredd (px) | `height` |
|---|---|---|---|
| Stol | 1 × 1 | 256 | 1 |
| Bord | 2 × 1 | 384 | 1 |
| Kista, tunna, kruka | 1 × 1 | 256 | 1 |
| Bokhylla | 1 × 2 | 384 | 2 |
| Garderob | 1 × 1 | 256 | 2 |
| Vägvisare (`signpost`, byn) | 1 × 1 | 256 | 2 |
| Städ (`anvil`, smedjan) | 1 × 1 | 256 | 1 |
| Matta | 3 × 2 | 640 | 0 |

`height` avser möbelns kropp: 1 är 128 px lodrätt från golvet. Bildens höjd blir större, eftersom fotavtryckets diamant ligger under. En stols ryggstöd får sticka upp över höjden.

## 6. Koppling till spelet

`World/data/tiles.json` säger vilka rutor som finns. Ett set ska ha en post för varje sak det innehåller, annars kan ingen golvplan använda den.

| Fält | Betydelse | Läses av |
|---|---|---|
| nyckeln | namnet i rummets `Legend` | servern |
| `kind` | `floor`, `wall` eller `object` (möbel, även matta) | servern kontrollerar, klienten ritar |
| `walkable` | om man kan gå på rutan | servern |
| `size` | `[b, d]` rutor, förvalt `[1, 1]` | servern kontrollerar, klienten ritar |
| `set` **(nytt)** | setets mapp | klienten |
| `sprite` | filnamnets grund, se nedan | klienten |
| `height` | höjd i rutsidor, 0 till 16; 0 är platt | servern kontrollerar, klienten ritar |
| `light` | `color`, `radius` (rutor), `flicker` | klienten |
| `mount` **(nytt)** | `"wall"` för väggmonterat | klienten |
| `effect` **(nytt)** | effektens namn, till exempel `torch_flame` | klienten |

| `sprite` | Filer |
|---|---|
| `floor_stone` | `floor_stone_<n>` |
| `wall_stone` | `wall_stone_left/right_<n>`, samt `wallLow_`, `wallCap_`, `door_` och `window_` med materialet `stone` |
| `table` (object) | `obj_table_front_right`, `obj_table_back_right` |
| `rug` (object, höjd 0) | `obj_rug_front_right` |

Exempel:

```json
"torch_wall": { "kind": "object", "set": "dungeon", "sprite": "torch_wall", "size": [1, 1], "walkable": false, "height": 2,
                "mount": "wall", "effect": "torch_flame",
                "light": { "color": "#ffb060", "radius": 4, "flicker": 0.05 } }
```

## 7. Första setet: `dungeon` (biblioteket i mockupen)

| Del | Filer |
|---|---|
| Golv | `floor_stone_0` till `2` |
| Väggar | `wall_stone` och `wallLow_stone`, 4 bitar per sida, och `wallCap_stone_0` |
| Dörr | `door_stone_left_0`, `door_stone_right_0` |
| Fackla | `obj_torch_wall_front_right`, `fx_torch_flame` |
| Möbler | `bookshelf`, `table` (med ljus och bok), `chair`, `chest`, `barrel`, `plant`, `rug` (storlekar i avsnitt 5) |
| Lista i rummet | `rug` i `FlatThings` |

## 8. Godkänt när

1. `python -I tools/art/check_assets.py web/static/assets/scene/sets/<set> --sheet blad.png` går igenom.
2. Mats har godkänt kontaktbladet och setet i ljusdemon.
3. Varje post i `tiles.json` som pekar på setet har sina filer (ses för hand, kontrollen gör det inte).

Kontrollen mäter mått, form, sömmar, ljus, mättnad och manifest, men inte smak. En möbels **bredd** måste stämma med `size`; höjden är fri och `height` är ett riktmärke för proportionerna.

## 9. Vad som måste ändras innan specifikationen gäller

Klart 2026-12-24: servern klarar `size`, `height` och `FlatThings`, och bildkontrollen känner `wallCap`, väggnamn med material och möblernas bredd.

| Kvar | Ändring |
|---|---|
| `tiles.json` | Fälten `set`, `mount` och `effect`. |
| Klienten (G3) | Reglerna i avsnitt 4. |

## 10. Begränsningar i första versionen

- **Bara platta saker kan ha något ovanpå sig.** Ljuset och boken på bordet målas som en del av bordet.
- **Bara rektanglar:** en L-formad möbel görs som två.
