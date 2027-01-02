# Plan: karaktärer som sätts ihop av delar

**Datum:** 2026-12-29
**Status (2027-01-02):** människorna är sedan 2027-01-01 skelett som klienten böjer (`web/src/lib/scene/skeleton.ts`). Gångrutorna som beskrivs nedan används därför inte längre för människor. Man kan också sitta på marken.
**Status (2026-12-30):** besluten B1 till B9 är tagna enligt förslagen, med tillägget att huvudbonader bara köps i affären (B10). K0 är klar. K1 är godkänd tills vidare. K2 är klar: klienten sätter ihop figurer, och de kan provas på `/design/figures`. K3 är klar: servern sparar och skickar utseenden, och spelarna, Tom och Lily syns som sammansatta figurer. K4 är klar: kläder är föremål som köps i affären, och de syns på den som bär dem. K5 är klar: utseendet står i `look`, och NPC:erna känner till det. Spelare och NPC:er kan sitta på stolar och bänkar (K5b). K6 är klar: spelaren väljer utseende i en ruta. K7 är klar: alla kroppar, delar och bybor är ritade och godkända. K8 (porträtt) hoppas över tills vidare.
**Målgrupp:** utvecklare, den som ritar och den som godkänner (Mats)
**Mål:** varje spelare och bybo ska kunna ha eget kön, egen kroppsform, frisyr, ansikte och egna kläder. Byter någon kläder ska det synas i scenen, stå i `look` och kännas till av NPC:erna.
**Hör ihop med:**

- [plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md): den här planen ersätter G6.5 (ett fast antal figurer) och bygger på G6.1 till G6.4 och G6.6
- [style_guide_graphics_2026-12-23.md](style_guide_graphics_2026-12-23.md), avsnitt 11.6: dukens mått, vyer och gångrutor

## 1. Lösningen i korthet

En karaktär är ett **recept**, inte en bild. Receptet säger vilka delar figuren består av och vilka färger de har. Servern skickar receptet, och webbklienten lägger delarnas bilder ovanpå varandra till en färdig figur.

Delarna ritas av ett skript från ett gemensamt skelett. Därför passar ett nytt plagg alla kroppar, och ärmar och ben följer med i gången.

**Vi använder inte 3D i webbläsaren.** Det skulle skära sig mot de målade rummen, kräva modeller och animationer och belasta telefonen mer. Lighthouse ligger redan under målet (G8.8).

**LLM:en ritar aldrig.** Den får läsa hur folk ser ut och kan ta på och av plagg med kommandon som redan finns. Allt som syns kommer från fasta listor.

## 2. Utgångsläge (kontrollerat i koden 2026-12-29)

| Del | Läge | Följd för planen |
|---|---|---|
| Provfigurer | Bonden, spelaren och katten finns i `web/static/assets/figures/`. Spelaren är bonden med andra färger. Inget är committat eller godkänt. | Stilen måste godkännas först (K0). |
| Ritskriptet | `tools/art/figures/human.py` (före flytten `trial_opus/`) har ett 3D-skelett som projiceras och kläs med 2D-former. Måtten står som siffror mitt i koden. | Måtten måste brytas ut till en tabell per kropp. |
| Ritordning | Armen längst bort ritas före överkroppen och den närmaste efter. Bakifrån ritas huvudet före halsduken, framifrån efter. | Ett plagg blir flera delar, och ordningen skiljer mellan vyerna. |
| Kontur | Ett filter lägger en mörk kontur runt hela figuren. | Konturen måste läggas på ett sätt som fungerar när delarna ritas var för sig. |
| Klienten | `figureArt` i `design.ts` pekar ut en fast figur per sort. `Library.figure()` ger fyra bilder: stilla och gång, framifrån och bakifrån. | Den sammansatta figuren kan lämnas i samma form, så `renderer.ts` ändras lite. |
| Protokollet | `SceneEntity` har `Sprite`. `Diff` jämför poster med `!=`. | Receptet ska skickas som **text**. En lista skulle alltid räknas som ändrad. |
| Meddelandestorlek | Högst 64 KB och 120 figurer. Testet `TheLargestPlanFitsInOneMessage` vaktar gränsen. | Receptet måste vara kort, högst 160 tecken. |
| Utrustning | Platser finns för huvud, hals, kropp, rygg, armar, händer, midja, ben, fötter med flera. Spelarens utrustning sparas redan. | Kläder kan använda samma platser. |
| Kläder | **Det finns inga.** `ArmorBase` är `IAdventureOnly`, och äventyrslagret är avstängt. | En ny basklass för vanliga kläder behövs. |
| NPC:er och kläder | NPC:er kan redan `equip` och `unequip`. I omgivningsbeskrivningen (`NpcContext`) står bara namn, pose, rykte och om någon slåss eller är borta. | De vet inte hur någon ser ut. Det måste läggas till. |
| `look` på någon | Visar beskrivning, HP och "Carrying". Vad som är påtaget skiljs inte ut. | Behöver en egen rad, "Wearing". |

