# Alternativ plan: socialt mysterie- och byggarspel

Skapad: 2026-12-13. Status: **förslag, inget är ändrat i spelet.** Alternativ till `plan_game_value_2026-12-13.md` (äventyr och samarbete mot monster). De två planerna går att blanda; avsnitt 8 säger vad de delar.

**Tillägg 2026-12-13: spelet ska kunna användas som en ren social plattform.** Ingen ska behöva spela, lösa mysterier eller bygga för att ha nytta av det. Mysterier och byggande är frivilliga lager ovanpå, och inget i det sociala, i rättigheter eller i status ska kräva dem. Planen är omskriven efter det.

Utgångspunkt: PvP väntar (beslut 2026-12-13), och spelet ska i den här varianten inte handla om vapen och att döda monster utan om att **umgås, lösa mysterier tillsammans och bygga världen vidare**. Genren är närmast MU*/MOO-världar blandade med utredningsspel som Return of the Obra Dinn, och med NPC:er som minns, som i en social simulator.

## 1. Vision

Millbrook är en plats att vara på tillsammans. Man kommer dit för folket: att träffa andra, prata, rollspela, hänga på värdshuset och lära känna byborna. Ovanpå det finns två frivilliga lager för den som vill: mysterier att lösa tillsammans, och verktyg för att bygga och förvalta delar av världen. Det är fullt möjligt att aldrig röra något av dem och ändå vara en vanlig, uppskattad medlem.

Ett bra spel i den här riktningen betyder:
1. Man hittar någon att prata med inom några minuter, även ensam (NPC:erna bär det), och man vet var andra är.
2. Det sociala räcker i sig: samtal, rollspel, vänner, mötesplatser och återkommande evenemang gör att man vill komma tillbaka utan några uppdrag.
3. Det som man gör märks: byborna minns, rykten sprids, och andra känner igen en.
4. Mysterier är ett extra: de är roligare ihop och går inte att lösa helt ensam, men man behöver aldrig ta ett.
5. Den som vill kan gå från att umgås till att bygga, utan att vara programmerare och utan att kunna skada servern. Byggande är en roll man väljer, inte något man måste klara.

## 2. Vad som finns och vad det betyder här

| Finns | Användning i den här varianten |
|-------|--------------------------------|
| LLM-NPC:er med minnen, mål och behov (Lily, Tom, Bertram) | Vittnen, misstänkta och uppdragsgivare. Bärs av `NpcMemorySystem` och kunskapsbasen. Det starkaste inslaget. |
| `RUMOUR_D` (rykten som växer) | Kanal för ledtrådar och för att visa vad spelare åstadkommit. |
| Personliga emotes med namn (`Mentions`), `whisper`, `shout`, `say` | Social grund som redan fungerar. |
| Tid, väder, `TIME_D`, `WEATHER_D` | Ledtrådar som beror på tid och väder ("bara synligt vid månsken", "regnet tvättade bort spåren"). |
| Wizardverktyg (`dig`, `link`, `create`, `edit`, `story`, `kb`, `goal`) | Byggkärnan. Behöver en säker variant för icke-wizards (avsnitt 6). |
| Dolda utgångar (`HiddenExits`) | Belöning för den som läser noga, och nycklar till nya platser. |
| Stridsreglerna (inget PvP, fredliga NPC:er) | Redan på plats. |

**Tonas ned eller stängs av:** strid mot monster, bounties som kill-räknare, vapen och rustning, XP från monster. Koden behöver inte tas bort. Förslag: en inställning (`Game.Mode`) som döljer `kill`, bounties och nivåvisning, så att den äventyrliga varianten går att slå på igen. Monster som finns kan bli atmosfär eller ledtrådar (en varg i skogen som något skrämt).

**Saknas helt:** ett mysteriesystem, en journal, delad kunskap mellan spelare, spelarprofiler, post, och en säker byggväg.

## 3. Designprinciper

