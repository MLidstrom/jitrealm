# Plan: grafisk klient enligt mockupen

**Datum:** 2026-12-23, ändrad 2026-12-24 (D1, D3, D4 och D5); status uppdaterad 2026-12-27; D4 ändrad 2026-12-27; detaljerad grafik uppskjuten 2026-12-27; status avstämd mot koden 2026-12-29; status avstämd 2026-12-30 och 2026-12-31
**Status (2027-01-02):** Tillkommet sedan 2026-12-31: man kan sätta sig på marken, och ett klick på marken öppnar en meny. Människor är skelett som böjs i stället för färdiga gångrutor. Ljuset från eldar, facklor och lyktstolpar når längre och tonar ut mjukt. Möblerna har samma perspektiv som rummen. Provet på telefon är gjort och godkänt (G3.16, G5.11). Biblioteket är jämfört med mockupen och godkänt (G5.17), och alla åtta rummen är godkända (G7.x.7). **Planen är klar:** stilguiden (G1.20) och designgranskningen (G8.11) är godkända, och slutavstämningen (G8.12) är gjord. G0.5, G2 och G7.x.1 till G7.x.3 är inte avbockade, för grafiken gjordes på en annan väg. Uppskjutet: målade djur och monster utom katten, och granskning av rummen utanför byn.

**Testat 2027-01-01:** .NET 1454 godkända och inga överhoppade (med PostgreSQL), webbens enhetstest 83 av 83, bildkontrollens test 47 av 47, jämförelsebilderna 7 av 7, typkontroll och designlint utan fel.

**Status (2026-12-31):** Besluten D1 till D6 är tagna. G4 är gjord. Figurerna (G6) är gjorda enligt [plan_modular_characters_2026-12-29.md](plan_modular_characters_2026-12-29.md), och föremålens ikoner (G5.8) syns i ryggsäcken. Biblioteket från mockupen finns, nordöst om torget (G7.0). Vandringen genom byn med musen är testad från början till slut (G7.2). **Kvar för utvecklaren:** G8.12, som väntar på G8.11. **Kvar för Mats:** G1.20, prov på telefon (G3.16, G5.11), jämförelsen med mockupen (G5.17), godkänna rummen (G7.x.7) och signera granskningen (G8.11). G2 gjordes på en annan väg (se under G2). Utgångsläget i avsnitt 1 beskriver 2026-12-23.

**Tidigare hel testkörning (2026-12-30 före 14:35, med piltangenterna):** .NET 1367 godkända och 31 överhoppade, e2e 58 av 58, webbens enhetstest 71 av 71, bildkontrollens test 45 av 45, typkontroll och designlint utan fel. GitHub kör .NET-testen på Linux och Windows: godkänt 2026-12-30 17:09. Lighthouse kördes separat (G8.8).

**Beslut 2026-12-27:** den detaljerade grafiken väntar tills allt annat är klart. Det gäller G2, G6, bilderna i G3.7 och G7, ikonerna i G5.8 och punkterna om ritaren och stilguiden (G0.5, G1.16, G1.20). Scenen ritas med de enkla formerna så länge. Övriga punkter fortsätter. **Läget 2026-12-29:** golv, väggar och möbler har ändå målats (2026-12-28 och 29), tillsammans med rumseditorn. Figurer och ikoner var då inte ritade. **Läget 2026-12-30:** de är ritade.
**Målgrupp:** utvecklare, den som tar fram grafiken och den som godkänner (Mats)
**Mål:** webbklienten ska se ut och fungera som mockupen (bild, 2026-12-23): isometrisk scen med fackelljus, kartor och knappar till vänster, karaktär och föremål till höger, text och kommandorad under scenen.
**Detaljerad punktlista:** avsnitt 11.
**Bygger på:**

- [style_guide_graphics_2026-12-23.md](style_guide_graphics_2026-12-23.md): hur bilderna ska se ut och kontrolleras
- [handover_art_brief_2026-12-23.md](handover_art_brief_2026-12-23.md): överlämning till den som ritar
- [plan_client2_isometric_2026-12-21.md](plan_client2_isometric_2026-12-21.md): servern, protokollet och scenens uppbyggnad. Den här planen **ersätter inte** den. Den lägger ihop den med mockupens gränssnitt och egen grafik, och ändrar två av dess beslut (avsnitt 3).
- [plan_web_mobile_client_2026-12-21.md](plan_web_mobile_client_2026-12-21.md) (kallas 1.0): appen som scenen byggs in i

## 1. Utgångsläge (kontrollerat 2026-12-23)

**Finns redan i webbklienten** (`web/src/lib/`): rumsvy med personer och utgångar (`RoomPanel`, `ExitList`), karta av besökta rum (`MapSheet`, `map.ts`, rum med x/y/z), karaktärspanel med HP och XP och ryggsäck (`CharacterPanel`), temaval (`ThemeSelect`: system, daylight, dusk, contrast), textflöde, kommandofält och kommandopalett, inställningar, PWA, 22 e2e-tester.

**Finns inte:**

| Mockupens del | Läge |
|---|---|
| Isometrisk scen, ljus, sprites | Inget. `pixi.js` är inte installerat i `web/`. Bara en fristående demo utanför repot. |
| Klass (Trollkarl) | Spelet har inga klasser. Sökning i `World/` och `Mud/` gav ingen träff. |
| Mana | Finns inte i spelet. |
| Statusrader (Lätt stegring, Magiskt skydd) | Spelet har inga statuseffekter. |
| XP mot nästa nivå (2 340 / 6 000) | Protokollet skickar bara `xp`. Formeln finns som privat `CalculateXpForLevel` i `World/std/player.cs`. |
| Ikon per föremål | `Item` i protokollet har ingen ikonnyckel. |
| Riktningsknappar, snabbval med tangenter (I, S, H) | Utgångarna är en lista, inga tangentgenvägar. |
| Titelrad och menyrad (Arkiv, Visa, ...) | Det är fönsterram för ett skrivbordsprogram. Webbappen har det inte. |

**Grafik som finns** (provbilder utanför repot, `C:\Users\matsl\sprite-test`): ett prov på golv, vägg och stol i målad stil, utomhusgolv (gräs, väg, kullersten, åkerjord) och en ljusdemo. Inget av det är införlivat i appen.

## 2. Mockupen del för del

| Del i bilden | Gör så här | Fas |
|---|---|---|
| Scenen: isometriskt rum, två höga väggar bak, **låga väggar fram** | Renderas i Pixi. Bakre kanterna höga, främre kanterna låga (halv höjd), bestäms av position, inte av planen. Ny bit i stilguiden. | G1, G3 |
| Facklor med varmt, flimrande ljus och mörk omgivning | Mörkt lager med utsparade ljus (verifierat i demon), flimmer ±5 %. Ljuskällor anges i `tiles.json`. | G3, G4 |
| Möbler: bokhylla, bord med ljus och bok, stol, kista, tunna, kruka, matta, dörr | Föremålssprites enligt storlekstabellen. Matta är ett golvdekal. Dörr är en väggbit. | G2, G7 |
| Vänster: **Platser** (miniatyrkarta med markerat rum) | Befintlig karta, fast i kolumnen på bred skärm. | G5 |
| Vänster: **Riktningar** (pilar och mittknapp) | Fyra pilar efter rummets utgångar (avstängda när utgång saknas), mittknapp = `look`. Upp/ned när sådana utgångar finns. | G5 |
| Vänster: **Snabbval** med tangenter | Inventarium, Status, Hjälp, Inställningar. Genvägar bara när kommandofältet inte har fokus. | G5 |
| Vänster: **Tema** | Befintlig `ThemeSelect`. | G5 |
| Mitten: textflöde och `>`-prompt under scenen | Befintliga `Transcript` och `Composer`. Scen ovanför. | G5 |
| Höger: **Karaktär** (namn, nivå, HP, XP) | Befintlig data. XP-stapeln får mål (`xpNext`, nytt fält). | G5 |
| Höger: Klass, Mana, Status | Status visar verkliga fakta. Klass och mana är ett eget spelprojekt senare (**D2**). | G5 |
| Höger: **Inventarium** med ikoner | Ny ikonnyckel per föremål och ikonbilder. | G5, G7 |
| Titelrad och menyrad (Arkiv, Visa, Handlingar, Hjälp) | Byggs i sidan på bred skärm (**D3**). Fönsterknapparna (minimera, maximera, stäng) byggs inte: dem äger webbläsaren eller den installerade appen. | G5 |
| Mörkblå paneler, temaval "Dark Blue" | Nytt tema som är förvalt (**D1**). | G5 |
| Svenska i menyer, paneler och knappar | Följs inte: gränssnittet är på engelska (**D4**, ändrat 2026-12-27). | G5 |
| Rummet i bilden: biblioteket i slottet | Blir ett riktigt rum i världen (**D5**). | G2, G7 |

## 3. Ändringar mot tidigare planer