## 3. Beslut

| Nr | Fråga | Förslag |
|---|---|---|
| B1 | Duger provstilen? | Godkänn mannen och katten i spelet innan något annat ritas (K0). |
| B2 | Hur många kroppar? | Man och kvinna, var och en smal, normal och kraftig: 6. Börja med de två normala. |
| B3 | Barn och andra varelser? | Ingår inte. Katten och monstren behåller egna, hela figurer. |
| B4 | Färger: fritt val eller lista? | Fast lista med namn, till exempel "auburn". Då kan text och bild använda samma ord, och ingen kan skicka in egna värden. |
| B5 | Pronomen | Kroppen avgör inte pronomen. Texten fortsätter med "they" som i dag. |
| B6 | Får spelaren ändra sig efteråt? | Ja, fritt i version 1. En barberare i byn kan komma senare. |
| B7 | Vad händer med spelare som redan finns? | De får standardutseendet och erbjuds att välja vid nästa inloggning. |
| B8 | Kläder eller utseende utan föremål? | Alla har enkla grundkläder som inte är föremål. Riktiga plagg läggs på samma plats och döljer dem. Ingen är någonsin naken. |
| B10 | Huvudbonader (Mats, 2026-12-29) | Ingår **inte** i utseendet och går inte att välja när man skapar sin figur. De är föremål som köps i affären och tas på. |
| B9 | Grafiken skulle vänta till sist (2026-12-27). Gäller det här också? | Bygg systemet nu med få delar. Rita resten av delarna (K7) när allt annat är klart. |

## 4. Receptet

### 4.1 Delar

| Del | Värden i första steget | Mål | Kan bytas av |
|---|---|---|---|
| Kropp | man, kvinna (normal) | 6 | spelaren vid skapandet |
| Hud | 3 färger | 6 | spelaren |
| Ansikte | 2 | 4, varav ett äldre | spelaren |
| Frisyr | 3: kort, axellångt, fläta | 8, även flint | spelaren |
| Hårfärg | 4 | 8, även grått och vitt | spelaren |
| Skägg | inget, helskägg | 5: även mustasch, stubb, flätat | spelaren |
| Glasögon | nej | ja eller nej | spelaren |
| Grundkläder | skjorta eller tunika, byxor eller kjol, stövlar. Aldrig huvudbonad | samma, med färgval | spelaren |
| Huvudbonader | stråhatt | avsnitt 8 | bara föremål, köpta i affären |
| Övriga plagg | bälte med väska, halsduk | avsnitt 8 | föremål som tas på |

Skägg får väljas till alla kroppar.

### 4.2 Så skickas det

En rad text med fast ordning, till exempel:

```
woman_normal;skin=tan;face=2;hair=braid/auburn;top=tunic/blue/linen;bottom=skirt/grey;feet=boots/brown;head=straw_hat/straw/red
```

- Namnen består bara av små bokstäver, siffror och understreck.
- Ett plagg har upp till två färger: huvudfärgen och en andra, till exempel för ärmarna eller hattbandet. Den andra skickas bara när plagget har en, för att raden ska hålla sig kort. Längsta möjliga rad är 265 tecken, och gränsen är 270.
- Ett rum skickar högst 18 000 tecken utseenden, ungefär 140 vanliga personer. De som kommer därefter ritas i enkel form.
- En okänd del eller färg utelämnas eller får en vanlig färg. En okänd kropp ger den enkla formen.
- Servern bygger raden från grundutseendet och det som är påtaget. Klienten får aldrig själv påstå hur någon ser ut.
- Raden är också nyckeln i klientens minne: två figurer med samma rad delar bild.