1. **Mysterier är data, inte kod.** Ett fall är en fil (text eller JSON) som en byggare kan skriva och testa utan att röra C#. Det gör att många kan skapa fall och att fall kan granskas.
2. **Fakta bor i spelet, inte i modellen.** LLM:en får aldrig hitta på en ledtråd. Varje NPC har ett *faktakort* (vad den vet, vad den döljer, vad som får den att berätta). Drivern lägger bara in en hemlighet i prompten när villkoret för den är uppfyllt. Då kan modellen inte läcka något den inte har fått veta.
3. **Ledtrådar är bevisbara.** Varje spelare får en egen journal med det de själva har sett eller fått veta. Man kan inte "lösa" ett fall genom att läsa om någon annans slutsats utan att ha kommit dit.
4. **Social design framför teknik.** Fall är gjorda så att olika spelare kommer åt olika ledtrådar (olika platser, tider, rykte, föremål). Det är det som gör att man pratar med varandra.
5. **Små, säkra steg för byggare.** Ingen byggare får skriva kod som körs på servern. De arbetar med mallar och data som drivern validerar.
6. **Plattformen först, spelet som tillägg.** Allt socialt (profil, kanaler, post, vänner, mötesplatser, evenemang, rykte, rättigheter) fungerar utan att ett enda fall är löst. Mysterier och byggande får aldrig vara ett krav för att nå något socialt, få en titel eller rätt att bygga. De ger nöje och erkännande, inte tillträde.
7. **Allt är mätbart.** Vi bestämmer i förväg hur vi ser att det fungerar (avsnitt 10).

## 4. Mysteriesystemet

### 4.1 Fallbok (case file)

Ett fall består av:
- **Fakta (`facts`):** sanningen, i korta påståenden. Exempel: "Bertram såg postmästaren gömma breven i källaren."
- **Ledtrådar (`clues`):** vad en spelare kan upptäcka, var och hur: ett föremål, en detalj i ett rum (`look at …`), något en NPC säger, en händelse vid en viss tid eller väder.
- **Villkor (`reveal`):** när en ledtråd eller hemlighet avslöjas. Villkor kan vara: ha en annan ledtråd, ha ett föremål, rykte hos en NPC (vänlig nog), tid på dygnet, väder, att två spelare är i samma rum, eller att en annan spelare har delat sin ledtråd.
- **Roller (`people`):** vilka NPC:er som är vittnen, misstänkta, hjälpare, och vad var och en vet och döljer.
- **Lösning (`solution`):** vem, vad, varför, som en uppsättning fakta. Spelaren lämnar in en teori.
- **Efterspel (`aftermath`):** vad som händer när fallet är löst: en NPC beter sig annorlunda, ett rum öppnas, ett rykte sprids, en titel delas ut.

### 4.2 Spelarens verktyg

- `journal` (alias `notes`): ledtrådarna jag har, ordnade per fall, med var och när jag fick dem. Egna anteckningar går att lägga till.
- `clues [fall]`: lista och status.
- `share <ledtråd> [med <spelare>]`: ge en ledtråd till en annan spelare eller gruppen. Mottagaren ser vem som delade den.
- `ask <npc> about <ämne>`: ett tydligt sätt att fråga, utöver fri `say`. Ämnet knyter till fakta och villkor.
- `theory` och `accuse <vem> of <vad>`: lämna in en lösning. Systemet svarar "delvis rätt" eller "inte än" utan att avslöja mer än nödvändigt. Rätt svar avslutar fallet och delar ut efterspelet.
- `casebook`: en gemensam tavla per fall där spelare kan lägga ledtrådar för alla att se (frivilligt). Då kan nya spelare komma in mitt i ett fall.

### 4.3 NPC:erna och modellen

- Varje NPC som ingår i ett fall får ett faktakort i kunskapsbasen (`world_kb`, synlighet `npc`). Redan i dag kan kunskap kopplas till en enskild NPC (`npc_ids`).
- Prompten bygger bara på det som får berättas just nu. Hemligheter ligger i en separat lista som drivern släpper in när villkoret är uppfyllt.
- **Kontroll av svaret:** drivern kan jämföra modellens svar mot spärrlistan (namn, föremål, platser som ännu är dolda) och byta ut svaret om det läcker. Det är en säkerhetsnät, inte det första skyddet.
- **Kostnad:** vittnen kan använda en lättare modell eller korta prompts. `PauseWithoutPlayers` håller ner anropen när ingen är inloggad.