| Fråga | Tidigare beslut | Nu |
|---|---|---|
| Grafik | "Fria CC0-paket" (klient 2.0, avsnitt 2) | **Egen grafik** i målad stil, ritad av en annan LLM enligt stilguiden. CC0-paket kan fortfarande fylla luckor om licensen är i ordning. |
| Egen grafik | "Ingår inte i första versionen" (klient 2.0, avsnitt 2.1) | Ingår. Det är hela poängen med mockupen. |
| Grafikrisk | Figurer är största risken, avgörs i fas 0 | Gäller fortfarande, och är nu tyngre eftersom vi gör figurerna själva (G6). |

| AI-genererad konst | 1.0, avsnitt 2.12, förbjuder "AI-genererad konst" bland dekorativa illustrationer, och även glöd | Provbilderna är AI-genererade och scenen har fackelglöd. **Avgjort 2026-12-26 (G0.8):** AI-ritad grafik är tillåten. Förbudet mot AI-genererad konst i 1.0 gäller inte spelets grafik. |

Klient 2.0-planen har fått en hänvisning hit (G0.6).

## 4. Beslut (G0)

**Beslutat 2026-12-23:** Mats svarade "kör på dina förslag" på D1 till D6. Kolumnen Förslag blev då det som gällde. En del är beroende av svar utanför Mats: se D6 och G0.5.

| Nr | Fråga | Beslut (förslaget antaget) | Varför |
|---|---|---|---|
| D1 | Paneler och färger: mockupens blåsvarta fönster, eller 1.0:s designriktning Postmark (teman daylight, dusk, contrast och regeln "inga AI-tells", avsnitt 2.12 i 1.0)? | **Ändrat 2026-12-24:** följ bilden. Ett nytt mörkblått tema ("Dark Blue") blir förvalt; daylight, dusk och contrast finns kvar. | Mockupen är målet. Det går emot förbudet mot "generisk mörk dashboard" i 1.0, avsnitt 2.12, som därför får ett skrivet undantag (G5.19). |
| D2 | Klass, Mana, Status: bygga i spelet eller utelämna? | Utelämna klass och mana. Visa "Status" som verkliga fakta (oskadad/skadad efter HP, i strid, borta, i grupp, rykte). **2026-12-24:** klass, mana och statuseffekter tas som ett eget spelprojekt senare. | Nya spelsystem är en spelförändring, och dem godkänner du separat. Inget i klienten får visa data som saknas. |
| D3 | Titelrad och menyrad? | **Ändrat 2026-12-24:** ja, byggs i sidan enligt bilden. | Mockupen är målet. Menyvalen leder till funktioner som redan finns; inga döda val. |
| D4 | Språk i gränssnittet: mockupen är på svenska, 1.0 har engelska (`i18n/en.ts`). | **Ändrat 2026-12-27:** engelska är förvalt språk, i gränssnittet (`i18n/en.ts`) som i speltexten. i18n läggs till senare, med svenska som ett av språken; `i18n/sv.ts` finns kvar till dess. (2026-12-24 till 2026-12-27 var gränssnittet på svenska.) | Mockupen är målet för gränssnittet. Att översätta världen, NPC:ernas språk och språkreglerna ingår inte. |
| D5 | Vilka rum ska se ut som mockupen först? | **Ändrat 2026-12-24:** biblioteket blir ett riktigt rum och tas först, eftersom dess bilder görs i G2. Sedan de fyra i klient 2.0 (stigen, torget, krogen, affären) och därefter smed, postkontor och gård. | Det är rummet i mockupen. Var det ska ligga i världen är inte avgjort (G0.9). |
| D6 | Vem ritar, och med vilka verktyg? | Den andra LLM:en enligt överlämningen. Jag bygger kontrollerna och koden. | Vad den kan göra (bildverktyg, Python) är fortfarande inte känt (G0.5). |

## 5. Faser

Dagar är grova uppskattningar för en utvecklare eller ritare. Ingen är mätt. G2 och G6 kan gå parallellt med G3 till G5 och är den som oftast avgör tidtabellen.

### G0. Beslut (0,5 dag)

D1 till D6 ovan besvaras och planen uppdateras. Klart när alla har ett svar skrivet i avsnitt 4.

### G1. Stilguide och kontroll klara (2 dagar)

1. Lägg till i stilguiden: **låg vägg** (främre kant, halv höjd, samma sheering), **dörr** (väggbit med öppning, mått), **fackla** (väggsprite plus flamma i 4 bildrutor, 64 × 64 px), **matta** (golvdekal i diamantformat), **fönster** (väggbit), **figur** (fyra riktningar, stillbild plus gångcykel, 220 px hög, 4 vyer genom fram och bak plus spegling), **ikon** (64 × 64 px, genomskinlig, samma ljus), **animationsformat** (PNG-remsa plus JSON).
2. Utöka `tools/art/check_assets.py` med slagen `wallLow_`, `door_`, `fx_`, `char_`, `icon_` och motsvarande negativa prov (felaktiga filer som måste underkännas).
3. Bestäm kamerakravet för objekt så att fram- och bakvy kan jämföras (idag fångas inte olika vinkel automatiskt).
4. Skriv `web/static/assets/LICENSES.md` och mappstrukturen `web/static/assets/scene/`.

Klart när: guiden är version 1 (inte utkast), kontrollen passerar referensuppsättningen och underkänner alla negativa prov.

### G2. Provrummet i grafik (3 till 5 dagar, ritaren)

Biblioteket från mockupen som mål: stengolv, tegelväggar (hög och låg), dörr, två fackelsprites, bokhylla, bord med föremål, stol (2 vyer, vänster genom spegling), kista, tunna, kruka, matta. Allt går genom grindarna i stilguiden, avsnitt 8.

Klart när: alla filer passerar kontrollen, en människa har godkänt dem i ljusdemon, och de ligger i `web/static/assets/scene/` med manifest.

### G3. Scenmotor i klienten (5 dagar)

**Kräver ditt godkännande att installera `pixi.js` (8.x, cirka 94 MB i `node_modules`; målet för koden i bygget är högst 200 KB gzip enligt klient 2.0, ej mätt).**

1. `web/src/lib/scene/`: `projection.ts` (2:1, klick till ruta och tillbaka), `order.ts` (ritordning), `lighting.ts` (mörkt lager, ljus, flimmer), `assets.ts` (laddning, atlas), `Scene.svelte` (Svelte äger tillståndet, Pixi ritar).
2. Provsida `web/src/routes/design/scene/` med ett inkodat rum, utan server.
3. `import 'pixi.js/unsafe-eval'` först, enligt klient 2.0 avsnitt 7 (CSP). Kontrollera att CSP-hasharna i bygget fortfarande stämmer.
4. Lat laddning, så att första sidladdningen inte växer (1.0:s Lighthouse-budget).
5. `prefers-reduced-motion`: inget flimmer, inga glidande rörelser.
6. Enhetstester (`node:test`): projektion fram och tillbaka, ritordning, ljusberäkning. E2E-test med skärmbild.

Klart när: provrummet ritas som i demon (ljus, flimmer ±5 %), klick ger rätt ruta, 60 bilder per sekund på dator och minst 30 på en vanlig telefon (mäts på riktig enhet, ej i test med programvarurendering), och budgeterna håller.

### G4. Server: golvplaner, position och ljus (10 dagar)

Det här är klient 2.0 fas 1 till 3, utan ändringar i innehållet: `IHasFloorPlan`, `FloorPlanReader`, `PositionService`, `PathFinder`, `WalkService`, protokollet (`scene`, `scene_update`, `walk`, `step`, `bubble`) och testerna i dess avsnitt 10. Tillägg för mockupen:

- `tiles.json` får fälten `kind` (`floor`, `wall`, `object`, `decal`; dörrar anges i planens `Doors`), `material`, `sprite` och `light` (`color`, `radius`, `flicker`).
- `scene` får `ambient` (0 till 1, mörker från `TIME_D`) och en lista över ljuskällor.
- Dolda utgångar skickas som vägg (har eget test, klient 2.0 avsnitt 4.4).

Klart när: avsnitt 10 i klient 2.0 är grönt, och en dold utgång inte går att läsa ut ur trafiken.

### G5. Gränssnitt enligt mockupen (7 till 9 dagar)

1. Bred skärm (≥ 1100 px): tre kolumner enligt avsnitt 2 ovan. Mitten: scen överst (ungefär hälften), därunder textflöde och kommandofält.
2. Protokoll: `xpNext` i spelartillståndet och `icon` per föremål (bakåtkompatibelt, ny `features`-nyckel behövs inte om fälten är valfria).
3. Riktningsknappar, snabbval med tangenter, kollapsbar scen (mobil: högst 45 % av höjden, hoppar ihop när tangentbordet är uppe).
4. Status enligt D2.
5. Mörkblått tema (D1), titelrad och menyrad (D3) och engelskt gränssnitt (D4).
6. Tester: designlint (`npm run design:lint`), axe, e2e för varje kolumn, tangenter, skärmbild på 1536 × 1024.