### 4.3 En lista, två läsare

- `World/data/looks.json` läses av servern. Den säger vilka värden som får användas och vilka ord texten ska ha, till exempel `braid`: "a long braid".
- `web/static/assets/figures/figures.json` skrivs av ritskriptet och läses av klienten. Den säger var bilderna ligger, vilka färgtoner som finns och var huvudet sitter på varje kropp.
- Ett test ser till att allt i den första finns i den andra.

## 5. Bilderna

**Ändrat 2026-12-31:** människor har inga färdiga rutor längre. Varje del ritas stående, löst tyg även i några sittlägen, och klienten böjer delarna med ett skelett (`web/src/lib/scene/skeleton.ts`). Det som står om 16 rutor här och i avsnittet om klienten gäller inte längre. En figur tar 1 till 1,5 MB i minnet, och alla bilder väger 1,3 MB i stället för 7,5.

### 5.1 En bildfil per del

- Varje fil har **16 rutor** i bredd: stilla framifrån, gång 1 till 4 framifrån, stilla bakifrån, gång 1 till 4 bakifrån, sittande framifrån och bakifrån, och två rutor åt varje håll på väg ner (se K5b). Rutan är 128 × 240, som i stilguiden.
- Filerna är WebP. Bara den yta som en del täcker sparas, och `figures.json` säger var i rutan den hör hemma.
- En del som måste ligga både bakom och framför kroppen får flera **rader** i samma fil. En skjorta har tre: bortre ärm, överkropp och närmaste ärm.
- Vänstervyerna speglas i klienten, som i dag.

### 5.2 Ritordning, bakifrån och fram

| Sedd framifrån | Sedd bakifrån |
|---|---|
| mantel (baksidan) | ben, byxor, skor |
| långt hår bakom huvudet | bortre arm med ärm |
| ben, byxor, skor | kjol, överkropp, bälte |
| bortre arm med ärm | hals, huvud |
| kjol, överkropp, bälte, förkläde | krage, halsduk |
| hals, krage, halsduk | hår |
| huvud, ansikte, skägg, glasögon | mantel, sedan långt hår över ryggen |
| hår, huvudbonad | huvudbonad |
| närmaste arm med ärm | närmaste arm med ärm |

Ordningen står i `figures.json`, inte i klientens kod.

### 5.3 Det som sitter på huvudet ritas bara en gång

Huvudet är lika stort på alla kroppar. Frisyr, skägg, glasögon och hatt ritas därför en gång och flyttas till rätt höjd. `figures.json` anger huvudets läge för varje kropp och ruta. Ansiktena ritas i en variant för man och en för kvinna.

Kläder på kroppen måste däremot ritas för varje kropp. Skriptet gör det automatiskt.

**Uppskattat antal filer i målet:** 6 kroppar, 8 plagg × 6 kroppar, 8 ansikten och ungefär 17 delar för huvudet, alltså cirka 80 filer.

### 5.4 Färg

Delar som ska kunna färgas ritas i gråskala. Klienten översätter grått till en **färgtrappa** med mörk, mellan och ljus ton när figuren sätts ihop. Provfigurens färgbyte i `gen.py` bygger redan på sådana tregrupper.

Att bara multiplicera med en färg är enklare men ger smutsiga skuggor, särskilt på hud. Det som aldrig byter färg, som knappar och spännen, får en egen rad i filen och färgas inte.

### 5.5 Hatt och hår

En hatt på ett högt hår går igenom. Varje frisyr får därför en rad till, "under hatt", utan toppen. Hatten säger i `figures.json` om den ska användas.

### 5.6 Mått

- Figuren är i dag cirka 283 enheter hög i scenen, och dörröppningen ungefär 317. **Den högsta kroppen med hatt måste vara lägre än dörröppningen.**
- Kroppens fotpunkt är samma i alla filer.
- Bredden får växa för den kraftiga kroppen, men ingenting får gå utanför 128 px.