### 4.4 Första fallen (förslag, bygger på det som finns)

1. **Breven som aldrig kom** (postkontoret, 2–4 spelare): bybor klagar på post som försvunnit. Postmästaren, Bertram och Lily vet var sin bit. En ledtråd ligger i postkontoret, en annan i värdshuset på kvällen, en tredje kräver att Lily litar på en. Lösningen ger tillgång till ett nytt rum (postkontorets källare).
2. **Kvarnstenen** (kvarnen som tavlan nämner men som inte finns): bygger ut byn med kvarnen och bäcken och visar hur ett nytt område ska se ut.
3. **Gravhögens nycklar** (längre, fler spelare): berättelsen som binder ihop de gamla gravarna och byns historia. Barrow Wight kan bli en röst och inte en bossfight.

Det räcker med fall 1 för att prova motorn. Fall 2 och 3 byggs när motorn och byggarstegen fungerar.

## 5. Det sociala lagret

Det här är plattformen, och den ska stå på egna ben. Alla funktioner nedan fungerar utan mysterier och utan byggande.

Delar med den andra planen är markerade (I-nummer).

| Funktion | Beskrivning | Storlek |
|----------|-------------|---------|
| **Profil och beskrivning** | `desc` (egen karaktärsbeskrivning som syns i `look`), `title`, `bio`, `profile <spelare>`. Spelare har i dag ingen beskrivning. | S |
| **Pose och rollspel** | `pose` (en fri handling som visas för rummet), regler och hjälptext för rollspel. | S |
| **Kanaler** | `tell`, gruppkanal, en öppen `chat`-kanal som går att stänga av (I2). | S |
| **Post** | `mail` med bifogade föremål och mynt (I4). Postkontoret får sin funktion. | M |
| **Sällskap** | `group` med gemensam journal-delning och bounty/fall-delning (I1). | M |
| **Vänlista och status** | `friends`, `who` med plats och vad man gör, "Mats letar efter ledtrådar i Breven…". | S |
| **Mötesplatser** | Värdshuset med berättarkvällar, spel (tärning, kort), `buy a round`, en tavla med dagens frågor (I7). | M |
| **Egna rum** | Ett rum på värdshuset eller en liten stuga som spelaren inreder (kopplar till byggstegen). | M |
| **Berättare/händelser** | Verktyg för wizards att starta en händelse live (en främling kommer, ett brev dyker upp, ett fall släpps). Bygger på `echo`, `force`, `summon`. | M |
| **Mentorskap** | Erfarna spelare får en markering och belöning för att hjälpa nya. | S |
| **Hall of Fame / arkiv** | Löst fall, vem som löste det, hur många som hjälpte. Arkiv av gamla fall (I6). | S |
| **Moderering** | `report`, `ignore`, stumning, loggar. Blir viktigare här än i en striddriven variant. | S–M |
| **Rykte** | Byborna hälsar och svarar efter hur spelaren bemött dem (I10). Knyter an till `NpcMemorySystem`. Byggs på samtal, närvaro och hur man behandlar andra, inte på lösta fall. | M |
| **Evenemang** | Återkommande sociala tillfällen: berättarkväll, marknadsdag, danskväll, högtider som styrs av `TIME_D`, anslagna på tavlan och via kanalen. Kräver ingen lösning av något. | M |
| **Hitta varandra** | `who` med plats, "vem är på värdshuset nu", att be en vän `summon`-liknande genväg till samma rum (`join <vän>`), och en tavla för "söker sällskap". | S |
| **Första minuterna** | Ett kort välkomstflöde utan uppdrag: Bertram hälsar, en NPC visar runt, `help social` förklarar profil, kanaler och etikett. Mysterier nämns som ett val, inte som en uppgift. | S |
| **Närvaro för ensamma** | LLM-NPC:erna är alltid på plats och pratar gärna om vad som helst (väder, sin dag, byn), så att den som loggar in ensam har någon. | – |

## 6. Byggarsystemet

I dag får bara wizards bygga, med `dig`, `link`, `create` och `edit`, som skriver C#-filer under `World/`. Det är rätt för wizards men för farligt och för svårt för spelare. Förslag på en trappa:

