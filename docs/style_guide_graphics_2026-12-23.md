# Stilguide: grafik för klient 2.0

Skapad 2026-12-23. Status: **version 1 (2026-12-23), väntar på Mats godkännande** (G1.20 i
[plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md)). Avsnitt 1 till 10
var utkast och bygger på provet 2026-12-23. Avsnitt 11 är nytt och definierar alla bildtyper.
Värden markerade *(ej prövat)* har inte testats med riktiga bilder och ska bekräftas av
provet i G2 innan de låses.

Syftet är att alla tiles och sprites ska se ut att höra ihop, vilket verktyg eller
vilken tjänst som än har gjort dem. Dokumentet hör ihop med
[plan_client2_isometric_2026-12-21.md](plan_client2_isometric_2026-12-21.md), avsnitt 8.
Det planen kallar "fria CC0-paket" är ett alternativ till egen generering. Vilket som
gäller avgörs separat.

## 1. Stil

**Målad, högupplöst isometrisk grafik** (som mockupen), inte pixelkonst.

- Mjuka övergångar och synlig penselkänsla i ytorna. Inga synliga pixlar vid 100 %.
- Mörk fantasy med varma, dämpade färger. Metall och sten i kalla toner, trä och tyg i
  varma, och i övrigt få mättade färger.
- **Mörk kontur** runt föremål och figurer: en tunn, mycket mörk kant, nästan svart, som i mockupen.
  Mockupen är förlagan. Golv och väggar får ingen kontur runt rutan, bara mörka fogar i ytan.
  (Ändrat 2026-12-28; tidigare gällde ingen svart kontur.)
- Stämningen kommer från ljuset i klienten (PixiJS, se avsnitt 6), inte från bilderna.

## 2. Kamera och geometri

- En enda kameravinkel: isometrisk 2:1 (diamant dubbelt så bred som hög). Gäller allt.
- Bildmodellen målar i äkta isometri (kanter med lutning 0,58), inte 2:1 (0,50). `perspective.py` i
  `tools/art/materials/` mäter och rättar möblerna när de packas (2027-01-01). Testet
  `test_the_furniture_has_the_perspective_of_the_rooms` håller kanterna inom 0,47 till 0,53.
- **Golvtile:** 128 × 64 px logiskt. Konstmaterialet görs i dubbel storlek, 256 × 128 px,
  och skalas ner i klienten (skarpt på hög-dpi-skärmar).
- **Höjdenhet:** en tile-höjd uppåt är 64 px logiskt. Ett vanligt väggsegment är 2 enheter
  (128 px) högt, och golvkanten räknas inte med.
- **Väggsegment:** en vägg är ett parallellogram, 64 px bred logiskt (128 px i dubbel
  storlek), motsvarande en golvkant. Väggen på övre vänstra kanten stiger åt höger och väggen
  på övre högra kanten faller åt höger, båda med lutning 1:2. Höjd 128 px logiskt, plus 32 px
  för lutningen.
- Ankarpunkt för alla sprites: mitten av underkanten på fotavtrycket.

## 3. Storlekstabell (fotavtryck och höjd)

**Ändrat 2026-12-24:** för möbler gäller [spec_tileset_2026-12-24.md](spec_tileset_2026-12-24.md), avsnitt 5 (hela rutor, höjd i kubsidor, bredden kontrolleras, höjden är fri). Tabellen nedan gäller människor och djur.

| Sak | Fotavtryck (tiles) | Höjd (logiska px) |
|---|---|---|
| Stol, pall | 0,5 × 0,5 | 70 |
| Bord | 1 × 1 | 60 |
| Kista, tunna | 0,75 × 0,75 | 60 |
| Bokhylla, skåp | 1 × 0,5 | 150 |
| Smedja, städ | 1 × 1 | 70 |
| Lykta, ljusstake | 0,25 × 0,25 | 40 |
| Människa | 0,5 × 0,5 | 110 |
| Katt, små djur | 0,5 × 0,5 | 35 |

Sprites skalas efter tabellen, inte efter vad modellen gav. Siffrorna är förslag *(ej
prövat mot en riktig scen)*.

## 4. Färg

- **Samma material har samma nyans.** Väggar och golv av sten utgår från samma stenfärg;
  bara ljuset skiljer dem åt (2026-12-28).
- En gemensam palett för hela spelet, med färgramper från mörkt till ljust för sten, trä,
  metall, tyg, grönska och hud.