## 6. Servern

| Del | Vad | Var |
|---|---|---|
| `Appearance`, `LookCatalog` | Tolkar grundutseendet, kontrollerar mot listan och skriver raden i 4.2. Okända värden ger standardvärdet och en rad i loggen. Världskoden lämnar bara en textrad och behöver därför ingen av klasserna. | `Mud/Appearance.cs`, `Mud/LookCatalog.cs` |
| `IHasAppearance` | Den som har ett utseende. | nytt gränssnitt i `Mud/` |
| `IWornLook` | Ett plagg: namn på bilden, färg och om det döljer andra delar (en klänning döljer byxor). | nytt gränssnitt i `Mud/` |
| `Looks` | Lägger ihop utseende och påtagna föremål till raden och till text. **Enda stället** som gör det. | ny fil i `Mud/` |
| `ClothingBase` | Vanliga kläder: `ItemBase`, `IEquippable`, `IWornLook`. **Inte** `IAdventureOnly` och utan skyddsvärde. Färgen ligger i föremålets state och sparas därmed. | ny fil i `World/std/` |
| Spelarens val | Nyckeln `appearance` i spelarens state, på samma sätt som `profile_desc`. Ingen ändring av kontofilens format. | `World/std/player.cs` |
| NPC:ns val | Egenskap i NPC:ns fil, med grundkläder. Ett påtaget föremål ersätter grundklädseln på samma plats. | `World/npcs/*.cs` |
| Scenen | Nytt fält `Look` i `SceneEntity`, bara för den som har ett recept. `Sprite` finns kvar för katten och monstren. | `SceneBuilder.cs`, `protocol.ts` |

När någon byter kläder ändras raden, och `Diff` skickar figuren i `Changed`. Inget nytt meddelande behövs.

`appearance` får inte läsas in i `OnLoad` från koden, eftersom ändringar i en NPC:s fil då inte skulle slå igenom vid omladdning.

## 7. Klienten

1. `needsOf` samlar figurernas rader. Biblioteket räknar ut vilka filer de behöver och hämtar bara dem, med samma `load` och `keep` som för möblerna.
2. En ny modul, `web/src/lib/scene/figures.ts`, tolkar raden, väljer ordning, färgar och ritar allt på en duk med 16 rutor. Tolkning och ordning är ren logik som går att testa utan webbläsare.
3. Resultatet lämnas som `FigurePictures`. `dress()` i `renderer.ts` arbetar vidare som i dag.
4. Saknas en fil ritas figuren utan den delen. Saknas kroppen används den enkla formen.
5. Vid klädbyte visas den gamla bilden tills den nya är klar, så att figuren inte blinkar.

**Minne:** en färdig figur är 128 × 240 × 16 rutor × 4 byte, cirka 2 MB. Tjugo olika figurer i ett rum blir cirka 40 MB. Högst 40 sammansatta figurer hålls åt gången. Därutöver får resten den enkla formen.

**Hämtning:** en hel provfigur väger i dag cirka 230 KB. Många delar kan bli mer, så storleken mäts i K2 med ett tak på 400 KB för den första figuren.

## 8. Byborna som måltavla

Texterna i `World/npcs/` beskriver redan hur de ser ut. De blir provet på om delarna räcker:

| Bybo | Kropp | Hår och ansikte | Kläder |
|---|---|---|---|
| Tom | man, normal | solbränd | enkla kläder, **bredbrättad hatt**, väska |
| Lily | kvinna, normal | långt hår | enkel men modern klädsel, väska |
| Smeden | kvinna, kraftig | kort grått hår | arbetskläder, läderförkläde |
| Bertram, krögaren | man, kraftig | rött skägg i två flätor | uppkavlade ärmar, läderförkläde |
| Barnaby, handlaren | man, kraftig | flint, grå mustasch, runda glasögon | läderförkläde |
| Postmästaren | man, smal | glasögon | grön ögonskärm |
| Hollow keeper | kvinna, smal | grå fläta | mossgrön mantel, nyckelring |