| Roll | Får | Behöver |
|------|-----|---------|
| **Besökare** | Spela, journal, post, hem på värdshuset. | – |
| **Medborgare** | Inreda sitt eget rum, skriva en bio, skapa små föremål ur mallar. | Tid i spelet och gott rykte. Inget fall behöver vara löst. |
| **Byggare** | Skapa rum, utgångar, enkla föremål och NPC:er i en tilldelad zon, via datadrivna kommandon. Skriva fall i fallsmeden. | Ansökan och en wizards godkännande. Inget fall behöver vara löst. |
| **Wizard** | Allt i dag, plus granskning och godkännande av byggares arbete. | – |

### Säkerhet (det viktigaste)
- **Byggare skriver aldrig C#.** De arbetar med data som drivern läser: rumsdata (namn, beskrivning, detaljer, utgångar, spawns ur en lista av godkända mallar). Ett generiskt `DataRoom` laddar dem. Då kan inget skadligt köras, och inget fel i en fil kan tysta resten av världen.
- **Allt som en spelare skriver är text**, aldrig kod. Dagens `dig` och `create` skriver strängar in i C#-mallar; för icke-wizards behöver text kontrolleras och undantas (citattecken, specialtecken) eller sparas som data i stället.
- **Zoner:** varje byggare får en zon med ett tak på antal rum och föremål. Utgångar ut ur zonen kräver en wizard.
- **Granskning:** ett `submit`-steg. Wizard ser skillnaden, godkänner eller avvisar. Först då blir området synligt för andra.
- **Versionshistorik och återställning:** varje ändring sparas så att en wizard kan backa. Det finns redan git för koden, men zondata behöver en egen enkel historik.
- **Loggning** av vem som ändrat vad.
- **Fallsmeden** (en editor eller mall för fallböcker) har samma granskning, och ett `test`-läge där byggaren kan gå igenom sitt eget fall som spelare.

### Vad byggare kan göra
Beskriva platser, sätta detaljer att undersöka (`look at …`), lägga ut föremål och ledtrådar, koppla NPC:er till fall (via faktakort), och skriva egna fall. Mallar finns redan för rum, utomhusrum och föremål; de blir bas för de datadrivna.

## 7. Ordning

| Fas | Innehåll | Ungefärlig storlek | Ger |
|-----|----------|--------------------|-----|
| F0 | Beslut (avsnitt 9), `Game.Mode` som döljer strid, mål för vad "bra" betyder (avsnitt 10) | liten | Riktning |
| F1 | **Social plattform som egen produkt:** profil och `desc`, `pose`, `tell`, `group` (enkel), `mail`, `who` med plats, `join <vän>`, vänlista, välkomstflöde, moderering (`ignore`, `report`), rykte byggt på närvaro. Går att släppa och använda utan F2 | 2–4 veckor | Spelare kan se, nå och umgås med varandra, utan något spel |
| F2 | *(frivilligt lager)* Mysteriemotorn och fall 1 (avsnitt 4): fallbok som data, journal, `ask`, `share`, `accuse`, faktakort och spärrad avslöjande. Tester på ledtrådsgrafen (deterministiska, utan LLM) och på läckskyddet | 3–4 veckor | Första spelbara fallet |
| F3 | *(frivilligt lager)* Byggartrappan: `DataRoom`, datadrivna byggkommandon, zoner, granskning, historik | 3–4 veckor | Spelare kan bygga utan risk |
| F4 | Evenemang (berättarkväll, marknadsdag), fler mötesplatser, berättarverktyg, hall of fame. Kvarnen (fall 2) byggd av en byggare som test | 2–3 veckor | Det finns alltid något att komma till |
| F5 | Gravhögens nycklar (fall 3), mentorskap, arkiv, finslipning | löpande | Djup och långsiktighet |

**F1 är det enda som krävs för att spelet ska fungera som plattform.** F2 och F3 kan göras i valfri ordning eller skjutas utan att F1 blir sämre.

Efter varje fas provas det med boten för enskilda funktioner, och med minst två riktiga spelare samtidigt för det sociala, eftersom boten inte kan avgöra om det är roligt att samarbeta.

## 8. Förhållande till den andra planen