- Målade bilder lagras som 24-bitars PNG med alfa, men alla bilder trycks mot paletten
  (högst 256 färger) för att hålla ihop stilen *(ej prövat för målad stil)*.
- Bilderna genereras med **neutralt, jämnt ljus** och utan färgstick. Mörker och värme
  läggs på i klienten.

## 5. Ljus och skuggor i bilderna

- Fast ljusriktning i bilderna: från övre vänster. Gäller alla objekt.
- **Ytor som täcker flera rutor (golv och väggar) har ingen inmålad skuggning.** Ingen ljus eller
  mörk sida på en sten, planka eller ruta, ingen ljusfläck och ingen mörkare kant. Alla varianter
  av ett material har samma färg och ljusstyrka och möter varandra utan skarv (2026-12-28).
- **Inga inbakade kastskuggor.** Varje stående sak får en separat mjuk kontaktskugga (en
  ovalt gradientbild) som klienten lägger under den.
- Ingen inbakad fackelglöd i bilderna.

## 6. Ljus i klienten (verifierat i demo 2026-12-23)

- Mörkt lager som ritas varje bildruta i en egen `RenderTexture`. Ljus är mjuka cirkelbilder
  med `blendMode = "erase"`, och en varm additiv glöd läggs ovanpå. Sedan 2027-01-01 tonar ljuset ut
  mjukt ända till kanten (`falloff` i `web/src/lib/scene/lighting.ts`), och högst åtta ljus brinner samtidigt.
- Flimmer: tre sinusvågor, sammanlagt cirka ±5 % på radie och styrka
  (`0,025·sin(7t) + 0,015·sin(17t) + 0,008·sin(31t)`, olika fas per ljus). Starkare än
  så ansågs störande då. Styrkan anges numera per ljus i `tiles.json`, och eldar och facklor har 0,08
  (cirka ±8 %, läst i filen 2027-01-02).

## 7. Så görs delarna

| Del | Metod | Skäl |
|---|---|---|
| Golv | Platt textur genereras uppifrån, formas till diamant i kod | exakt geometri, sömlöst |
| Vägg | Platt framifrån-textur, skjuvas till parallellogram i kod | alla väggar får samma höjd |
| Föremål | Modell med sprite-LoRA, fast isometrisk vy | modellen kan teckna föremål |
| Figurer | Fram- och bakvy genereras, resten speglas (fyra riktningar) | samma storlek och form |

Skälet till att golv och väggar formas i kod: i prov 2026-12-23 gav modellen golv i bra
diamantform men väggar med olika höjd och vinklar. Geometrin ska inte komma från modellen.

### Material för rumseditorn (2026-12-28)

Rum byggda i `tools/RoomEditor` använder platta texturer i stället för färdiga diamanter och
väggstycken: golv 128 × 128 och väggpanel 128 × 256 (två tilesidor hög), flera varianter per
material. Editorn och klienten snedställer dem. Texturerna ska gå ihop med varandra i sidled
(golv även i höjdled), och de samlas i sprite maps i `web/static/assets/materials/`.

## 8. Arbetsgång och kvalitetsgrind

Ingen metod kan garantera god smak. Det vi kan garantera är att inget når spelet utan att
ha passerat fyra grindar, där grindarna 2 och 3 är automatiska och därför inte beror på hur
trött någon är. En sak som är underkänd i grind 2 eller 3 granskas aldrig av en människa.

1. **Skapa** med promptmallen (avsnitt 10) och spara seed, prompt och modell. Golv och vägg
   formas i kod ur platta texturer (avsnitt 7). Texturer görs sömlösa i sidled (golvet i båda
   led) och jämnas ut i ljus (ingen mörk kant) innan formning.
2. **Automatisk kontroll** med `tools/art/check_assets.py <mapp>`. Den har 35 egna tester
   (`tools/art/test_check_assets.py`, `python -I tools/art/test_check_assets.py`) med en
   godkänd uppsättning och medvetet felaktiga filer för varje bildtyp. Den underkänner fel
   storlek, innehåll utanför diamant eller vägg-form, synlig söm mot granne, lösa fläckar,
   ljus kantkrans, fel höjd mot storlekstabellen, ljusstyrka eller färgmättnad utanför
   stilens band, samt saknad källa i `manifest.json` (källa, verktyg, licens, datum, seed).
3. **Kontaktblad:** `--sheet blad.png` ritar alla bilder på mörk och ljus bakgrund. Det gör
   att kantkransar och fläckar syns.