Det ger listan över plagg: skjorta, skjorta med uppkavlade ärmar, byxor, kjol, stövlar, förkläde, mantel och väska. För huvudet behövs stråhatt och ögonskärm.

Provfiguren av Tom har ingen hatt i dag, trots att texten säger det. NPC:ernas huvudbonader är också riktiga föremål som de har på sig, så att det bara finns ett sätt att bära hatt.

## 9. Text och NPC:er

- **`look`:** en mening byggd av receptet före det som spelaren själv har skrivit, och en egen rad "Wearing" skild från "Carrying". För en NPC som redan har en skriven beskrivning visas bara "Wearing".
- **NPC:ernas sinnesintryck:** en kort rad per spelare i `BuildEnvironmentDescription`, till exempel `Mats looks like: a stout man with short red hair, wearing a blue shirt and a straw hat.` Högst fem personer, för att inte fylla prompten.
- **NPC:n själv:** får veta vad den har på sig.
- **Klädbyte:** `equip` meddelas redan i rummet, så NPC:erna ser händelsen.
- **En instruktion i prompten:** utseendet får nämnas när det passar, inte i varje svar.
- **Säkerhet:** raden byggs bara av ord från `looks.json`. Spelarens fria text går inte in den vägen.

## 10. Arbetsplan

[C] kod och skript, [R] ritande, [M] Mats.

### K0. Beslut och stil

- [x] K0.1 [M] Ta ställning till B1 till B9. (2026-12-29: enligt förslagen, plus B10.)
- [x] K0.2 [M] Godkänn mannen och katten i spelet: storlek, stil och gång. (2026-12-29: godkänt med förslagen.)
- [x] K0.3 [C] Rätta gången om fötterna glider. Den syns i alla delar som ritas efteråt. (2026-12-29: steget är förlängt från 23 till 31. Spelet flyttar en figur cirka 53 enheter per gångruta, så fötterna glider fortfarande, men mindre. Bildtakten provas i K2.4.)
- [x] K0.4 [C] Flytta skripten från `tools/art/trial_opus/` till `tools/art/figures/` och ta bort provnamnet.

### K1. Två kroppar i delar

- [x] K1.1 [C] Bryt ut måtten i `human.py` till en tabell per kropp: axlar, höfter, midja, längd och tjocklek på armar och ben.
- [x] K1.2 [C] Dela upp ritandet i delar enligt 5.1. Lös konturen och jämför med den odelade figuren: hopsatt ska bonden se ut som i dag. (2026-12-29: konturen läggs runt hela figuren efter ihopsättningen. Jämförelsen ligger överst i `contact.png`.)
- [x] K1.3 [R] Kvinnokroppen med eget ansikte, stilla och i gång.
- [x] K1.4 [R] Tre frisyrer, varav två långa, med raden "under hatt". Skägg och en hatt.
- [x] K1.5 [R] Skjorta, byxor, kjol och stövlar för båda kropparna, i gråskala.
- [x] K1.6 [C] Skriptet skriver filerna och `figures.json`. Samma indata ger samma filer. (2026-12-29: `build.py`, 25 filer, 1,4 MB. Kontrollerat med två körningar. Kroppen väger mest, 260 till 290 KB, eftersom underkläderna sparas i färg. Den krymps i K2.5 för att klara taket på 400 KB.)
- [x] K1.7 [C] Kontaktblad: alla kombinationer, och ett urval på kullersten och trägolv i fyra riktningar. (2026-12-29: `combinations.png`, `floors.png` och `contact.png` i `tools/art/figures/`. Ingen del är avklippt i kanten.)
- [x] K1.8 [M] Godkänn kontaktbladet. (2026-12-29: duger för tillfället, kan ändras senare.) **Håller inte kvinnan eller det långa håret stannar vi här** och väljer annat sätt att rita.

### K2. Klienten sätter ihop

