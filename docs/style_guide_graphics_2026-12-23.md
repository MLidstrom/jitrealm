# Stilguide: grafik för klient 2.0 (utkast)

Skapad 2026-12-23. Status: **utkast**. Värdena nedan är förslag. De som är markerade
*(ej prövat)* har inte testats med våra verktyg och ska bekräftas av provet i avsnitt 9
innan de låses.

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
- Ingen svart kontur. Kanten får en mörkare nyans av objektets egen färg.
- Stämningen kommer från ljuset i klienten (PixiJS, se avsnitt 6), inte från bilderna.

## 2. Kamera och geometri

- En enda kameravinkel: isometrisk 2:1 (diamant dubbelt så bred som hög). Gäller allt.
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

- En gemensam palett för hela spelet, med färgramper från mörkt till ljust för sten, trä,
  metall, tyg, grönska och hud.
- Målade bilder lagras som 24-bitars PNG med alfa, men alla bilder trycks mot paletten
  (högst 256 färger) för att hålla ihop stilen *(ej prövat för målad stil)*.
- Bilderna genereras med **neutralt, jämnt ljus** och utan färgstick. Mörker och värme
  läggs på i klienten.

## 5. Ljus och skuggor i bilderna

- Fast ljusriktning i bilderna: från övre vänster. Gäller alla objekt.
- **Inga inbakade kastskuggor.** Varje stående sak får en separat mjuk kontaktskugga (en
  ovalt gradientbild) som klienten lägger under den.
- Ingen inbakad fackelglöd i bilderna.

## 6. Ljus i klienten (verifierat i demo 2026-12-23)

- Mörkt lager som ritas varje bildruta i en egen `RenderTexture`. Ljus är mjuka cirkelbilder
  med `blendMode = "erase"`, och en varm additiv glöd läggs ovanpå.
- Flimmer: tre sinusvågor, sammanlagt cirka ±5 % på radie och styrka
  (`0,025·sin(7t) + 0,015·sin(17t) + 0,008·sin(31t)`, olika fas per ljus). Starkare än
  så ansågs störande.

## 7. Så görs delarna

| Del | Metod | Skäl |
|---|---|---|
| Golv | Platt textur genereras uppifrån, formas till diamant i kod | exakt geometri, sömlöst |
| Vägg | Platt framifrån-textur, skjuvas till parallellogram i kod | alla väggar får samma höjd |
| Föremål | Modell med sprite-LoRA, fast isometrisk vy | modellen kan teckna föremål |
| Figurer | Fram- och bakvy genereras, resten speglas (fyra riktningar) | samma storlek och form |

Skälet till att golv och väggar formas i kod: i prov 2026-12-23 gav modellen golv i bra
diamantform men väggar med olika höjd och vinklar. Geometrin ska inte komma från modellen.

## 8. Arbetsgång och kvalitetsgrind

Ingen metod kan garantera god smak. Det vi kan garantera är att inget når spelet utan att
ha passerat fyra grindar, där grindarna 2 och 3 är automatiska och därför inte beror på hur
trött någon är. En sak som är underkänd i grind 2 eller 3 granskas aldrig av en människa.

1. **Skapa** med promptmallen (avsnitt 10) och spara seed, prompt och modell. Golv och vägg
   formas i kod ur platta texturer (avsnitt 7). Texturer görs sömlösa i sidled (golvet i båda
   led) och jämnas ut i ljus (ingen mörk kant) innan formning.
2. **Automatisk kontroll** med `tools/art/check_assets.py <mapp>`. Den underkänner fel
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

Den fångar **inte**: att kameravinkeln skiljer mellan två föremål (stolens fram- och bakvy
godkänns, trots att de ser olika uppifrån), att något är fult eller konstigt, eller att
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
> neutral even lighting from the upper left, no cast shadow, no black outline, no pixel art

Därefter motivet, och för föremål: "isometric 2:1 view, plain white background, game asset".