Klart när: sidan jämförd med mockupen visar alla delar i avsnitt 2 utom klass och mana (D2), och alla befintliga tester går igenom.

### G6. Figurer (6 till 10 dagar, ritaren, mest osäker)

Spelare och NPC:er i fyra riktningar med gångcykel. Först kvalitetsprov med **två** figurer (en människa, katten) innan fler görs. Om de inte klarar kameravinkelkravet i G1 används enkla spelpjäser med namnskylt (reserv från klient 2.0, avsnitt 8) tills vidare.

Klart när: en figur går i fyra riktningar utan synliga hopp och ryms i storlekstabellen.

### G7. Grafik och golvplaner för byn (10 till 15 dagar, ritaren och en utvecklare)

I ordning: biblioteket, stigen, torget, krogen, affären, smeden, postkontoret, gården. Per rum: golvplan i rummets `.cs`, nödvändiga bilder (nya bilder levereras i omgångar genom grindarna), granskning i ljusdemon. Utomhus: gräs, väg, kullersten och åkerjord finns redan som prov. Övergångar mellan underlag blandas i koden ur en mask och ritas inte.

Klart när: klient 2.0, avsnitt 11, punkt 1 till 3 är uppfyllda i stigen, torget, krogen och affären.

### G8. Samspel, polering och härdning (6 dagar)

Klickmenyer och pratbubblor (klient 2.0 fas 5), dag och natt och väder i ljuset, prestanda och mobil, tillgänglighet (allt i scenen går att göra med text), Lighthouse, e2e med skärmbilder, dokumentation. Klart när klient 2.0, avsnitt 11, är uppfyllt och 1.0:s kvalitetsgrindar fortfarande håller.

## 6. Beroenden och ordning

```
G0 ─► G1 ─┬─► G2 ──────┬─► G3 ─────────┐
          └─► G6       └─► G7 ◄─ G4    ├─► G8
                            G5 ────────┘
```

- G3 kan börja med platshållare men blir klar först med bilderna från G2.
- G4 kräver ingen grafik; servern och protokollet är byggda.
- G5 bygger på webbappen från 1.0 som redan finns, och kan göras före scenen. Då visar mitten bara text, och ikonerna kommer när de är ritade.
- G7 kräver både bilderna (G2) och golvplanerna (G4).
- Summa ungefär 50 till 67 arbetsdagar för hela planen, främst beroende på G6 och G7.

## 7. Grindar (gäller varje fas)

- **Bilder:** automatisk kontroll (`tools/art/check_assets.py`), kontaktblad, mänsklig granskning i ljusdemon. En fil som kontrollen underkänner granskas inte.
- **Kod:** `dotnet test`, `npm test`, `npm run check`, designlint, axe, e2e, Lighthouse-budgetar. `RoomChannelLintTests` och `LanguageLintTests` ska fortsatt gå igenom.
- **Säkerhet:** servern litar aldrig på klienten (`walk` utanför plan avvisas), dolda utgångar läcker inte, CSP är oförändrad förutom Pixis undantag.
- **CI:** nya jobb (bildkontroll, e2e med skärmbilder) läggs till först efter att du godkänt kostnaden. GitHub Actions kostar pengar.

## 8. Mät mot mockupen

Mockupen är ett mål, inte en pixelkopia. G5 och G8 är klara först när en granskare, med mockupen bredvid, kan bocka av:

1. Scenen ligger överst i mitten med textflöde och prompt under.
2. Bakre väggar höga, främre låga, mörk omgivning.
3. Minst två ljuskällor med varmt, flimrande ljus som syns på sten och trä.
4. Karta, riktningsknappar och snabbval i vänster kolumn med tangenter.
5. Karaktär, status och inventarium med ikoner i höger kolumn.
6. Samma ljusriktning och samma kameravinkel på allt i scenen.
7. Temaval fungerar och alla teman uppfyller kontrast (1.0, avsnitt 2.10).
8. Samma innehåll fungerar på mobil, med hopfällbar scen.
9. Mörkblått tema förvalt, titelrad och menyrad, gränssnittet på engelska.
10. Biblioteket går att besöka i spelet och liknar rummet i bilden.

## 9. Risker

| Risk | Följd | Åtgärd |
|---|---|---|
| Figurer blir olika från olika vinklar | Spelet ser ofärdigt ut | Prov med två figurer före serieproduktion (G6), reserv med spelpjäser |
| Den andra LLM:en kan inte köra kontrollen eller skapa bilder | G2, G6 och G7 stannar | Fråga innan G2 vad den kan. Annars gör jag skripten som genererar, och den granskar och beskriver |
| Konstkvaliteten driver över tid | Bilder passar inte ihop | Referensuppsättning, kontrollens band justeras när setet växer, ny granskning vid varje omgång |
| Scenen är tung på mobil | Hackig, varm telefon | Mät i G3 på riktig enhet, lägre upplösning och färre ljus som reserv |
| Mockupens innehåll (klass, mana) lovar mer än spelet gör | Förväntan som inte kan infrias | D2 |
| Det mörkblå temat går emot reglerna i 1.0, avsnitt 2.12 | Designlint eller granskningen underkänner sidan | Skrivet undantag för spelvyn (G5.19), övriga regler gäller |
| Färdiga väggar och golv upprepas synligt | Tråkigt, "kopierat" golv | Tre varianter per material och mer sammanhängande textur, granskas i G7 |
| Pixi och CSP | Renderaren startar inte | `unsafe-eval`-importen och test i G3 |

## 10. Nästa steg

Läget 2027-01-02: planen är klar, och alla granskningar är gjorda. Nästa steg är att spela med inbjudna spelare på testservern.

## 11. Detaljerad arbetsplan i punktform

Så här används listan: en punkt bockas av först när dess test går igenom och dess "klart när" är uppfyllt. Ansvar står i hakparentes: **[C]** jag (kod, kontroller, dokument), **[R]** den som ritar, **[M]** Mats (beslut, godkännande, granskning). `(ny)` betyder att filen inte finns än. Sökvägar är förslag där de inte redan finns i repot. Inget committas eller pushas utan att Mats säger till, och installationer och nedladdningar kräver godkännande i förväg.

### G0. Beslut

- [x] G0.1 [M] Svara på D1 (paneler och färger) och skriv svaret i avsnitt 4.
- [x] G0.2 [M] Svara på D2 (klass, mana, status). Utan svar byggs inget av dem.
- [x] G0.3 [M] Svara på D3 (titel- och menyrad) och D4 (gränssnittsspråk). (Ändrade 2026-12-24.)
- [x] G0.4 [M] Svara på D5 (rumsordning) och D6 (vem som ritar, och med vilka verktyg).
- [ ] G0.5 [C] Fråga ritaren vad den kan: skapa bilder, köra Python, läsa filer. Skriv svaret i planen och i avsnitt 9.
- [x] G0.6 [C] Uppdatera klient 2.0-planen: grafikbeslutet (avsnitt 2) och "ingår inte" (avsnitt 2.1), med hänvisning hit.
- [x] G0.7 [C] Uppdatera planen med besluten. Klart när avsnitt 4 saknar obesvarade rader. (Gjort 2026-12-23. G0.5 återstår och blockerar G2.)
- [x] G0.8 [M] Avgör om förbudet mot AI-genererad konst i 1.0, avsnitt 2.12, gäller spelscenens grafik (avsnitt 3). Skriv svaret i båda planerna. Blockerar G2. (Avgjort 2026-12-26: AI-ritad grafik är tillåten.)
- [x] G0.9 [M] Var ska biblioteket ligga i världen (vilket rum leder dit)? Blockerar G7 för biblioteket. Byn har inget slott, så beskrivningen behöver passa platsen. (Beslut 2026-12-30: genom en ny dörr från torget. Den ligger i nordöst. Sänkans port låg på den platsen och nås därför nu österut från ängen i stället för från stigen.)
- [x] G0.10 [M] Titelradens namn. (2026-12-30: "JitRealm", Mats beslut. Det gäller också startsidan, appens namn och sidan som visas utan nät. Byn heter fortfarande Millbrook.)

### G1. Stilguide och kontroll klara

**Stilguiden (version 1)**