- [x] K2.1 [C] `figures.ts`: tolka raden, ordna delarna, välj filer. Enhetstester, även för trasiga rader.
- [x] K2.2 [C] Färgtrappan och ihopsättningen på en duk.
- [x] K2.3 [C] Koppla till `Library` med hämtning, minnesgräns och städning. (2026-12-29: rummet byggs inte om när bara en figur ändras.)
- [x] K2.4 [C] Provsida `/design/figures` där varje del går att byta och figuren går i fyra riktningar. (2026-12-29: gångrutorna byts nu var 75:e millisekund i stället för var 100:e. Vid 58 skulle fötterna stå helt stilla mot marken, men benen går då väldigt fort. Takten går att prova med ett reglage.)
- [x] K2.5 [C] Mät storlek, tid för ihopsättning och minne, även med bromsad processor. Kör Lighthouse igen och jämför med 2026-12-29. (2026-12-29: en första figur hämtar 210 till 276 KB, taket är 400. Alla delar väger 687 KB. Färgläggningen tar 22 till 68 ms, och 114 till 168 ms med processorn bromsad fyra gånger. Uppackningen av bilderna tar 46 till 191 ms utöver det. En färdig figur tar 1,2 MB, räknat och inte mätt. Lighthouse för spelsidan: 74, 77, 78 och 77, mot 78 till 80 tidigare. Där visas ännu inga sammansatta figurer, så det mäts om efter K3. Efter K3, med spelaren som sammansatt figur: 77, 76 och 76.)
- [x] K2.6 [C] Klart när ett klädbyte på provsidan syns utan att figuren blinkar. (2026-12-29: `web/e2e/figures.spec.ts` håller kvar en bildfil och jämför skärmbilder.)

### K3. Servern och protokollet

- [x] K3.1 [C] `Appearance`, `IHasAppearance`, `looks.json` och testet som jämför med `figures.json`. (2026-12-29: `looks.json` läses om när den sparas.)
- [x] K3.2 [C] `Look` i `SceneEntity` (fältet `look` finns redan i klienten). Utöka `TheLargestPlanFitsInOneMessage` med längsta möjliga rad.
- [x] K3.3 [C] Spelarens val sparas och överlever omstart och omladdning. (2026-12-29: provat med omladdad kod och med ut- och inloggning, då kontofilen skrivs och läses.)
- [x] K3.4 [C] Tom och Lily får utseenden i sina filer.
- [x] K3.5 [C] Klart när två spelare med olika utseende ser varandra rätt i samma rum. (2026-12-29: `web/e2e/figures.spec.ts`.)

### K4. Kläder

- [x] K4.1 [C] `IWornLook` och `ClothingBase`, och mallen `World/templates/clothing.template` för kommandot `create`.
- [x] K4.2 [C] Skjorta, kjol, stövlar och stråhatt som föremål, med färg. Lägg dem i butiken. Hattar finns bara där.
- [x] K4.3 [C] Test: ta på, ta av, byta, sälja, ge bort och logga ut och in med plagget på.
- [x] K4.4 [C] Test: allt fungerar när äventyrslagret är avstängt.
- [x] K4.5 [C] Klart när `equip hat` i en webbläsare syns direkt i en annan.

Gjort 2026-12-29:

- Byxor, halsduk och bälte kom med också, och varje plagg har en egen ikon. Ikonerna klipps ur figurernas bilder av `tools/art/figures/clothes_icons.py`.
- Ett plagg som bärs ersätter det enkla plagget på samma ställe. `appearance` sparar aldrig det som bärs, så det gamla syns igen när plagget tas av.
- Butikens lager räknar alla exemplar i världen, även de som någon bär. Det finns sex hattar. Vill fler än så ha hatt samtidigt måste talet i `World/Rooms/shop_storage.cs` höjas.
- Pris och vikt som står i `GetDefaultValue` och `GetDefaultWeight` räknades som noll. Det är rättat i `World/std/item.cs`, och därför har även snäckan, drivveden, lyktan, skäran och gnagartanden nu fått sina rätta priser och vikter.
- Byborna har inga plagg som föremål än. Det hör till K5.2.

### K5. Text och NPC:er

- [x] K5.1 [C] `Looks` skriver meningen, med `Grammar` och `Names`. Uppdatera `look`.
- [x] K5.2 [C] Raden i NPC:ernas sinnesintryck och deras egna kläder.
- [x] K5.3 [C] Tester för texten och för gränsen på fem personer.
- [x] K5.4 [C] Prova mot den riktiga modellen: ta på en hatt och prata med Tom. Kontrollera att han kan nämna den, och att han inte tjatar om den.
- [x] K5.5 [C] Prova att be en NPC ta på sig ett plagg den har fått.