4. **Mänsklig granskning** mot referensbilden och i ljusdemon. Kryssa av: samma kameravinkel
   som referensen, samma ljusriktning, ingen text eller logga i bilden, inga konstiga
   detaljer (extra ben, dubbla föremål), stilen passar bredvid redan godkända bilder.
   Underkänn hellre än "tillräckligt bra".
5. **Införing:** godkända filer läggs i `web/static/assets/` tillsammans med sin
   `manifest.json`-post. Kontrollen körs på den mappen i CI innan sammanfogning *(ej
   uppsatt, kostar CI-tid, se minnesanteckningen om GitHub Actions)*.

**Vad kontrollen fångar och inte fångar**

Kontrollen provades 2026-12-23 mot sju medvetet felaktiga filer: fel storlek, golv utan
sömlös blandning, vitt golv, för liten stol, stol med lös fläck, stol med ljus kantkrans,
stol utan manifestpost och två väggbitar från olika texturer. Alla sju underkändes. Två
fel i första versionen (golv utan blandning och en liten fläck) släpptes först igenom och
trösklarna skärptes.

Kameravinkeln fångas bara delvis (se avsnitt 11.9): fram- och bakvy av samma sak måste vara lika
breda (±12 %) och lika höga (±5 %). Det underkände stolen från provet (27 % skillnad i bredd).
Den fångar **inte**: att något är fult eller konstigt, eller att
stilen driver sakta över tid. Trösklarna för ljusstyrka och mättnad är kalibrerade på ett
enda litet set (en sten, ett tegel, en stol) och ska justeras när setet växer. Sömkontroll
för golv jämför bara med grannar av samma tile. Att en vägg går att upprepa i oändlighet
(texturen sluter sig sidledes) kontrolleras inte efter formningen.

## 9. Prov som ska bekräfta utkastet

Golvtile, väggsegment och stol i målad stil enligt avsnitt 7, sedan en liten scen i
PixiJS-demon. Utfallet skrivs hit under "Resultat".

### Resultat

Prov 2026-12-23 med FLUX.2-klein-4B (4-bitars, lokalt), golv och vägg formade i kod,
stol genererad som fram- och bakvy och speglad. Bilder: `C:\Users\matsl\sprite-test\flux_out\paint_scene.png`
(utanför repot).

Fungerade:

- **Golv och vägg i kod:** geometrin blev exakt. Alla väggsegment har samma höjd, hörnet
  passar och golvet har rak kant. Det löste problemen från pixelprovet.
- **Väggsömmar åtgärdade** (andra varvet samma dag): orsaken var att bitarna lades i fel
  ordning och att varje bit hade egen kant. Nu formas hela väggen i ett stycke och delas i
  bitar med en pixels överlapp, texturen jämnas ut i ljus och sluter sig sidledes. Hörnet
  får sammanhängande tegelskift.
- **Texturer i målad stil:** bra och enhetliga (grå sten, mörkt tegel), tre av tre försök
  användbara.
- **256 färger:** en scen med 9 300 färger tryckt till 256 såg i förstoring nästan likadan
  ut. Provet är svagt eftersom scenen bara har grått och brunt.
- **Stol framifrån:** ren och i samma stil som texturerna.

Fungerade inte, eller återstår:

- **Kameravinkeln skiljer** mellan framvy och bakvy av stolen. Bakvyn ser mer uppifrån och
  är större. Speglingen löser vänster/höger men inte detta. Behöver ett stramare
  vinkelkrav i prompten eller en korrigering i efterhand.
- Bakvyn genererades med en bildreferens och innehöll en avskuren bit av referensstolen,
  som måste beskäras bort (gjordes för hand med en fast beskärning).
- **Golvet upprepas synligt** (samma tile, tydlig mönsterrepetition). Behöver flera
  varianter av tilen eller en större sammanhängande textur.
- Inte prövat: ljus från PixiJS-demon på de nya bilderna, människor och djur, dörrar och
  hörnstycken.

## 10. Promptmall

Gemensam stilmening, lägg till först i varje prompt:

> hand-painted digital illustration, soft brush texture, muted dark-fantasy colours,
> neutral even lighting from the upper left, no cast shadow, thin dark outline around objects, no pixel art

Därefter motivet, och för föremål: "isometric 2:1 view, plain white background, game asset".

## 11. Bildtyper, mått och filnamn (version 1)