- [x] G1.1 [C] Låg vägg: föreslagen storlek 129 × 192 px (halv höjd, 128 px, plus 64 px för lutningen). Samma skevning som hög vägg. Regel: bakre kanter höga, främre kanter låga.
- [x] G1.2 [C] Dörr: väggbit med öppning, samma mått som hög vägg. Öppen och stängd variant bestäms senare.
- [x] G1.3 [C] Fönster: väggbit, samma mått, glas utan inbakad ljusstrimma.
- [x] G1.4 [C] Fackla: sprite för fästet (en bild) och flamman i 4 bildrutor, 64 × 64 px, genomskinlig. Flamman får ingen glöd inbakad, glöden gör klienten.
- [x] G1.5 [C] Matta: golvdekal i diamantformat, 256 × 128 px, genomskinlig kant. Tre mattstorlekar (1×1, 2×1, 2×2 rutor) följer av upprepning, inte av nya bilder.
- [x] G1.6 [C] Figur: höjd 220 px, två vyer (framåt-höger, bakåt-höger), vänster genom spegling. Per vy en stillbild och en gångcykel på 4 bildrutor. Leveransformat: en PNG-remsa per vy och en JSON med bildrutornas mått.
- [x] G1.7 [C] Ikon: 64 × 64 px, genomskinlig, samma ljusriktning och palett. Standardikoner per sort (vapen, sköld, ring, ljus, mynt, mat, nyckel, bok).
- [x] G1.8 [C] Animationsformat: PNG-remsa plus JSON (`frames`, `fps`, `loop`). Samma format för fackla och gångcykel.
- [x] G1.9 [C] Kamerakrav för föremål: skriv ett mätbart krav (fotavtryckets lutning och bredd/höjd-förhållande) som gör att fram- och bakvy kan jämföras med kontrollen.
- [x] G1.10 [C] Ljuskällornas data: `light.color`, `light.radius`, `light.flicker` (fast ±5 %). Dokumentera i guiden så att ritaren vet att glöd inte ska ritas.

**Kontrollen** (`tools/art/check_assets.py`)

- [x] G1.11 [C] Nya slag: `wallLow_`, `door_`, `window_`, `fx_` (animationsremsor), `char_` (figurer), `icon_`, `decal_` (mattor). Varje med mått, form, ljus- och mättnadsband.
- [x] G1.12 [C] Remsor: kontrollera att bildrutorna är lika stora, att ankarpunkten ligger fast mellan rutorna och att JSON stämmer med bilden.
- [x] G1.13 [C] Kamerakravet från G1.9 som automatisk kontroll (så långt det går att mäta).
- [x] G1.14 [C] Negativa prov för varje nytt slag: minst en medvetet felaktig fil per kontroll som måste underkännas. Spara dem som test, inte bara som engångskörning.
- [x] G1.15 [C] Kontrollens egna tester: `tools/art/test_check_assets.py` (ny), körs med `python -I tools/art/test_check_assets.py`. 35 tester, alla gröna 2026-12-23.
- [x] G1.16 [C] Lägg in justerade ljus- och mättnadsband efter att G2 gett fler prover. Gör det aldrig för att få en fil att passera. (2026-12-30: Mats beslutade att bilderna i spelet är måttet. Banden är satta efter dem, med negativa prov, och ett test håller spelets bilder inom dem. Guidens avsnitt 11.11.)

**Gjort 2026-12-23 (utom G1.20, och G1.16 som blev klar 2026-12-30).** Måtten är i guidens avsnitt 11.

**Struktur och dokument**

- [x] G1.17 [C] Skapa `web/static/assets/scene/` (ny) med undermapparna `floor/`, `wall/`, `object/`, `char/`, `icon/`, `fx/`.
- [x] G1.18 [C] Skapa `web/static/assets/LICENSES.md` (ny): källa, verktyg, licens och datum per fil. Manifestet per mapp är sanningskällan och licensfilen är en sammanfattning som skrivs när filer läggs in.
- [x] G1.19 [C] Gör stilguiden till version 1 och ta bort "utkast"-märkningen. (Guiden är märkt version 1 och väntar på godkännandet i G1.20.)
- [x] G1.20 [M] Läs och godkänn guiden. Klart när G1.1 till G1.19 är gjorda och kontrollen passerar alla referensfiler och underkänner alla negativa prov. (2027-01-02: godkänd av Mats.)

### G2. Provrummet i grafik

**Läget 2026-12-29.** Ingen punkt är avbockad. Golv, väggar, dörr, fönster och möbler finns, men i `web/static/assets/materials/`, inte i `scene/`. De är genererade med Gemini via OpenRouter och packade med `tools/art/materials/` (se dess `README.md`), inte av ritaren enligt överlämningen. De har inte körts genom `check_assets.py`. Möblerna har bild i fyra riktningar, och vägglampan har bild framifrån och bakifrån. Flamman i fyra rutor (G2.4) och tillbehören ljus och bok (G2.5) finns inte som egna bilder.

- [ ] G2.1 [C] Skicka den slutliga överlämningen (`handover_art_brief_2026-12-23.md` uppdaterad efter G1) till ritaren.
- [ ] G2.2 [R] Golv: stengolv, tre varianter, 256 × 128 px.
- [ ] G2.3 [R] Väggar: tegel, fyra högbitar (vänster) och fyra (höger) i en sammanhängande remsa, samt motsvarande låga bitar.
- [ ] G2.4 [R] Dörr och två fackelsprites (fäste plus 4 flamrutor).
- [ ] G2.5 [R] Föremål: bokhylla, bord, stol (framåt-höger och bakåt-höger), kista, tunna, kruka, ljus och bok som tillbehör, matta.
- [ ] G2.6 [R] Kör `check_assets.py <mapp> --sheet blad.png` tills allt går igenom. Lämna in kontaktbladet.
- [ ] G2.7 [C] Lägg in filerna i ljusdemon (`C:\Users\matsl\sprite-test\pixi-demo`, utanför repot) och rendera en skärmbild.
- [ ] G2.8 [M] Granska i ljusdemon mot referensbilden. Underkänn hellre än "tillräckligt bra".
- [ ] G2.9 [C] Flytta godkända filer till `web/static/assets/scene/` med manifest. Klart när alla filer passerar kontrollen och är godkända av Mats.

### G3. Scenmotor i klienten

**Förberedelse**

- [x] G3.1 [M] Godkänn installation av `pixi.js` 8.x (nedladdning från npm, cirka 94 MB i `node_modules`). (Godkänt 2026-12-26.)
- [x] G3.2 [C] `npm install pixi.js` i `web/` och notera versionen i `package.json`. (Klart 2026-12-26: `pixi.js` 8.24.0.)
- [x] G3.3 [C] Läs Pixi-dokumentationen för den installerade versionen innan koden skrivs (rendertexturer, blandningslägen `erase` och `add`, `unsafe-eval`). (Klart 2026-12-26.)

**Moduler** (alla i `web/src/lib/scene/`, ny mapp)

- [x] G3.4 [C] `projection.ts`: ruta till skärm `sx = (x − y) · 128`, `sy = (x + y) · 64` (dubbel storlek), och omvänt för klick. Ingen Pixi-beroende, så att den går att testa. (Klart 2026-12-26.)
- [x] G3.5 [C] `order.ts`: ritordning efter `x + y`, sedan höjd, så att högre föremål ritas rätt mot lägre. (Klart 2026-12-26: ordningen räknas på varje sakers golvyta, så att även långa föremål hamnar rätt.)
- [x] G3.6 [C] `lighting.ts`: mörkt lager i en `RenderTexture`, ljus som utsparade mjuka cirklar (`blendMode = "erase"`), varm additiv glöd, flimmer ±5 % med tre sinusvågor (värden: `0,025·sin(7t) + 0,015·sin(17t) + 0,008·sin(31t)`, olika fas per ljus). Mörkernivån styrs av ett tal. (Klart 2026-12-26: beräkningen i `lighting.ts`, ritningen i `renderer.ts`.)
- [x] G3.7 [C] `assets.ts`: laddar bilderna efter manifest, bygger en bildatlas, skalar till skärmens upplösning. (Klart 2026-12-28, på annat sätt: `loadLibrary` i `design.ts` läser `materials.json`, `objects.json` och bildkartorna i `assets/materials/`, som `tools/art/materials/pack.py` bygger. Upplösningen sätts i `renderer.ts`. De sparade bilderna i `visual.spec.ts` täcker det.) (2026-12-29: en sprite map per material och en bild per möbel i `objects/`. `design.ts` hämtar bara det rummet behöver, packar upp utanför huvudtråden och släpper det som varken det nuvarande eller förra rummet använder. Testat i `web/test/design.test.ts`.)
- [x] G3.8 [C] `walls.ts`: väljer hög eller låg vägg efter kant (bakre hög, främre låg). (Klart 2026-12-26: främre väggar är en halv rutsida höga.)
- [x] G3.9 [C] `Scene.svelte`: Svelte äger tillståndet, Pixi ritar. Bygg ner och bygg om utan minnesläckor (`destroy`). (Klart 2026-12-26: komponenten heter `SceneView.svelte`. Minnesläckor är inte mätta.)
- [x] G3.10 [C] Lat laddning: Pixi och bilder hämtas först när scenen visas. Kontrollera att första sidladdningens budget är oförändrad. (Klart 2026-12-26: Pixi ligger i egna filer som inte förladdas. Lighthouse: start 99, spel 94.)
- [x] G3.11 [C] `prefers-reduced-motion`: inget flimmer, ingen glidande rörelse (hopp). (Byggt 2026-12-26, inte testat i webbläsare med inställningen på.)
- [x] G3.12 [C] `import 'pixi.js/unsafe-eval'` före all annan Pixi-kod, och kontrollera att CSP och dess hashar håller. (Klart 2026-12-26: e2e ritar scenen under serverns CSP utan konsolfel.)