**Gjort 2026-12-29:**

- `look` på en spelare ger en mening om kroppen och raderna `Wearing:` och `Holding:`. Orden för plaggen står i `World/data/looks.json`.
- Tom har en stråhatt som riktigt föremål (`IHasOutfit`), så text och bild stämmer. Lagret av stråhattar är därför 8.
- Prov mot den riktiga modellen: Tom berömde hatten när han fick frågan och tjatade inte om den sedan. Han hittade på att spelaren hade haft en annan hatt förut.
- Han tog först inte på sig skjortan han fick. Efter en tydligare rad i prompten gjorde han det.

### K5b. Sitta på stolar och bänkar

Mats önskan 2026-12-29: alla spelare och NPC:er ska kunna sätta sig via menyn på möbeln.

- [x] K5b.1 [C] `seat` i `tiles.json` för stol och bänk, en person per ruta. `SeatService` håller reda på vem som har vilken plats, och `Sitting` har reglerna.
- [x] K5b.2 [C] `sit on <chair|bench>`, meddelandet `sit` från webben, och `[cmd:sit on …]` och `[cmd:stand]` för NPC:er. En NPC reser sig innan den går ut ur rummet.
- [x] K5b.3 [R] Två sittande rutor, framifrån och bakifrån, för kroppen och alla plagg. Stolens ryggstöd ritas framför den som ses bakifrån.
- [x] K5b.4 [C] "Sit down" på möbeln och "Stand up" på en själv, även med tangentbord.
- [x] K5b.5 [C] Tester, jämförelsebilder och prov mot den riktiga modellen: Tom satte sig och reste sig när han blev ombedd.
- [x] K5b.6 [C] Man sitter åt alla fyra håll (Mats, 2026-12-29): med ansiktet åt det håll man kom ifrån, och man reser sig åt samma håll. Står någon där tar man en annan sida. En stol med ryggstöd (`backrest` i `tiles.json`) går inte att kliva upp på bakifrån.
- [x] K5b.7 [C] Den som sitter och klickar för att gå reser sig först och går sedan (Mats, 2026-12-29). Det gäller golvet, dörrar, piltangenter, riktningsknapparna och `go`. Den som sover måste fortfarande vakna själv.
- [x] K5b.8 [R][C] Att sätta sig och ställa sig animeras (Mats, 2026-12-29). Man går fram till stolen, vänder sig om, tar ett steg bakåt och sjunker ner genom två nya rutor (böjda knän och nästan nere), framifrån och bakifrån. Att resa sig är samma sak baklänges. Rörelsen räknas ut i `web/src/lib/scene/seating.ts`. Figurerna har nu 16 rutor, och varje utseende tar 2 MB i stället för 1,5. Den som har valt minskad rörelse i sitt system ser ingen animering.
- [x] K5b.9 [C] Man kan vända sig (Mats, 2026-12-29): ↺ och ↻ i menyn på en själv, tangenterna Q och E, och kommandot `turn`. Servern håller reda på åt vilket håll var och en står (`PositionService.FacingOf`), så att alla ser samma sak. På en stol går det inte att vända sig mot ryggstödet, och på en bänk inte längs med den.
- [x] K5b.10 [C] En NPC vänder sig mot den som tilltalar den och mot den som den svarar, med ord eller gester. Den som går fram till någon, spelare eller NPC, vänder sig dit. En sittande NPC vänder sig så långt sittplatsen tillåter och sitter kvar.

Kvar: den som sitter på golvet (`sit` utan möbel) ritas stående. NPC:er som ännu inte har ett utseende (K7.3) är enkla former även på stolen.

### K6. Välj utseende