| Delas (görs en gång) | Skiljer sig |
|---------------------|-------------|
| Kanaler och `tell` (I2), post (I4), grupp (I1), Hall of Fame (I6), mötesplatser (I7), rykte hos byn (I10), moderering, tutorial, karta | Den andra planen bygger innehåll runt strid och uppdrag (fem områden, klasser, hantverk). Den här bygger innehåll runt fall, byggare och profiler. |
| Stridsreglerna som redan är på plats | Den här planen stänger av strid i stället för att bygga ut den. |

En blandning är möjlig: samma social grund (F1), sedan välja mellan äventyrsinnehåll och fallinnehåll, eller göra båda med `Game.Mode` som väljare per server.

## 9. Beslut som behövs

1. **Strid:** helt avstängd, eller kvar som atmosfär? Förslag: dold bakom `Game.Mode`, monster kvar som ledtrådar.
2. **Progression:** vad ersätter nivåer? Förslag: *förtroende* hos Millbrook (rykte som byggs på närvaro och hur man behandlar andra), titlar och möjlighet att få bygga. Inget av detta ska kräva att man löst ett fall. Fall kan ge erkännande (arkivplats, namn på en tavla) men inte tillträde.
3. **Byggare:** vem får bli det och hur? Avgjort i riktning: inte genom att lösa mysterier. Förslag: ansökan, tid och rykte, och en wizards godkännande.
4. **Data eller kod för byggare:** godkänner du att byggare aldrig skriver C# och i stället använder datadrivna rum? Det är en stor men rätt designändring.
5. **LLM-kostnad:** fall kräver fler LLM-NPC:er (vittnen). Vilken nivå är ok, och ska lättare modeller användas för bifigurer?
6. **Först:** börja med F1 (social grund) och F2 (mysteriemotor och fall 1)?
7. **Kombination:** ska den andra planens äventyrsdel finnas kvar parallellt, eller helt ersättas?

## 10. Hur vi ser att det fungerar

- Tid från inloggning till första samtal med någon, NPC eller spelare (mål: under 2 minuter).
- Andel spelare som aldrig tar ett fall eller bygger men kommer tillbaka flera veckor i rad (mål: en tydlig majoritet; om den är liten fungerar inte plattformen).
- Tid från inloggning till första ledtråd, för dem som vill ha fall (mål: under 5 minuter, även ensam).
- Andel spelare som delar en ledtråd med en annan (mål: de flesta i fall 1).
- Antal som löser fall 1, och hur många av dem som hade hjälp av någon annan.
- Återvändande spelare per vecka.
- Antal byggare som publicerar något, och hur många ändringar som godkänns direkt.
- Antal gånger modellen läckte en dold fakta i test (mål: noll i de automatiska testerna).

## 11. Risker

- **Tomma rum:** en social plattform behöver folk, och utan striden och uppdragen finns färre skäl att logga in. NPC:erna med LLM måste bära upplevelsen när ingen annan är inloggad, och det kostar. Evenemang med fasta tider samlar folk på samma tid och är det viktigaste motmedlet.
- **Ingen krok:** utan mål kan nya spelare tappa riktningen. Välkomstflödet, "söker sällskap" och att NPC:erna tar kontakt är till för det.
- **Spoilers:** när ett fall är löst går lösningen att läsa i forum eller på chatten. Motmedel: nya fall, variation (olika skyldiga eller ledtrådar per omgång), och att varje spelare behöver ha sett ledtrådarna själv.
- **LLM-konsekvens:** modellen kan ändå motsäga sig eller bli för pratglad. Faktakort, spärrlistor och tester minskar risken men tar den inte bort.
- **Byggares kvalitet och missbruk:** granskning, kvoter och zoner behövs från början, inte efteråt.
- **Moderering:** mer socialt och fri text ger mer att hantera (trakasserier, spam). `report`, `ignore` och loggar ska finnas i F1.
- **Omfattning:** byggarsystemet är det största enskilda arbetet. Det kan delas upp och skjutas, så att F2 går att släppa utan F3.
- **Spelarlagring:** journal, post och rykte hör hemma i spelarfilen eller databasen, via de mekanismer som redan finns (`PlayerAccountService.UpdateAsync`, Postgres), så att inget förloras.