**Provsida och tester**

- [x] G3.13 [C] `web/src/routes/design/scene/+page.svelte` (ny): ett inkodat rum utan server, med reglage för mörker, radie och flimmer. (Klart 2026-12-26.)
- [x] G3.14 [C] Enhetstester i `web/test/` (`node:test`): projektion fram och tillbaka, ritordning, val av vägghöjd, ljusberäkning. (Klart 2026-12-26: `web/test/scene.test.ts`.)
- [x] G3.15 [C] E2E i `web/e2e/scene.spec.ts` (ny): sidan laddar utan konsolfel, klick på rutan ger rätt ruta, skärmbild. (Klart 2026-12-26.)
- [x] G3.16 [M] Prova provsidan på en riktig telefon (bildhastighet, värme, läsbarhet) och beskriv vad du ser. (2026-12-31: spelet lyssnar bara på den egna datorn, och inloggning från en annan enhet kräver https. En väg dit återstår att välja.) (2027-01-02: Mats provade spelet på sin telefon, på testservern över https. Gången flöt och texten gick att läsa. Inga mätvärden togs.)
- [x] G3.17 [C] Mät kodstorlek (gzip) och grafikstorlek mot målen i klient 2.0, avsnitt 7. Klart när provrummet ritas som i demon, klick ger rätt ruta, 60 bilder per sekund på dator och minst 30 på telefon, och budgeterna håller. Om inte, skriv in det uppmätta värdet och justera målet med skäl. (2026-12-26: Pixi är ungefär 131 KB gzip, mot målet 200 KB. Bildhastighet och grafikstorlek är inte mätta.) (2026-12-29: mappen `assets/materials/` är ungefär 4,1 MB, mot målet 1,5 MB i klient 2.0, avsnitt 7. Målet nås inte.) (2026-12-29 09:46: med hämtning per rum laddar stigen 269 KB, torget 651 KB till och krogen 1 224 KB till, mot förut 4,1 MB direkt. Alla bilder tillsammans är fortfarande 4,1 MB.) (2026-12-30: grafiken en ny spelare hämtar, möbler och figurer tillsammans: stigen 0,7 MB, med torget 1,5 MB, med krogen 3,2 MB och med affären 3,8 MB. Allt som finns är 4,6 MB material och 5,5 MB figurer. Målet 1,5 MB håller alltså för de första två rummen men inte för hela byn. Bildhastigheten är fortfarande inte mätt.) (2026-12-30 11:27: bildhastigheten mätt i Edge på Mats dator medan figuren går i stigen, torget och krogen: 100 bilder per sekund i alla tre, och 95 % av bilderna kom inom 10,4 ms. Samma resultat i telefonstorlek, 390 × 844 med tre pixlar per punkt och processorn sänkt till en fjärdedel. Det andra provet är inte en telefon: grafikkretsen var datorns. Kvar innan punkten bockas av: en riktig telefon, G3.16, och beslut om grafikmålet.) (2027-01-02: provet på telefon är gjort och gången flöt, men bildhastigheten mättes inte där.) (2027-01-02, Mats beslut: målet 1,5 MB gäller de två första rummen, inte hela byn. Ommätt samma dag med skelettfigurerna och de nya möblerna: stigen 0,5 MB, med torget 1,4 MB, med krogen 2,7 MB och med affären 3,2 MB. Målet håller.)

### G4. Server: golvplaner, position och ljus

Det här är klient 2.0 fas 1 till 3. Följ dess avsnitt 4 till 6 och 10. Punkterna nedan är tillägg och kontrollistan.

**Golvplan och bildlista**

- [x] G4.1 [C] `Mud/IHasFloorPlan.cs` (ny): `FloorPlan`, `Legend`, `Doors`, `Spots`. Endast vanliga typer, så sandlådan behöver inga undantag.
- [x] G4.2 [C] `Mud/Spatial/FloorPlanReader.cs` (ny): tolkar och kontrollerar (lika långa rader, högst 32 × 32, alla tecken kända, varje synlig utgång har dörr, dörrar och platser går att nå, varje namn i `tiles.json`).
- [x] G4.3 [C] `World/data/tiles.json` (ny): `kind`, `material`, `sprite`, `walkable`, `height`, `light` (`color`, `radius`, `flicker`). `WorldWatcher` bevakar filen. (Klart 2026-12-24: `WorldWatcher` läser om filen och kontrollerar inlästa rum mot den; en trasig fil lämnar den gamla listan i bruk. Tile-namnen är platshållare tills G2 ger riktiga bilder.)
- [x] G4.4 [C] Fel i en plan: rummet får ingen scen, wizards får veta varför (som vid kompileringsfel). (Klart 2026-12-24: `Mud/Spatial/FloorPlans.cs`; felet loggas och skrivs till inloggade wizards vid nästa tick. Testat i `FloorPlanWorldTests`; själva utskriften till en wizard i spelet är inte provad för hand.)
- [x] G4.5 [C] Tester: ojämna rader, okänt tecken, dörr utan utgång, onåbar dörr, tom plan.
- [x] G4.20 [C] Saker på flera rutor (`size` i `tiles.json`), höjd i rutsidor (0 = platt) och platta saker för sig (`FlatThings`), enligt [spec_tileset_2026-12-24.md](spec_tileset_2026-12-24.md). (Klart 2026-12-24, testat i `FloorPlanTests` och `FloorPlanWorldTests`.)

**Position, gång och rörelse**

- [x] G4.6 [C] Händelsen `Moved(objectId, från, till)` i `Mud/ContainerRegistry.cs`. (Klart 2026-12-24.)
- [x] G4.7 [C] `Mud/Spatial/PositionService.cs` (ny): `objectId -> (rum, x, y)`, bara i minnet, räknas om efter omstart. (Klart 2026-12-24.)
- [x] G4.8 [C] Ingångsdörr, startplats, föremål som släpps och NPC:er med plats i `Spots`, enligt klient 2.0, avsnitt 5.1. (Klart 2026-12-24, testat i `PositionTests`. Dolda utgångars dörrar räknas som vägg.)
- [x] G4.9 [C] `PathFinder.cs` (BFS, fyra riktningar) och `WalkService.cs` (ett steg per 250 ms, nytt mål ersätter gammalt). (Klart 2026-12-24, testat i `PositionTests` med en klocka som testet styr; inte provat i en körande server.)
- [x] G4.10 [C] Automatisk förflyttning när tal, gåva eller anfall riktas mot någon (kroken i `Mud/Perception/RoomNotifier.cs`). `look` flyttar ingen. Handlingen väntar aldrig. (Klart 2026-12-24: tal, gåva och anfall testade som händelser, `tell` även som kommando.)
- [x] G4.11 [C] Tester: position efter `go`, `goto`, `summon`, `follow`, `flee`, spawn, inloggning och omladdning. Vägsökning med spärrat och upptaget mål. Omladdning där en figurs ruta blir vägg. (Klart 2026-12-24: `JitRealm.Tests/PositionTests.cs`. Inloggning har inget eget test genom servern; det går samma väg som spawn, `Containers.Add`.)
- [x] G4.12 [C] Kontrollera att `RoomChannelLintTests`, `LanguageLintTests` och hela testsviten går igenom oförändrade. (Klart 2026-12-24: 1132 gick igenom och 31 hoppades över för att ingen Postgres finns.)

**Protokoll**