Alla mått är i dubbel storlek (px). Alla bilder är PNG med alfa. Kontrollen i
`tools/art/check_assets.py` känner igen typen på filnamnets början.

### 11.1 Tabell

| Typ | Filnamn | Mått | Anmärkning |
|---|---|---|---|
| Golv | `floor_<material>_<n>.png` | 256 × 128 | Diamant, tre varianter per material, sömlös i alla led. Stengolv: fyra stenar (2 × 2) per ruta, med lika bred fog runt varje sten (2026-12-28) |
| Golvdekal (matta, fläck) | `decal_<namn>_<n>.png` | 256 × 128 | Diamant, mjuk kant tillåten, ingenting utanför diamanten |
| Hög vägg | `wall_<material>_left_<n>.png`, `wall_<material>_right_<n>.png` | 129 × 320 | Parallellogram, höjd 256 + lutning 64, 1 px överlapp åt höger |
| Väggens ovansida | `wallCap_<material>_<n>.png` | 256 × 128 | Diamant, sömlös |
| Låg vägg | `wallLow_<material>_left_<n>.png`, `wallLow_<material>_right_<n>.png` | 129 × 192 | Samma skevning, höjd 128 + lutning 64 |
| Dörr | `door_<material>_left_<n>.png`, `door_<material>_right_<n>.png` | 129 × 320 | Hög vägg med öppning. Stängd dörr i version 1 |
| Fönster | `window_<material>_left_<n>.png`, `window_<material>_right_<n>.png` | 129 × 320 | Hög vägg med fönster, ingen inbakad ljusstrimma |
| Möbel | `obj_<sprite>_<vy>.png` | bredd (b + d) · 128, höjd fri | Vyer `front_right` och `back_right`, vänster genom spegling |
| Figur, stillbild | `char_<namn>_<vy>_idle.png` | höjd 220 | Duk 128 × 240, fötterna vid nedre kanten, mitten i duken |
| Figur, gång | `char_<namn>_<vy>_walk.png` + `.json` | 4 × 128 × 240 | PNG-remsa, fötterna fasta |
| Effekt (flamma) | `fx_<namn>.png` + `.json` | 4 × 64 × 64 | PNG-remsa, basen i nedre mitten |
| Ikon | `icon_<namn>.png` | 64 × 64 | Föremålet fyller minst 48 px av ena sidan |

Filerna ligger i `web/static/assets/scene/` under `floor/`, `wall/`, `object/`, `char/`, `icon/`
och `fx/` (golvdekaler i `floor/`, låga väggar, dörrar och fönster i `wall/`). Varje mapp har
en `manifest.json`, se avsnitt 8.

### 11.2 Låg vägg (G1.1)

Rummets bakre kanter (övre vänster och övre höger) ritas med hög vägg, de främre kanterna med
låg vägg, så att man ser in i rummet (som i mockupen). Valet görs av klienten efter kantens
läge, inte i golvplanen. Inre väggar är alltid höga. Om en inre vägg täcker figuren görs den
halvgenomskinlig *(ej prövat, beslut i G3)*.

### 11.3 Dörr och fönster (G1.2, G1.3)

Samma form och mått som hög vägg, så att de byter plats med ett väggstycke. Öppna dörrar och
fönster som går att öppna ingår inte i version 1. Fönsterglaset är matt och mörkt: ljus utifrån
kommer från klientens ljus, inte från bilden.

### 11.4 Fackla och eld (G1.4)

- Fästet är ett vanligt föremål (`obj_torch_bracket_front_right.png`, väggmonterat, utan storlekskrav).
- Flamman är en effektremsa (`fx_torch_flame.png`, 4 bildrutor, 64 × 64, 8 bilder per sekund,
  upprepas). Basen i nedre mitten ligger på fästets topp.
- Ingen glöd, ljuspåverkan eller rök i bilderna. Glöden är ett additivt ljus i klienten
  (avsnitt 6) och dess färg, radie och flimmer står i `tiles.json` (G4).

### 11.5 Matta (G1.5)

Golvdekal i diamantformat, 256 × 128, mjuk kant tillåten. Större mattor görs av flera dekaler
bredvid varandra. Mattan har samma ljusriktning som golvet och inga inbakade skuggor.

### 11.6 Figurer (G1.6)

- Höjd 220 px (människa), 70 px (katt) enligt storlekstabellen. Duk för människa 128 × 240,
  fötterna på nedersta raden, mitten i duken.