- [x] K6.1 [C] En ruta i webbklienten med förhandsbild, som använder samma ihopsättning som scenen. Den ska gå att använda med tangentbord och på 360 px bredd. (2026-12-29: `AppearanceSheet.svelte`. Figuren visas framifrån och bakifrån. Valen kommer från servern, som läser dem ur `looks.json`.)
- [x] K6.2 [C] (gjort redan i K3, eftersom inget annat sätt fanns att välja) Kommandot `appearance` för telnet och SSH, med samma val. Servern kontrollerar alltid värdena och nekar huvudbonader.
- [x] K6.3 [C] Visa rutan för nya spelare och för gamla som inte har valt. Den går att hoppa över. (2026-12-29: servern minns att man hoppat över, så frågan kommer inte igen på en annan enhet. Rutan öppnas sedan från menyn Handlingar eller menyn på en själv.)
- [x] K6.4 [C] Texter i `en.ts` och `sv.ts`. (2026-12-29: ett test ser till att allt i `looks.json` har ord på båda språken, så K7 måste lägga till sina.)

### K7. Alla kroppar, delar och bybor

- [x] K7.1 [R] Smal och kraftig kropp för man och kvinna. Alla plagg ritas om av skriptet. (2026-12-30: 100 filer, 5,2 MB. Bara det som syns i rummet hämtas.)
- [x] K7.2 [R] Resten av delarna i avsnitt 8 och tabellen i 4.1. (2026-12-30: fyra ansikten, åtta frisyrer, åtta hårfärger, sex hudfärger, fyra skägg, runda glasögon, skjorta med uppkavlade ärmar, förkläde, mantel, väska, bälte med nycklar och ögonskärm. De fem sista är föremål. Förkläde, mantel och väska säljs i affären.)
- [x] K7.3 [C] Alla sju i avsnitt 8 får sina utseenden. Text och bild ska säga samma sak. (2026-12-30: kvar i text men inte i bild: posttjänstemannens krumma rygg och de små amuletterna i Marens fläta.)
- [x] K7.4 [C] Uppdatera jämförelsebilderna och stilguidens avsnitt 11.6. (2026-12-30: rumsbilderna visar bara spelaren, så byborna fick fyra egna bilder, stående och sittande. Testet läser utseende och kläder från filerna i `World/`.)
- [x] K7.5 [M] Godkänn byborna i spelet. (2026-12-30: godkända.)

### K8. Porträtt (valfritt)

Huvudet är bara några tiotal bildpunkter i scenen, så ansiktsdrag syns knappt där. Ett porträtt av samma recept kan visas när man undersöker eller pratar med någon.

- [x] K8.1 [M] Avgör efter K7 om det behövs. (2026-12-30: Mats hoppar över porträttet tills vidare.)
- [ ] K8.2 [R] Prov på ett porträtt i större duk. Det kräver egna, mer detaljerade bilder av samma delar.

## 11. Ordning och grindar

K0 → K1 → K2 → K3 → K4. Därefter kan K5 och K6 göras i valfri ordning. K7 kommer efter dem, och K8 sist.

Efter varje fas gäller:

- `npm test`, `npm run check`, `npm run design:lint` och `npm run e2e` går igenom, och alla servertester när C# har ändrats.
- Resultatet är sett i spelet, inte bara i tester.
- Mats har godkänt det som syns innan jämförelsebilder uppdateras.

## 12. Risker

| Risk | Vad vi gör |
|---|---|
| Kvinnofigurer eller långt hår ser inte bra ut i provstilen | Prövas i K1, innan servern ändras |
| Skarvar eller dubbla konturer mellan delarna | K1.2 jämför med den odelade figuren |
| Kläder går igenom varandra på vissa kroppar | Kontaktblad med alla kombinationer. En klänning döljer det som ligger under |
| Många små filer gör starten långsammare | Bara det som syns hämtas. Mäts i K2.5. Reserv: lägg vanliga delar i en gemensam fil |
| Minnet på telefon | Högst 40 sammansatta figurer |
| Två listor glider isär | Testet i K3.1 |
| NPC:erna pratar kläder hela tiden | Kort rad, instruktion i prompten och prov i K5.4 |
| Beskrivningen i text motsäger bilden | K7.3 går igenom alla sju |

## 13. Ingår inte

Barn, åldrande, rustningar och vapen i bild (de hör till äventyrslagret), animationer för att arbeta, egna uppladdade bilder och mönster på tyg.

## 14. Nästa steg

K6: rutan där man väljer utseende.