- [x] G4.13 [C] Nya meddelanden i `Mud/Network/Web/WebProtocol.cs`: `scene`, `scene_update`, `bubble` (server) och `walk`, `step` (klient). Ny `features`-nyckel `"scene"`. (Klart 2026-12-25: `SceneBuilder.cs`, testat i `SceneTests` och `WebServerTests`. `walk` med `exit` går till dörren och kör sedan `go`.)
- [x] G4.14 [C] `scene` bär dessutom `ambient` (0 till 1, från `TIME_D`) och en lista över ljuskällor med färg, radie och flimmer. (Klart 2026-12-25. `ambient` är 0,25 på natten och 1 på dagen, i steg om 0,05.)
- [x] G4.15 [C] Dolda utgångar skickas som vägg. Eget test som genomsöker allt som skickas. (Klart 2026-12-25: `SceneTests.NothingSentNamesAHiddenExitAndItsDoorIsWall`.)
- [x] G4.16 [C] Gränser: `walk` och `step` får egen gräns (förslag 10 per sekund), mål utanför planen avvisas, `bubble` följer `ignore`, `whisper` och `chat` ger ingen bubbla, tysta rum (`IQuietRoom`) har ingen scen. (Klart 2026-12-25: gränsen är 10 per sekund. Att gå kräver samma kroppsställning som `go`.)
- [x] G4.17 [C] Hel `scene` ryms inom 64 KB. Test med största tillåtna plan. (Klart 2026-12-25: högst 120 figurer, 256 platta saker och 64 ljus skickas; test med full 32 × 32-plan.)
- [x] G4.18 [C] Spegla typerna i `web/src/lib/protocol.ts` och tillståndet i `web/src/lib/game.svelte.ts`. (Klart 2026-12-25: typer, `scene.ts`, `walk` och `step` i `game.svelte.ts`. Ingenting ritar scenen än.)
- [x] G4.19 [C] Ändra två rum som provrum: `World/Rooms/village_square.cs` och `World/Rooms/tavern.cs` får golvplaner. Klart när avsnitt 10 i klient 2.0 är grönt, ingen dold utgång kan läsas ut, och telnet och SSH är oförändrade. (2026-12-25: golvplanerna finns och testas, ingen dold utgång skickas och telnet/SSH är oförändrade. Kvar: frontendtesterna i avsnitt 10 (projektion, ritordning, scen av och på), som kräver att scenen ritas.) (Klart 2026-12-27: frontendtesterna finns. Projektionen och ritordningen testas i `web/test/scene.test.ts` och scen av och på i `web/e2e/play.spec.ts`. .NET 1154 godkända och 31 överhoppade (Postgres), webb 28 av 28, e2e 36 av 36.)

### G5. Gränssnitt enligt mockupen

**Server- och protokolltillägg**

- [x] G5.1 [C] `xpNext`: nytt gränssnittsmedlem (drivrutinen får bara använda interface) som ger XP för nästa nivå ur `CalculateXpForLevel`. Skicka i spelartillståndet. Test. (Klart 2026-12-26: `IHasLevelGoal`, fältet `xpNext`. Testat i `WebServerTests`.)
- [x] G5.2 [C] Ikonnyckel per föremål: valfritt gränssnitt `IHasIcon.IconKey` (ny, virtuellt på `ItemBase`), annars standard efter sort. Skicka `icon` på `Item`. (Klart 2026-12-26: `IHasIcon`, fältet `icon`. Nyckeln får bara bestå av små bokstäver, siffror och understreck.)
- [x] G5.3 [C] `web/src/lib/protocol.ts`: `xpNext?` och `icon?` som valfria fält. (Klart 2026-12-26.)

**Layout och komponenter**

- [x] G5.4 [C] Bred skärm (≥ 1100 px): tre kolumner i `web/src/routes/play/+page.svelte`. Vänster: platser, riktningar, snabbval, tema. Mitten: scen, textflöde, kommandofält. Höger: karaktär, status, inventarium. (Klart 2026-12-26: tre kolumner. Panelen för rummet (personer och socialt), som mockupen inte visar, öppnas som låda med knappen Rum.)
- [x] G5.5 [C] `MiniMap.svelte` (ny): den befintliga kartlogiken (`map.ts`) inbäddad i kolumnen, med markerat rum. `MapSheet` finns kvar för små skärmar. (Klart 2026-12-26.)
- [x] G5.6 [C] `DirectionPad.svelte` (ny): fyra pilar efter rummets utgångar (avstängd när utgång saknas, med tillgänglig förklaring), mittknapp = `look`, upp och ned när sådana utgångar finns. (Klart 2026-12-26. Andra utgångar, som `southwest`, ligger kvar som knappar under texten.)
- [x] G5.7 [C] `QuickActions.svelte` (ny): Inventarium (I), Status (S), Hjälp (H), Inställningar. Genvägar gäller bara när kommandofältet inte har fokus. (Klart 2026-12-26.)
- [x] G5.8 [C] `CharacterPanel.svelte`: staplar för HP och XP med `xpNext`, ikoner i inventariet, utrustade föremål markerade. (2026-12-26: staplarna, `xpNext` och markeringen av utrustade föremål finns. Ikonerna väntar på bilderna.) (2026-12-29: servern skickar `icon`, men ingen komponent ritar den ännu.) (Klart 2026-12-30: `Inventory.svelte` visar ikonen, med en allmän bild för det som saknar egen.)
- [x] G5.9 [C] `StatusPanel.svelte` (ny): enligt D2 (verkliga fakta: oskadad eller skadad, i strid, borta, i grupp, rykte). (Klart 2026-12-26.)
- [x] G5.10 [C] Svenska texter i `web/src/lib/i18n/sv.ts` (ny), förvalt språk; `en.ts` finns kvar. Sidan märks `lang="sv"` och textflödet `lang="en"`. E2E-testerna anpassas. Kontrollera att designlint klarar svenska (D4). (Klart 2026-12-26. Kommandon, speltext och serverns skäl vid registrering är på engelska.) (Ersatt 2026-12-27, D4: engelska är förvalt och visas; `sv.ts` är inte vald någonstans.)
- [x] G5.11 [C] Mobil: scenen högst 45 % av höjden, hopfällbar, fälls ihop när tangentbordet är uppe (via `visualViewport`). (2026-12-26: höjden och knappen är testade vid 360 px. Att scenen fälls ihop när tangentbordet är uppe är byggt men inte provat på en telefon.) (2027-01-02: provat av Mats på telefon, scenen fälls ihop när man skriver.)
- [x] G5.12 [C] Surfplatta (700 till 1099 px): två kolumner med paneler som lådor, som i 1.0. (Klart 2026-12-26: under 1100 px är panelerna lådor, testat vid 820 px.)
- [x] G5.13 [C] Ingen scen (rum utan golvplan): mitten visar bara text, som 1.0. (2026-12-26: testat i startrummet, som då saknade golvplan. Testet går sedan 2026-12-27 till ängen.)

**Utseende enligt bilden**

- [x] G5.18 [C] Mörkblått tema ("Dark Blue") i `web/src/app.css` och `web/src/lib/theme.ts`, förvalt för nya användare; ett redan gjort val behålls. Kontrast enligt 1.0, avsnitt 2.10 (D1). (Klart 2026-12-26: temat heter `darkblue`. Axe går igenom, och kanter har minst 3,4:1 mot ytorna. Den som redan har öppnat klienten har ett sparat val och får välja temat själv.)
- [x] G5.19 [C] Skriv undantaget för det mörkblå temat i 1.0, avsnitt 2.12, och uppdatera designlint om den fäller det (D1). (Klart 2026-12-26.)
- [x] G5.20 [C] `TitleBar.svelte` och `MenuBar.svelte` (nya): titel och menyerna Arkiv, Visa, Handlingar, Hjälp. Förslag på innehåll skrivs och godkänns innan de byggs. Fullt tangentbordsstöd; på smal skärm en menyknapp. Inga fönsterknappar (D3). (Klart 2026-12-26. Godkänt innehåll: Arkiv: installera appen (när webbläsaren erbjuder det), inställningar, logga ut. Visa: karta, tema, textstorlek, visa klockslag. Handlingar: se dig omkring, inventarium, status, vilka är inne, vänner, grupp, rykte. Hjälp: hjälp, välkomstguiden, kommandon. Under 700 px ligger allt bakom en knapp.)

**Tester**

- [x] G5.14 [C] Enhetstester för riktningsknapparnas tillstånd och genvägarnas fokusregel. (Klart 2026-12-26: `web/test/controls.test.ts`.)
- [x] G5.15 [C] `npm run design:lint`, `npm run check`, `npm test`. (Klart 2026-12-26.)
- [x] G5.16 [C] E2E för varje kolumn, genvägar och hopfällbar scen. Axe på varje tema. (2026-12-26: kolumner, genvägar och axe på varje tema är testade.) (2026-12-26: hopfällning av scenen testas nu.)
- [x] G5.17 [C] Skärmbild på 1536 × 1024 för jämförelse. Klart när sidan, jämförd med mockupen, visar alla delar i avsnitt 2 utom klass och mana (D2) och alla gamla tester går igenom. [M] Jämför och godkänn. (2026-12-26: skärmbilden tas av e2e-testet (`test-results/screens/play-mockup-size.png`). Väntar på Mats jämförelse.) (2026-12-31: jämför med `play-mockup-library.png`, som visar biblioteket, mockupens rum. Bilden ovan visar torget. Skillnader som syns: tegelväggar i stället för grå sten, fem bokhyllor i stället för en, mattan ligger bredvid bordet och inte under det, snabbvalen har inga ikoner och texten går i en smalare spalt.) (2027-01-02: Mats har jämfört biblioteket med mockupen och godkänt det.)

### G6. Figurer

**Läget 2026-12-30.** Gjord enligt [plan_modular_characters_2026-12-29.md](plan_modular_characters_2026-12-29.md), som ersätter G6.1 till G6.5: människor sätts ihop av delar, alla sju bybor har egna utseenden och är godkända av Mats, och spelaren väljer sitt. Djur och monster utom katten är fortfarande enkla former.