- Två vyer: framåt-höger och bakåt-höger. Vänstervyerna fås genom spegling i klienten, så att
  alla fyra riktningarna har samma storlek och form.
- Djur och monster: stillbild (`_idle`) och gång (`_walk`, 4 bildrutor). I gången får fötterna inte flytta
  duken (±3 px) och höjden får variera högst 6 %.
- Människor sätts ihop av delar (`tools/art/figures/people.py`): sex kroppar med samma skelett, och
  huvuden, frisyrer och skägg som är gemensamma för alla. Det som kan färgas ritas i gråskala.
- Människor har inga gångrutor (2026-12-31). Varje del ritas en gång stående, framifrån och bakifrån,
  och klienten böjer den med ett skelett (`web/src/lib/scene/skeleton.ts`). Ben och fötter är egna
  delar. Löst tyg, förkläden och bälten ritas även i sittlägen (`KEYED`), och tygets form anges i
  `cloth`. `build.py` säger ifrån om tyg målas utanför sin form.
- Ett plagg ritas som en funktion av kroppens mått, aldrig för en viss kropp. Kontrollera nya
  delar i `contact.png` på både smal och kraftig kropp, och i gång och sittande på `/design/figures`.
- För katten och monstren gäller gångcykelns JSON: `{"frames": 4, "w": 128, "h": 240, "fps": 8, "loop": true}`.

### 11.7 Ikoner (G1.7)

64 × 64, genomskinlig, samma ljusriktning och palett som scenen. Standardikoner per sort:
vapen, sköld, ring, ljus, mynt, mat, nyckel och bok. Ett föremål utan egen ikon får
standardikonen för sin sort.

### 11.8 Animationsformat (G1.8)

En PNG-remsa (rutorna lika stora, bredvid varandra) och en JSON med fälten `frames` (minst 2),
`w`, `h`, `fps` (1 till 30) och `loop`. Samma format för effekter och gångcykler. Kontrollen
verifierar att bilden stämmer med JSON, att ingen ruta är tom och att ankarpunkten ligger fast.

### 11.9 Kamerakrav för föremål och figurer (G1.9)

Samma sak sedd framifrån och bakifrån (`front_right` och `back_right`) ska ha **samma
silhuettbredd inom 12 % och samma höjd inom 5 %**. I en isometrisk bild ger en vridning
180 grader nämligen samma storlek, så en skillnad betyder att kameran eller zoomen har
ändrats. Kravet är mätbart och underkänner stolen från provet (bredd 27 % olika). Det fångar
inte allt (till exempel en lätt ändring i lutning med oförändrad bredd), så en människa
jämför ändå vyerna på kontaktbladet.

### 11.10 Ljuskällor (G1.10)

Ljus anges i data, aldrig i bilderna. Fälten i `tiles.json` (se G4.3) är `light.color`,
`light.radius` (i rutor) och `light.flicker` (0,05 till 0,08, se avsnitt 6). Ritaren ritar aldrig
glöd, strålar eller varma ytor som ska se upplysta ut.

### 11.11 Ljus- och mättnadsband

**Beslut av Mats 2026-12-30:** bilderna som spelet använder är måttet. Banden är satta efter dem,
med lite marginal, och ersätter de snävare från 2026-12-23. Ett test
(`test_the_pictures_of_the_game_keep_the_bands`) kontrollerar att spelets bilder ligger inom dem.
Banden vidgas aldrig för att få en ny fil att passera.

| Slag | Uppmätt ljusstyrka | Band | Uppmätt mättnad | Högst |
|---|---|---|---|---|
| Möbler och föremål | 47 till 126 | 40 till 140 | 0,30 till 0,75 | 0,78 |
| Matta | 83 | 60 till 110 | 0,71 | 0,78 |
| Golv | 73 till 179 | 65 till 190 | 0,17 till 0,59 | 0,65 |
| Vägg | 78 till 169 | 60 till 180 | 0,20 till 0,59 | 0,65 |
| Dörr | 80 | 60 till 105 | 0,48 | 0,55 |
| Fönster | 105 | 75 till 135 | 0,20 | 0,30 |
| Ikon | 53 till 121 | 45 till 135 | 0,31 till 0,67 | 0,72 |
| Figur (katten) | 101 till 105 | 75 till 140 | 0,62 till 0,66 | 0,72 |

Låg vägg och väggkrön har inga egna bilder och följer väggens band. Människorna är hopsatta av
lager som färgas i klienten och mäts inte här.