- [x] G6.1 [R] Prov med två figurer: en människa och katten. Båda i vyerna framåt-höger och bakåt-höger, stillbild och gångcykel om 4 rutor. (Ersatt och gjort i planen för modulära karaktärer, 2026-12-30.)
- [x] G6.2 [C] Kör kontrollen (G1.11 till G1.13), granska kontaktbladet. (Ersatt och gjort i planen för modulära karaktärer, 2026-12-30.)
- [x] G6.3 [C] Spela upp gångcykeln i provsidan i fyra riktningar och leta efter hopp i fötterna och olika storlek. (Ersatt och gjort i planen för modulära karaktärer, 2026-12-30.)
- [x] G6.4 [M] Avgör: duger kvaliteten, eller används spelpjäser med namnskylt (reserven) tills vidare? (Avgjort: duger tills vidare, och byborna godkändes 2026-12-30.)
- [x] G6.5 [R] Om det duger: Tom, Lily, Bertram, butiksägare, smed och spelarfigur i några utseenden. En omgång i taget genom grindarna. (Ersatt och gjort i planen för modulära karaktärer, 2026-12-30.)
- [x] G6.6 [C] Valfritt gränssnitt `IHasSprite.SpriteKey` (ny, i drivrutinen): en figur som inte anger nyckel får standardfigur per sort (spelare, NPC, djur, monster). (Klart: `Mud/IHasSprite.cs`, används av katten.)
- [x] G6.7 [C] Skilj figurerna åt i scenen: namnskylt vid hover och klick, färgkant för vald figur. Katt, smed och krögare ska gå att skilja åt även utan bild. (Klart 2026-12-29: namnskylten visas alltid för personer och djur, och den som klickas eller väljs med tangentbordet får en guldring. Sett på provsidan.)
- [x] G6.8 [C] Klart när en figur går i fyra riktningar utan synliga hopp och ryms i storlekstabellen. (Klart 2026-12-30: fyra riktningar, provspelat av Mats.)

### G7. Byn: grafik och golvplaner

För varje rum (biblioteket, stigen, torget, krogen, affären, sedan smeden, postkontoret, gården):

- [ ] G7.x.1 [C] Skriv en lista över vilka bilder rummet behöver som inte finns än.
- [ ] G7.x.2 [R] Rita bilderna i en omgång. Utomhus: gräs, väg, kullersten och åkerjord finns som prov (tre varianter vardera, två av kullerstenens tre varianter underkänns av kontrollen och behöver bättre utsnitt).
- [ ] G7.x.3 [C] Kontroll och kontaktblad. Underkända filer går tillbaka.
- [x] G7.x.4 [C] Golvplan i rummets `.cs` (`World/Rooms/<rum>.cs`), med dörrar efter rummets utgångar och platser efter dess spawn-lista.
- [x] G7.x.5 [C] Övergångar mellan underlag blandas i koden ur en mask (gräs mot väg och så vidare). Ritas inte av ritaren. (Klart 2026-12-29: utomhus går gräs, sand, jord, åker och kullersten in ojämnt över det lägre underlaget, också i vattnet. Inte genom väggar, och sten- och trägolv behåller sin kant. `fringesOf` och `fringeAlpha` i `design.ts`, lika i rumseditorn (`view.js`). Enhetstest, e2e 40 av 40, sett på torget. Väntar på att Mats tittar.)
- [x] G7.x.6 [C] Granska beskrivning och plan mot varandra så att texten inte säger något annat än bilden. (Gjort 2026-12-28 för de rum som fanns då. Biblioteket byggdes 2026-12-30 med egen text och godkändes av Mats 2027-01-02.)
- [x] G7.x.7 [M] Granska rummet i klienten, i ljusdemon och på mobil, och godkänn. (2027-01-02: Mats har godkänt alla åtta rummen.)

Utöver det:

- [x] G7.0 [C] Biblioteket: nytt rum i `World/Rooms/` med engelsk beskrivning, utgång från den plats som G0.9 anger, möblerna från bilden som detaljer att titta på, och golvplan. Korridoren öster om biblioteket i bilden ingår inte. (Klart 2026-12-30: `World/Rooms/library.cs`, 11 gånger 10 rutor, stengolv och tegelväggar. Alla möbler i mockupen finns med och har text för Undersök. Ingen bybo arbetar där. Sparad bild `library` i `visual.spec.ts`. Väntar på att Mats tittar.)
- [x] G7.1 [C] Bokför vilka rum som är klara i en tabell i planen.

Läget 2027-01-02. "Klar" enligt G7.x.7 (granskad och godkänd) gäller byns åtta rum. Rummen utanför byn är inte granskade än. "Målad" betyder att rummet har en design som ritas med de målade golven, väggarna och möblerna. G7.x.1 till G7.x.6 bockas inte av rum för rum här.

| Rum | Fil i `World/Rooms/` | Golvplan | Grafik | Godkänt av Mats |
|---|---|---|---|---|
| Biblioteket | `library.cs` | ja | målad | ja, 2027-01-02 |
| Stigen | `start.cs` | ja | målad | ja, 2027-01-02 |
| Torget | `village_square.cs` | ja | målad | ja, 2027-01-02 |
| Krogen | `tavern.cs` | ja | målad | ja, 2027-01-02 |
| Affären | `shop.cs` | ja | målad | ja, 2027-01-02 |
| Smeden | `blacksmith.cs` | ja | målad | ja, 2027-01-02 |
| Postkontoret | `post_office.cs` | ja | målad | ja, 2027-01-02 |
| Gården | `farmhouse.cs` | ja | målad | ja, 2027-01-02 |
| Ängen | `meadow.cs` | ja | målad | nej |
| Sandstigen | `sandy_path.cs` | ja | målad | nej |
| Stranden | `sandy_beach.cs` | ja | målad | nej |
| Skogsbrynet | `whisperwood_edge.cs` | ja | målad | nej |
| Djupa skogen | `whisperwood.cs` | ja | målad | nej |
| Gravkammaren | `old_barrow.cs` | ja | målad | nej |
| Gnagarlyan | `gnaw_den.cs` | ja | målad | nej |
| Sänkans port | `hollow_gate.cs` | ja | målad | nej |
| Helgedomen | `hollow_shrine.cs` | ja | målad | nej |
| Vaktarens stuga | `keeper_hut.cs` | ja | målad | nej |
| Relikkammaren | `sunken_reliquary.cs` | ja | målad | nej |
| Limbo (tyst rum, ingen scen visas) | `limbo.cs` | ja | visas inte | nej |
| Affärens lager (tyst rum) | `shop_storage.cs` | ja | visas inte | nej |
| Krogens källare (tyst rum) | `tavern_storage.cs` | ja | visas inte | nej |
| Smedens lager (tyst rum) | `blacksmith_storage.cs` | ja | visas inte | nej |
| Mall för trollkarlshem | `generic/home.cs` | ja | målad | nej |

2026-12-27: alla rum har golvplan, och ett test (`EveryRoomOfTheWorldHasAFloorPlan`) kräver det. Sedan 2026-12-28 får nya rum från `create` och `dig` en tom plan, och `dig`, `link` och `unlink` håller planens dörrar i takt med utgångarna (`FloorPlanEditor`, test `RoomBuildingPlanTests`). Möbler läggs in för hand.

2026-12-28: beskrivningar och planer jämförda för alla rum med scen (G7.x.6). Rättat med de rutor som finns, och alla möbler har nu en text för Undersök (test `EveryPieceOfFurnitureInAShownRoomHasSomethingToSayWhenExamined`). Samma natt lades platshållarrutor till för vatten (går inte att gå på), sand, träd, säng, bänk och benhög, och de används på stranden, sandstigen, torget (bäcken med en övergång, bänkar), ängen, i skogen, stugan och lyan. Kvar utan ruta: vattenhjulet och ängens bondgård.

- [x] G7.2 [C] Klart när klient 2.0, avsnitt 11, punkt 1 till 3 är uppfyllda i stigen, torget, krogen och affären. (Klart 2026-12-30: `web/e2e/village.spec.ts` går med musen från stigen via torget till krogen och affären, möter en annan webbspelare och en på telnet, och pratar med Bertram med bubbla och text. Bertrams svar kommer från språkmodellen, som är avstängd i testet; det är provspelat. På vägen rättades att namn och bubblor låg på varandra när folk stod tätt: `web/src/lib/scene/signs.ts`.)

### G8. Samspel, polering och härdning

- [x] G8.1 [C] Klickmenyer på personer (Look, Talk, Give, Attack efter dagens regler) som skickar ett vanligt textkommando eller fyller kommandofältet. (Klart 2026-12-27: Examine, Talk, Give och Attack. Attack visas bara när `CombatRules` tillåter det. Testat i `SceneTests`, `web/test/scene.test.ts` och `web/e2e/scene.spec.ts`. Inte provat av en människa.)
- [x] G8.2 [C] Klick på en dörr: gå dit och kör sedan `go <riktning>`. Direktkommandot flyttar som förut. (2026-12-27: byggt, klick på en dörr skickar `walk` med utgången.) (2026-12-28: provspelat av Mats, fungerar.)
- [x] G8.3 [C] Pratbubblor som följer samma regler som texten (`ignore` gäller). (2026-12-27: byggt, bubblorna visas och servern följer `ignore`.) (2026-12-28: provspelat av Mats, fungerar.)
- [x] G8.4 [C] Dag och natt: `ambient` från `TIME_D` styr mörkret, och rum utomhus får dagsljus. (2026-12-27: mörkret följer `ambient` och inne/ute i `lighting.ts`.) (2026-12-28: provspelat av Mats, fungerar.)
- [x] G8.5 [C] Väder som lätt överlägg (regn, dimma) om det syns bra och inte tynger mobil. Annars utelämnas det. (2026-12-28: byggt för rum utomhus, högst 120 regndroppar och fem dimbankar, stilla vid minskad rörelse. Sett på provsidan, inte på en riktig telefon.)
- [x] G8.6 [C] Prestanda: begränsa antalet samtida ljus, sänk upplösningen på svaga enheter, mät minne vid byte av rum. (2026-12-27: högst 8 ljus brinner, de närmaste spelaren. Upplösningen är högst 2 pixlar per punkt och 1 på enheter med högst 2 kärnor eller 2 GB. Scenen ritas 20 gånger i sekunden när ingen går. Minnet mäts av e2e-testet: 25 varv mellan två rum ger ungefär 2 MB ökning när scenen byggs om och under 1 MB när den stängs och öppnas. Inte provat på en svag telefon.)
- [x] G8.7 [C] Tillgänglighet: canvasen har en textbeskrivning, allt i scenen går också att göra med text och paneler, tangentbordsstyrning av scenen, kontraster. (2026-12-27: byggt. Scenen har en textbeskrivning; en lista över personer, saker, möbler och dörrar kommer fram vid tangentbordsfokus, med piltangenter, en guldram i scenen och samma meny som vid klick. Ringen ritas svart under guld så att den syns på alla golv. Enhetstest, e2e och axe går igenom.) (2026-12-28: provspelat av Mats, fungerar. Skärmläsare är inte provad.)
- [x] G8.8 [C] Kör Lighthouse (`npm run lighthouse`), e2e med skärmbilder och axe i alla teman. (2026-12-27: e2e och axe går igenom. Lighthouse: startsidan 100/100/100/100. Spelsidan klarar allt utom prestanda, 76 mot målet 90; utan scenen 95. Sidan hoppade när scenen dök upp, det är rättat (64 till 76). Kvar är blockeringstid, cirka 0,8 s, när grafikmotorn startar på Lighthouses simulerade långsamma telefon. Inte avbockat förrän målet nås eller ändras.) (2026-12-29 09:25: körd fyra gånger med de målade bilderna. Spelsidan får 75, 75, 73 och 74 i prestanda, mot 90, och 100 i tillgänglighet, praxis och SEO. Startsidan 99 till 100 i prestanda. Blockeringstiden är 0,93 till 1,07 s i de tre körningar där den skrevs ut. I den fjärde redovisades bilderna med 0 byte över nätet. Service workern sparar dem inte i förväg (allt under assets/ undantas), så siffran beror troligen på att hämtningen går genom den. Det är inte känt om nedladdningen av cirka 4 MB räknas in i poängen. e2e och axe kördes 09:07 till 09:11.) (2026-12-29 09:46, efter hämtning per rum: 78, 79 och 80 i prestanda, blockeringstid 0,65 till 0,70 s. e2e 40 av 40, med axe.) (2026-12-30 08:52, med figurerna: spelsidan 73 i prestanda och 100 i övrigt, blockeringstid 0,99 s; startsidan 100 i allt. En körning. Tiden går åt när grafikmotorn startar. Mats avgör om målet för spelsidan ska sänkas.) (Klart 2026-12-30: Mats har satt målet till 70 med scenen och 90 utan. `npm run lighthouse` mäter båda. Tre körningar 09:24 till 09:26: 72, 73 och 72 med scenen, 91 alla tre gångerna utan. Utan scenen mäts en spelare som redan har svarat på utseenderutan; med rutan öppen blir det 83 till 84.)
- [x] G8.9 [C] Visuell regression: sparade skärmbilder av provrummet och ett rum i byn, jämförs med en tolerans. Beslut om körning i CI tas först när du godkänt kostnaden. (2026-12-28: `web/e2e/visual.spec.ts` jämför provrummet och krogen med sparade bilder, bara lokalt; hoppas över i CI. Tid, väder, andra figurer och pratbubblor hålls borta. Provat att den larmar när rummet görs mörkare eller en möbel tas bort.)
- [x] G8.9b [C] Det som skymmer spelaren tonas ner. (2026-12-29: gäller allt byggt i rummet, alltså väggar, dörrar, fönster, träd och höga möbler, när det täcker huvudet eller överkroppen. Regeln finns i `web/src/lib/scene/sight.ts`, med tester i `web/test/sight.test.ts` och en sparad bild, `behind-a-door`.)
- [x] G8.10 [C] Uppdatera dokumentationen: `README.md`, `CLAUDE.md` (gitignorerad lokalt), `web/docs/design-review.md` och klient 2.0-planen. (2026-12-27: `README.md`, `SECURITY.md`, `CONTRIBUTING.md`, `ROADMAP.md`, `CLAUDE.md`, `design-review.md` och klient 2.0-planen uppdaterade för det som är byggt. Görs om när G8 är klar. 2026-12-28: uppdaterade igen för golvplaner, platshållarrutor och väder.) (2026-12-29: `CLAUDE.md` är delad i en kort fil och `.claude/guide/`. `design-review.md` har fortfarande osignerade rader.) (Klart 2026-12-30: `README.md`, `CONTRIBUTING.md`, `ROADMAP.md`, `design-review.md`, `.claude/guide/` och klient 2.0-planen stämmer med det som är byggt.)
- [x] G8.11 [M] Signera granskningen i `web/docs/design-review.md` för de skärmar som nu finns. (2026-12-31: flera av granskningsbilderna visade de enkla formerna, för de togs innan grafiken var hämtad. `pages.spec.ts` väntar nu på den, och bilderna är tagna om: `web/test-results/screens/`.) (2027-01-02: Mats har godkänt alla 13 raderna i tabellen.)
- [x] G8.12 [C] Klart när klient 2.0, avsnitt 11 (alla sex punkter), är uppfyllt och 1.0:s kvalitetsgrindar fortfarande håller. (2026-12-30: punkt 1 till 4 testas i `village.spec.ts`, punkt 5 i `FloorPlanWorldTests` och `PositionTests`, punkt 6 i `SceneTests`. Prestandamålet i G8.8 är nått. Kvar innan den bockas av: G8.10 och G8.11.) (2026-12-30 11:28: en publicerad kopia av servern startar ur sin egen mapp, lägger ut alla 19 rum på kartan och lämnar ut klienten med scenens bilder. Kvar: G8.11.) (Klart 2027-01-02: G8.11 är signerad. e2e 60 av 60, Lighthouse inom gränserna, webbens enhetstest 83 av 83, bildkontrollens test 47 av 47, typkontroll och designlint utan fel. .NET-testen, med `FloorPlanWorldTests`, `PositionTests` och `SceneTests`, är gröna på Linux och Windows för samma kod.)
- [x] G8.13 [M] Ska man kunna gå med tangenter? (2026-12-30: ja, med piltangenterna. Mats beslut. WASD utgår, för S och E används redan. Ett tryck är ett steg, en nedhållen tangent fortsätter. Uppåtpilen är norr, som på kartan. Mot en vägg vänder man sig bara, och i en dörr går man ut genom den. Pilarna gäller inte när man skriver eller när fokus är i en lista, en meny eller texten. Testat i `walking.test.ts`, `WebServerTests`, `PositionTests` och `scene.spec.ts`.)

### Löpande, i varje fas

- [ ] Rapportera vad som är verifierat och vad som är antaget, och säg hur det kontrollerades.
- [ ] Inga spelförändringar utöver det som är godkänt. Nya spelsystem (klass, mana, statuseffekter) kräver ett eget beslut.
- [ ] Inga hemligheter i repot. Inga konton eller lösenord i skript.
- [ ] Ett avgränsat commit per färdig delpunkt, endast på uppmaning. Inget push utan uttryckligt ja.
- [ ] Hålla GitHub Actions-körningarna få. Bunta ihop ändringar före push.
- [ ] Stoppa servrar och demo-processer som jag startat, efter att du stängt fliken.
