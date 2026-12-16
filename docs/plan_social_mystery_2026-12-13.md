# Plan: social plattform med mysterier, byggande och äventyr

Skapad: 2026-12-13. Status (2026-12-16): **F1 (den sociala plattformen) är byggd** (avsnitt 9, 10.1) och stridsreglerna (avsnitt 2) är på plats. F2–F6 (mysterier, byggande, evenemang, äventyr, djup) är förslag som väntar på Mats val (avsnitt 11).

Den här planen är en sammanslagning av två planer från samma dag: den om ett socialt mysterie- och byggarspel och den om spelvärde och äventyr (filen är borttagen, innehållet ligger här; den finns kvar i git-historiken före denna ändring). Den enda planen som gäller är den här.

**Grundregel: spelet ska kunna användas som en ren social plattform.** Ingen ska behöva spela, lösa mysterier, bygga eller slåss för att ha nytta av det. Det finns tre frivilliga lager ovanpå plattformen (mysterier, byggande, äventyr). Inget i det sociala, i rättigheter eller i status får kräva något av dem.

**Beslut 2026-12-13: vi väntar med PvP.** Ingen spelare-mot-spelare-strid, ingen duell och inga topplistor som bygger på att slå andra spelare. Frivillig konkurrens kan komma senare.

Underlag: en genomgång av `World/` (rum, NPC:er, föremål, daemoner, `std/adventure.cs`, `std/player*.cs`) och kommandona i `Mud/Commands/`. Siffror är räknade i koden; bedömningar av tempo och spelkänsla är mina uppskattningar och är markerade så. Jag har inte spelat igenom allt som en ny spelare.

## 1. Vision

Millbrook är en plats att vara på tillsammans. Man kommer dit för folket: att träffa andra, prata, rollspela, hänga på värdshuset och lära känna byborna. Ovanpå det finns tre frivilliga lager för den som vill:

- **Mysterier:** utredningar som löses tillsammans.
- **Byggande:** verktyg för att bygga och förvalta delar av världen.
- **Äventyr:** monster, uppdrag, nivåer och utforskning, med samarbete som mål (inte PvP).

Det är fullt möjligt att aldrig röra något av lagren och ändå vara en vanlig, uppskattad medlem. Genren är närmast MU*/MOO-världar blandade med utredningsspel som Return of the Obra Dinn, NPC:er som minns som i en social simulator, och klassisk MUD-strid för dem som vill ha den.

Ett bra spel i den här riktningen betyder:
1. Man hittar någon att prata med inom några minuter, även ensam (NPC:erna bär det), och man vet var andra är.
2. Det sociala räcker i sig: samtal, rollspel, vänner, mötesplatser och återkommande evenemang gör att man vill komma tillbaka utan några uppdrag.
3. Det som man gör märks: byborna minns, rykten sprids, och andra känner igen en.
4. Mysterier och äventyr är ett extra: de är roligare ihop och går inte att klara helt ensam, men man behöver aldrig ta ett.
5. Den som vill kan gå från att umgås till att bygga, utan att vara programmerare och utan att kunna skada servern. Byggande är en roll man väljer, inte något man måste klara.
6. Spelare har skäl att samarbeta: grupp, handel, post, gemensamma händelser och uppdrag som kräver fler än en.

## 2. Vad som finns i dag

| Område | Innehåll |
|--------|----------|
| Världen | 13 spelbara rum: start, äng, gård, Whisperwood (kant, skog, gravhög), by-torg, butik, värdshus, smed, postkontor, strandstig och strand. Resten är limbo och tre lager. |
| Monster | Goblin (30 HP, 30 XP), varg (30 HP, 40 XP, två stycken), gravvarelsen Barrow Wight (90 HP, 200 XP, vaknar på natten). |
| Föremål | 3 vapen (rostigt svärd, järnsvärd, gravklingan), 3 rustningsdelar, 4 sorters mat och dryck, hälsodryck, mynt, några dekorationer. |
| Progression | Nivåer ur XP (tröskel 100 × 1,5^(n−2)), mer HP, bärförmåga och fokus per nivå. Ingen klass, inga färdigheter, ingen nivågräns i koden. |
| Uppdrag | Tre bounties (kill-räknare): goblin, tre vargar, gravvarelsen. Tas vid anslagstavlan på torget, kan göras en gång. |
| Magi | Tre himlabundna besvärjelser (spark, moonfire, mend) vars styrka beror på tid och väder. Det är ovanligt och bra. |
| Rykten | `RUMOUR_D` spelar upp vad spelare gjort och överdriver det för varje berättelse. LLM-byborna hör samma skvaller. |
| Namngivna vapen | Ett vapen kan komma ihåg vad det dödat och få bonus. |
| NPC:er | Lily, Tom och Bertram (värdshusvärden) använder LLM, har mål, behov och minnen. Övriga är vanliga NPC:er. |
| Sociala kommandon | `say`, `shout`, `tell` (till en person i rummet), `whisper` (privat, till en spelare var som helst), `chat`, `gt`, `who` (med rum, vänner och grupp), `emote` med namn på någon (personlig text), 14 färdiga emotes. **F1, 2026-12-15.** |
| Social plattform (F1) | Profil (`desc`, `title`, `bio`, `profile`), `pose`, `ignore`, `report`, `friends` och `join`, `group`, post med paket (`mail`), Hall of Fame (`fame`), rykte hos byn (`praise`, `warn`, `reputation`, rabatt i butik) och välkomstguide. Beskrivet i `CLAUDE.md`. |
| Språkregler | Ett regelverk för hur spelet nämner saker: `Grammar`, `Names`, `MessageText` (`Mud/Text/`), [LANGUAGE_GUIDE.md](LANGUAGE_GUIDE.md) och `LanguageLintTests`. **2026-12-15.** |
| Ekonomi | Mynt (GC/SC/CC), köp och sälj i butik och värdshus, `exchange`, `give`. |
| Värld som lever | Tid, väder, NPC:er som går mellan platser, ambient reaktion på spelarnas handlingar. |
| Verktyg | Wizards bygger rum, NPC:er och föremål i spelet (`dig`, `link`, `create`, `edit`, `story`, `kb`, `goal`) och ändringar slår igenom direkt. |
| Dolda utgångar | `HiddenExits`: belöning för den som läser noga och nycklar till nya platser. |
| Stridsregler | `CombatRules` (`Mud/CombatRules.cs`): inget PvP, ingen får attackera en wizard, byns egna NPC:er (`IPeaceful`) skyddas utom mot wizards. **Ändrat 2026-12-13.** |

**Stridsreglerna, bakgrund:** kontrollen 2026-12-13 visade att `kill <spelare>` fungerade utan skydd, även mot wizards och mot Lily, Tom, Bertram och butiksägarna, och att den som dödade fick XP lika med offrets max-HP. Nu frågar `KillCommand`, `ctx.Attack` och NPC-kommandot `attack` samma regel. Monster och djur går att attackera som förut. Fem tester i `CombatRulesTests`.

**Saknas helt:** ett mysteriesystem, en journal, delad kunskap mellan spelare, säker handel mellan spelare, ett riktigt uppdragssystem, och en säker byggväg. (Profiler, grupp och post fanns inte när planen skrevs men finns nu, se F1.)

## 3. Bedömning

### Styrkor
- Systemen är ovanliga och hänger ihop: väder och tid påverkar magin, rykten sprids, NPC:er minns och reagerar. Det ger spelet en egen karaktär.
- NPC:erna kan prata fritt och minns spelare. Det är ett försprång mot de flesta MUD:ar och det som bär den sociala plattformen och mysterierna.
- Wizardverktygen gör det billigt att bygga ut världen.

### Brister i spelinnehållet (gäller äventyrslagret)
1. **Innehållet tar slut snabbt.** Med 610 XP från bounties plus några dödade monster når en spelare ungefär nivå 6–7 på en eller två timmar (min uppskattning), och därefter finns inget att göra. Alla tre bounties är engångs.
2. **Världen är liten och rak.** Ett par rum i varje riktning, strandens ände är en återvändsgränd, och Whisperwood leder bara till gravhögen. Det finns få skäl att utforska, inga dolda platser och inga val.
3. **Få mål och få belöningar.** Bounties är rena kill-räknare. Det finns ingen berättelse som utvecklas och inga föremål att jaga utöver ett svärd, en vargpäls och gravklingan.
4. **Progressionen är platt.** Nivåer ger bara siffror. Ingen väljer något, så spelare blir lika varandra.
5. **Pengar har inget att köpa.** Efter första rustningen och några drycker finns inget att spara till eller spendera på.
6. **Döden saknar kostnad.** Man vaknar på torget med halv HP efter 5 sekunder. Det är snällt men gör också striderna spänningslösa.
7. **Postkontoret har en postmästare men inget postsystem.** Rummet signalerar en funktion som inte finns.

### Brister i spelarinteraktion (gäller plattformen, och är den största luckan)
Spelare kan i dag bara prata, viska, ropa och ge saker. Det finns:
- ingen profil eller beskrivning av en spelare,
- ingen grupp (delad XP, delad bounty, tillsammans i strid eller i ett fall),
- ingen säker handel mellan spelare,
- inget meddelande till en spelare som är utloggad (post),
- inget gemensamt mål som kräver fler än en spelare,
- inget som visar andra spelares framgångar utöver rykten,
- ingen anledning att samlas på samma plats (inget socialt nav med funktion).

## 4. Designprinciper

1. **Mysterier är data, inte kod.** Ett fall är en fil (text eller JSON) som en byggare kan skriva och testa utan att röra C#. Det gör att många kan skapa fall och att fall kan granskas.
2. **Fakta bor i spelet, inte i modellen.** LLM:en får aldrig hitta på en ledtråd. Varje NPC har ett *faktakort* (vad den vet, vad den döljer, vad som får den att berätta). Drivern lägger bara in en hemlighet i prompten när villkoret för den är uppfyllt. Då kan modellen inte läcka något den inte har fått veta.
3. **Ledtrådar är bevisbara.** Varje spelare får en egen journal med det de själva har sett eller fått veta. Man kan inte "lösa" ett fall genom att läsa om någon annans slutsats utan att ha kommit dit.
4. **Social design framför teknik.** Fall och uppdrag är gjorda så att olika spelare kommer åt olika delar (olika platser, tider, rykte, föremål, roller). Det är det som gör att man pratar med varandra.
5. **Små, säkra steg för byggare.** Ingen byggare får skriva kod som körs på servern. De arbetar med mallar och data som drivern validerar.
6. **Plattformen först, lagren som tillägg.** Allt socialt (profil, kanaler, post, vänner, mötesplatser, evenemang, rykte, rättigheter) fungerar utan att ett enda fall är löst eller ett enda monster dödat. Mysterier, byggande och äventyr får aldrig vara ett krav för att nå något socialt, få en titel eller rätt att bygga. De ger nöje och erkännande, inte tillträde.
7. **Lagren går att slå av och på.** En inställning (`Game.Layers`, förslag) väljer vilka lager en server har: `mystery`, `builder`, `adventure`. Plattformen är alltid på. Koden för strid tas inte bort; med äventyrslagret av döljs `kill`, bounties, vapen- och nivåvisning, och monster som finns kan bli atmosfär eller ledtrådar (en varg i skogen som något skrämt).
8. **Allt är mätbart.** Vi bestämmer i förväg hur vi ser att det fungerar (avsnitt 12).

## 5. Det sociala lagret (plattformen)

Det här är plattformen, och den ska stå på egna ben. Alla funktioner nedan fungerar utan mysterier, utan byggande och utan strid. I-numren är de ursprungliga förslagsnumren (I1–I10).

| Funktion | Beskrivning | Storlek |
|----------|-------------|---------|
| **Profil och beskrivning** | `desc` (egen karaktärsbeskrivning som syns i `look`), `title`, `bio`, `profile <spelare>`. Spelare har i dag ingen beskrivning. | S |
| **Pose och rollspel** | `pose` (en fri handling som visas för rummet), regler och hjälptext för rollspel. | S |
| **Kanaler (I2)** | `tell`, gruppkanal (`gt`), en öppen `chat`-kanal som går att stänga av. `shout` räcker inte. Ligger i `Mud/Commands/Social/`. | S |
| **Post (I4)** | `mail <spelare> <text>`, `mail`, `mail read`, med bifogat mynt eller föremål. Postmästaren (NPC) levererar och kommenterar. Postkontoret får sin funktion och man kan nå en utloggad vän. Bygger på `IHasCommands` i rummet och spelarens fil under `players/`. | M |
| **Grupp (I1)** | `group`/`party`: inbjudan, gemensam gruppkanal, delad journal och delad framgång i ett fall. Med äventyrslagret på: delad XP vid dödande och delad bounty för medlemmar i samma rum (`CombatRewards`, `RecordKill` i `player.adventure.cs`). | M |
| **Vänlista och status** | `friends`, `who` med plats, nivå (om äventyrslagret är på) och vad man gör, "Mats letar efter ledtrådar i Breven…". | S |
| **Hitta varandra** | "Vem är på värdshuset nu", en genväg till samma rum som en vän (`join <vän>`), och en tavla för "söker sällskap". | S |
| **Första minuterna** | Ett kort välkomstflöde utan uppdrag: Bertram hälsar, en NPC visar runt, `help social` förklarar profil, kanaler och etikett. De tre lagren nämns som val, inte som uppgifter. Hör ihop med tutorial och hjälp (avsnitt 8.4). | S |
| **Närvaro för ensamma** | LLM-NPC:erna är alltid på plats och pratar gärna om vad som helst (väder, sin dag, byn), så att den som loggar in ensam har någon. | – |
| **Mötesplatser (I7)** | Värdshuset som socialt nav: `buy a round` (bjuda alla i rummet), tärnings- och kortspel mellan spelare med insats, sånger och berättelser, en tavla med dagens frågor. Ett rum där man vill stanna kvar. | M |
| **Evenemang** | Återkommande sociala tillfällen: berättarkväll, marknadsdag, danskväll, högtider som styrs av `TIME_D`, anslagna på tavlan och via kanalen. Kräver ingen lösning av något. | M |
| **Gemensamma händelser (I5)** | Tidsatta händelser som kräver flera spelare och annonseras med `echo` och rykten: en handelskaravan, en främling i byn, ett högtidsfirande (och med äventyrslagret på en flock vargar som anfaller byn). Belöning till alla som deltog. Ett nytt `EVENT_D` bygger på `RUMOUR_D` och `ISpawner`. | M–L |
| **Säker handel (I3)** | `trade <spelare>`: båda lägger fram saker och mynt och godkänner. Skapar en spelarekonomi och skäl att möta andra. Bygger på `GiveCommand` och `CoinHelper`. | M |
| **Egna rum** | Ett rum på värdshuset eller en liten stuga som spelaren inreder (kopplar till byggstegen). | M |
| **Berättare/händelser** | Verktyg för wizards att starta en händelse live (en främling kommer, ett brev dyker upp, ett fall släpps, ett evenemang börjar). Verktyg finns (`force`, `echo`, `summon`) men ingen struktur för ett event. | S–M |
| **Mentorskap** | Erfarna spelare får en markering och belöning för att hjälpa nya. | S |
| **Hall of Fame och arkiv (I6)** | Tavlor på värdshuset: löst fall, vem som löste det och hur många som hjälpte, arkiv av gamla fall, och med äventyrslagret på topplistor över nivå, dödade monster och uppdrag. Bygger på `WhoCommand` och `ScoreCommand`. Inga PvP-listor. | S |
| **Rykte (I10)** | Byborna (LLM och vanliga) hälsar och prissätter efter hur spelaren bemött dem: hjälpt, stulit, svikit. Spelare kan berömma eller varna varandra. Bygger på samtal, närvaro och hur man behandlar andra, inte på lösta fall. Knyter an till `NpcMemorySystem` och `MemoryPromotionRules`. | M |
| **Moderering** | `report`, `ignore`, stumning, filter, loggar. Kopplas till `ban` som finns. Blir viktigare här än i en striddriven variant och ska finnas från F1. | S–M |
| **Karta** | `map` som ritar upptäckta rum. Stor hjälp för att orientera sig i en växande värld. | M |
| **Hjälp och handbok** | Bra `help` per ämne och en liten spelguide i spelet. | S |

## 6. Mysterielagret

### 6.1 Fallbok (case file)

Ett fall består av:
- **Fakta (`facts`):** sanningen, i korta påståenden. Exempel: "Bertram såg postmästaren gömma breven i källaren."
- **Ledtrådar (`clues`):** vad en spelare kan upptäcka, var och hur: ett föremål, en detalj i ett rum (`look at …`), något en NPC säger, en händelse vid en viss tid eller väder.
- **Villkor (`reveal`):** när en ledtråd eller hemlighet avslöjas. Villkor kan vara: ha en annan ledtråd, ha ett föremål, rykte hos en NPC (vänlig nog), tid på dygnet, väder, att två spelare är i samma rum, eller att en annan spelare har delat sin ledtråd.
- **Roller (`people`):** vilka NPC:er som är vittnen, misstänkta, hjälpare, och vad var och en vet och döljer.
- **Lösning (`solution`):** vem, vad, varför, som en uppsättning fakta. Spelaren lämnar in en teori.
- **Efterspel (`aftermath`):** vad som händer när fallet är löst: en NPC beter sig annorlunda, ett rum öppnas, ett rykte sprids, en titel delas ut.

### 6.2 Spelarens verktyg

- `journal` (alias `notes`): ledtrådarna jag har, ordnade per fall, med var och när jag fick dem. Egna anteckningar går att lägga till.
- `clues [fall]`: lista och status.
- `share <ledtråd> [med <spelare>]`: ge en ledtråd till en annan spelare eller gruppen. Mottagaren ser vem som delade den.
- `ask <npc> about <ämne>`: ett tydligt sätt att fråga, utöver fri `say`. Ämnet knyter till fakta och villkor.
- `theory` och `accuse <vem> of <vad>`: lämna in en lösning. Systemet svarar "delvis rätt" eller "inte än" utan att avslöja mer än nödvändigt. Rätt svar avslutar fallet och delar ut efterspelet.
- `casebook`: en gemensam tavla per fall där spelare kan lägga ledtrådar för alla att se (frivilligt). Då kan nya spelare komma in mitt i ett fall.

### 6.3 NPC:erna och modellen

- Varje NPC som ingår i ett fall får ett faktakort i kunskapsbasen (`world_kb`, synlighet `npc`). Redan i dag kan kunskap kopplas till en enskild NPC (`npc_ids`).
- Prompten bygger bara på det som får berättas just nu. Hemligheter ligger i en separat lista som drivern släpper in när villkoret är uppfyllt.
- **Kontroll av svaret:** drivern kan jämföra modellens svar mot spärrlistan (namn, föremål, platser som ännu är dolda) och byta ut svaret om det läcker. Det är ett säkerhetsnät, inte det första skyddet.
- **Kostnad:** vittnen kan använda en lättare modell eller korta prompts. `PauseWithoutPlayers` håller ner anropen när ingen är inloggad.

### 6.4 Första fallen (förslag, bygger på det som finns)

1. **Breven som aldrig kom** (postkontoret, 2–4 spelare): bybor klagar på post som försvunnit. Postmästaren, Bertram och Lily vet var sin bit. En ledtråd ligger i postkontoret, en annan i värdshuset på kvällen, en tredje kräver att Lily litar på en. Lösningen ger tillgång till ett nytt rum (postkontorets källare).
2. **Kvarnstenen** (kvarnen som tavlan nämner men som inte finns): bygger ut byn med kvarnen och bäcken och visar hur ett nytt område ska se ut.
3. **Gravhögens nycklar** (längre, fler spelare): berättelsen som binder ihop de gamla gravarna och byns historia. Barrow Wight kan bli en röst och inte en bossfight.

Det räcker med fall 1 för att prova motorn. Fall 2 och 3 byggs när motorn och byggarstegen fungerar.

## 7. Byggarlagret

I dag får bara wizards bygga, med `dig`, `link`, `create` och `edit`, som skriver C#-filer under `World/`. Det är rätt för wizards men för farligt och för svårt för spelare. Förslag på en trappa:

| Roll | Får | Behöver |
|------|-----|---------|
| **Besökare** | Spela, journal, post, hem på värdshuset. | – |
| **Medborgare** | Inreda sitt eget rum, skriva en bio, skapa små föremål ur mallar. | Tid i spelet och gott rykte. Inget fall eller äventyr behöver vara klarat. |
| **Byggare** | Skapa rum, utgångar, enkla föremål och NPC:er i en tilldelad zon, via datadrivna kommandon. Skriva fall och uppdrag i fallsmeden. | Ansökan och en wizards godkännande. Inget fall eller äventyr behöver vara klarat. |
| **Wizard** | Allt i dag, plus granskning och godkännande av byggares arbete. | – |

### Säkerhet (det viktigaste)
- **Byggare skriver aldrig C#.** De arbetar med data som drivern läser: rumsdata (namn, beskrivning, detaljer, utgångar, spawns ur en lista av godkända mallar). Ett generiskt `DataRoom` laddar dem. Då kan inget skadligt köras, och inget fel i en fil kan tysta resten av världen.
- **Allt som en spelare skriver är text**, aldrig kod. Dagens `dig` och `create` skriver strängar in i C#-mallar; för icke-wizards behöver text kontrolleras och undantas (citattecken, specialtecken) eller sparas som data i stället.
- **Zoner:** varje byggare får en zon med ett tak på antal rum och föremål. Utgångar ut ur zonen kräver en wizard.
- **Granskning:** ett `submit`-steg. Wizard ser skillnaden, godkänner eller avvisar. Först då blir området synligt för andra.
- **Versionshistorik och återställning:** varje ändring sparas så att en wizard kan backa. Det finns redan git för koden, men zondata behöver en egen enkel historik.
- **Loggning** av vem som ändrat vad.
- **Fallsmeden** (en editor eller mall för fallböcker och uppdrag) har samma granskning, och ett `test`-läge där byggaren kan gå igenom sitt eget fall som spelare.

### Vad byggare kan göra
Beskriva platser, sätta detaljer att undersöka (`look at …`), lägga ut föremål och ledtrådar, koppla NPC:er till fall (via faktakort), och skriva egna fall och uppdrag. Mallar finns redan för rum, utomhusrum och föremål; de blir bas för de datadrivna.

## 8. Äventyrslagret

Allt i det här avsnittet är frivilligt och hör till `adventure`-lagret. Det bygger på det som finns (strid, bounties, himlamagi, namngivna vapen) och handlar om samarbete mot världen, inte mot andra spelare. Hela avsnittet kan skjutas utan att plattformen eller mysterierna blir sämre.

### 8.1 Innehåll och områden

Spelvärlden behöver mer att upptäcka, och områden för olika nivåer så att det finns något att sträva mot. Förslag på fem områden, ungefär 25 rum totalt:

| Område | Nivå | Innehåll (förslag) |
|--------|------|--------------------|
| **Kvarnen och bäcken** | 1–2 | Vattenkvarnen som redan nämns på tavlan och i torgets text men inte finns. Kvarnägaren (LLM), bybor som behöver hjälp, råttor i källaren. Lätta uppdrag för nybörjare. Samma plats som fall 2 (Kvarnstenen) i mysterielagret. |
| **Strandgrottan** | 2–4 | Strandens återvändsgränd får en grotta med smugglare och ett skeppsvrak. Första rum med skatt och en dold utgång. |
| **Vägen österut och korsvägen** | 3–5 | En väg från by-torget till en handelsplats med marknad, en vägvaktare, banditer och en karavan som kan eskorteras (kopplar till gemensamma händelser). |
| **Whisperwood djupare** | 4–6 | Jägarens stuga, en häxas hydda (ett pussel och ett val), en glänta med varghövdingen, en dold stig. Förlänger skogen som i dag bara är två rum. |
| **Gravhögens djup** | 6–9 | Gravhögen blir ett litet fängelsehål på tre våningar med gravkammare, fällor, en nyckelkedja, en slutboss och gruppkrav. Barrow Wight blir mellanboss. Samma plats som fall 3 (Gravhögens nycklar). |

Dessutom:
- **Dolda utgångar och hemliga rum** (`HiddenExits`) som belönar den som läser beskrivningar.
- **Föremål med egenskaper:** några unika vapen och rustningar, magiska föremål (en lykta som lyser på natten, en stav för himlamagin), nycklar, kartor och brev som är ledtrådar.
- **Fler monster** med olika beteenden (flyr, ropar på hjälp, bara på natten, kräver eld eller silver) så att striderna inte är samma sak varje gång.
- **Byns liv:** marknadsdagar, högtider och årstider som styrs av `TIME_D` (delas med evenemangen i avsnitt 5).
- **Samarbetsuppdrag och pussel (I9)** som kräver två: två spakar i gravhögen, en bro som en håller nere medan en annan går över, en bossfight med roller.

Storlek: ungefär 3–5 rum per dag av arbete med wizardverktygen och mallarna, plus balansering.

### 8.2 Uppdragssystem

I dag finns bounties med en kill-räknare i `std/adventure.cs`. Förslag: ett riktigt uppdragssystem som bygger vidare på det.

**Kärna (M):**
- Ett `IQuest`-kontrakt och en `QUEST_D`-daemon som håller uppdragen och spelarens framsteg (i spelarens state, som bounties nu).
- Flera typer av mål: döda, hämta ett föremål, leverera, tala med, utforska ett rum, vänta en viss tid, samla ihop en grupp.
- Flera steg i kedja, villkor (nivå, tidigare uppdrag, rykte) och belöningar (XP, mynt, föremål, rykte, en ny plats som öppnas).
- Kommandot `quest` visar aktiva uppdrag, nästa steg och en loggbok, med kort text per steg.
- Uppdragsgivare som NPC:er (inklusive LLM-NPC:erna), som kan introducera uppdraget i sina egna ord och reagera när det är klart.
- Ledtrådar och berättelse: brev, rykten och tavlor som pekar mot nästa steg.

**Gemensam kärna med mysterierna (förslag):** ett fall (avsnitt 6) och ett uppdrag har samma bygge: steg, villkor, belöning och framsteg per spelare eller grupp. Bygg därför en kärna som båda använder, så att ett fall är en uppdragstyp med journal och teori, i stället för två system som gör nästan samma sak.

**Varianter som ger variation:**
- **Dagliga och veckovisa** uppdrag som återkommer (så att det alltid finns något att göra).
- **Gruppuppdrag** som kräver två eller fler.
- **Uppdrag som LLM:en genererar** utifrån händelser i världen (en NPC saknar något, en spelare har dödat något), med fasta mallar och kontroll så att texten inte kan lova det spelet inte kan hålla.
- **Spelarposterade uppdrag:** en spelare lämnar en belöning på tavlan för andra.

**Berättelsen:** en röd tråd över de fem områdena, till exempel "något väcker de gamla gravarna" med Barrow Wight som en del och en större slutstrid. Rykten och LLM-NPC:erna kan prata om den.

### 8.3 Andra system som saknas

| System | Vad | Storlek |
|--------|-----|---------|
| **Klasser eller specialiseringar** | Några vägar (krigare, vandrare, himlamagiker) med egna färdigheter och val vid nivåhöjning. Kommandona `skills`, `train`. Gör spelare olika och ger skäl att samarbeta. | L |
| **Färdigheter** | Tränas genom användning (svärd, lås, läkekonst), som en MUD-klassiker. | M |
| **Hantverk och insamling** | Samla råvaror (malm, örter, skinn), smeden och en annan NPC tillverkar. Produkter som bara kan göras med hjälp av en annan spelare eller NPC. Ger mynt en mening. | M–L |
| **Mynt att spendera på** | Bostad (en egen kammare på värdshuset, delas med egna rum i avsnitt 5), uppgraderingar, fler butiker, en auktionstavla (spelare-till-spelare). | M |
| **Död med konsekvens** | Små kostnader: du tappar lite XP eller mynt, ett gravmärke på platsen där du dog som du kan hämta saker från. Måttligt, inte straffande. | S–M |
| **Duell (I8)** | **Skjuts upp (PvP).** Frivillig duell med insats. Gör inte nu. | S |

### 8.4 Tutorial och onboarding

Tutorialen hör till plattformen (se "Första minuterna" i avsnitt 5), men får en äventyrsgren när lagret är på: ett första litet uppdrag, hjälptext som dyker upp när man behöver den, ett kommando `newbie` och mentorer som får belöning för att hjälpa nya.

## 9. Ordning

| Fas | Innehåll | Ungefärlig storlek | Ger |
|-----|----------|--------------------|-----|
| F0 | Beslut (avsnitt 11), `Game.Layers` som slår av och på lagren, mål för vad "bra" betyder (avsnitt 12) | liten | Riktning |
| F1 | **Byggd 2026-12-15.** Kvar: hjälpta nykomlingar som mått (även för Hall of Fame). **Social plattform som egen produkt:** profil och `desc`, `pose`, `tell` och kanaler (I2), `group` (I1, enkel), post (I4), `who` med plats, `join <vän>`, vänlista, välkomstflöde, `help`, moderering (`ignore`, `report`), Hall of Fame (I6, utan PvP), rykte byggt på närvaro (I10). Går att släppa och använda utan något annat | 2–4 veckor | Spelare kan se, nå och umgås med varandra, utan något spel |
| F2 | *(frivilligt lager)* Mysteriemotorn och fall 1 (avsnitt 6): fallbok som data, journal, `ask`, `share`, `accuse`, faktakort och spärrat avslöjande. Tester på ledtrådsgrafen (deterministiska, utan LLM) och på läckskyddet | 3–4 veckor | Första spelbara fallet |
| F3 | *(frivilligt lager)* Byggartrappan: `DataRoom`, datadrivna byggkommandon, zoner, granskning, historik | 3–4 veckor | Spelare kan bygga utan risk |
| F4 | Evenemang (berättarkväll, marknadsdag), mötesplatser (I7), säker handel (I3), första gemensamma händelsen (I5), berättarverktyg. Kvarnen (fall 2) byggd av en byggare som test | 2–4 veckor | Det finns alltid något att komma till |
| F5 | *(frivilligt lager)* Äventyr, första omgången: uppdragskärnan (gemensam med fallen), kvarnen och strandgrottan, några nya föremål och monster, död med liten kostnad, första gruppuppdraget (I9), vägen österut | 3–4 veckor | Innehåll som håller för den som vill slåss |
| F6 | Djup: Gravhögen (fall 3 och djupen), Whisperwood djupare, klasser och färdigheter, hantverk, karta, mentorskap, arkiv. Duell väntar tills PvP tas upp igen | löpande | Långsiktighet |

**F1 är det enda som krävs för att spelet ska fungera som plattform.** F2, F3 och F5 är frivilliga lager och kan göras i valfri ordning eller skjutas utan att F1 blir sämre. Flera saker delas mellan lagren (uppdrags- och fallkärnan, kvarnen, gravhögen) och ska byggas en gång.

Efter varje fas provas det med boten för enskilda funktioner, och med minst två riktiga spelare samtidigt för det sociala och för samarbete, eftersom boten inte kan avgöra om det är roligt.

## 10. Hur de gamla planerna förhåller sig

| Delas (görs en gång) | Skiljer sig |
|---------------------|-------------|
| Kanaler och `tell`, post, grupp, Hall of Fame, mötesplatser, rykte hos byn, moderering, tutorial, karta, gemensamma händelser, kvarnen och gravhögen | Äventyrslagret bygger innehåll runt strid och uppdrag (fem områden, klasser, hantverk). Mysterielagret bygger innehåll runt fall och byggare. Plattformen bär båda. |
| Stridsreglerna som redan är på plats | Med äventyrslagret av stängs strid av i stället för att byggas ut. |

Den tidigare äventyrsplanen är införlivad här och filen borttagen. Förslagen I1–I10 finns i avsnitt 5 och 8, de fem områdena i 8.1, uppdragssystemet i 8.2 och övriga system i 8.3.

## 10.1 Rykte hos byn (I10): gjort och kvar (2026-12-14)

Byggt i F1 (commit 43e6b77): `praise`, `warn`, `reputation`; poäng = närvaro (1 per 2 timmar, högst 20) + 3 per beröm − 3 per varning; titlar *främling*, *ett bekant ansikte* (3), *välkänd* (10), *en av byn* (20) och *misstrodd*. Wizards har alltid 20.

Numrering från diskussionen 2026-12-14 om hur NPC:ernas beteende kan påverkas:

1. **Not i LLM-NPC:ernas prompt. Gjort.** Prompten visar `Players here: Bob (är välkänd och omtyckt i byn)` med instruktion att färga tonen lite och aldrig nämna ryktet.
2. **Priser. Gjort 2026-12-15, bara rabatt.** Aldrig påslag. *Välkänd* (10 poäng eller mer) får 5 % och *en av byn* (20 poäng eller mer, och wizards) får 10 % på det man köper; främlingar och misstrodda betalar ordinarie pris, och vad butiken betalar dig ändras inte. Generalaffären (`shop.cs`) räknar via `ctx.World.GetVillageDiscountPercent`, policyn ligger i `ReputationService.DiscountPercent`, och köpmeddelandet nämner rabatten. Skylten visar fortfarande ordinarie pris. Övriga butiker har inget `buy`-kommando än och får samma rabatt när de byggs om.
3. **Bemötande och hjälp. Avgjort 2026-12-15: bara ton och hälsning.** Det är redan gjort genom noten i punkt 1 (varmare mot omtyckta, försiktigare mot misstrodda). Ingen vägrar hjälp och inga villkor på uppdrag eller ledtrådar via rykte.
4. **Hur ryktet byggs. Gjort** för närvaro och spelares beröm/varning. **Avgjort 2026-12-14: ingen automatisk upptäckt av stöld och svek.** Spelarna sköter det själva med `warn` och `praise`. **Saknas:** hjälpta nykomlingar som mått (även för Hall of Fame), om det önskas.

Rykte tar inget ifrån någon: bara rabatt för de välkända, ingen nekad hjälp och inga påslag.

## 11. Beslut som behövs

1. **Lager:** vilka lager ska finnas på servern vid start? Förslag: plattformen alltid, äventyr kvar som i dag, mysterier och byggande tillkommer när de är byggda. Med äventyrslagret av döljs strid och nivåer; ska monster då bli atmosfär eller tas bort?
2. **Progression:** vad ersätter nivåer i plattformen? Förslag: *förtroende* hos Millbrook (rykte som byggs på närvaro och hur man behandlar andra), titlar och möjlighet att få bygga. Inget av detta ska kräva att man löst ett fall eller klarat ett äventyr. Nivåer och XP stannar i äventyrslagret.
3. **Byggare:** vem får bli det och hur? Avgjort i riktning: inte genom att lösa mysterier eller klara äventyr. Förslag: ansökan, tid och rykte, och en wizards godkännande.
4. **Data eller kod för byggare:** godkänner du att byggare aldrig skriver C# och i stället använder datadrivna rum? Det är en stor men rätt designändring.
5. **Antal spelare:** hur många förväntar du dig samtidigt? Det styr hur mycket evenemang, grupper, gemensamma händelser och LLM-kostnad som är rimligt.
6. **LLM-kostnad:** fall och uppdragsgivare kräver fler LLM-NPC:er (vittnen, karavanledare). Vilken nivå är ok, och ska lättare modeller användas för bifigurer?
7. **Berättelse:** vill du en röd tråd (förslag: gravhögen och något som väcks, gemensam för fall 3 och äventyrets slutstrid) eller fristående fall och uppdrag?
8. **Klasser:** ja eller nej, om äventyrslagret byggs ut? Ja ger mer variation men kräver mer balansering.
9. **Gemensam kärna:** ska fall och uppdrag byggas på samma kärna (avsnitt 8.2)? Förslag: ja.
10. **Först:** börja med F1 (social plattform)? Förslag: ja, och sedan välja mellan F2 (mysterier) och F5 (äventyr) efter vad spelarna gillar.
11. **PvP: avgjort 2026-12-13, vi väntar.** Skyddet mot attacker mellan spelare är på plats (avsnitt 2).

## 12. Hur vi ser att det fungerar

- Tid från inloggning till första samtal med någon, NPC eller spelare (mål: under 2 minuter).
- Andel spelare som aldrig tar ett fall, ett uppdrag eller bygger men kommer tillbaka flera veckor i rad (mål: en tydlig majoritet; om den är liten fungerar inte plattformen).
- Återvändande spelare per vecka.
- Andel spelare som umgås med minst en annan spelare under en session (grupp, `tell`, handel, post).
- Tid från inloggning till första ledtråd, för dem som vill ha fall (mål: under 5 minuter, även ensam).
- Andel spelare som delar en ledtråd med en annan (mål: de flesta i fall 1).
- Antal som löser fall 1, och hur många av dem som hade hjälp av någon annan.
- Andel som gör gruppuppdrag tillsammans, om äventyrslagret är på.
- Antal byggare som publicerar något, och hur många ändringar som godkänns direkt.
- Antal gånger modellen läckte en dold fakta i test (mål: noll i de automatiska testerna).

## 13. Risker

- **Tomma rum:** en social plattform behöver folk, och utan striden och uppdragen finns färre skäl att logga in. NPC:erna med LLM måste bära upplevelsen när ingen annan är inloggad, och det kostar. Evenemang med fasta tider samlar folk på samma tid och är det viktigaste motmedlet.
- **Ingen krok:** utan mål kan nya spelare tappa riktningen. Välkomstflödet, "söker sällskap" och att NPC:erna tar kontakt är till för det.
- **Balans:** nya områden och uppdrag måste ge rimlig XP och svårighet. Det är en bedömning som bara går att göra genom spel.
- **Underhåll:** mer innehåll betyder mer att testa. Varje område bör få tester för spawn, utgångar och uppdrag, som de befintliga rummen.
- **Missbruk:** handel, post, grupper och fri text öppnar för mynt-fusk, spam och trakasserier. `report`, `ignore`, moderering och loggar ska finnas i F1.
- **Spoilers:** när ett fall är löst går lösningen att läsa i forum eller på chatten. Motmedel: nya fall, variation (olika skyldiga eller ledtrådar per omgång), och att varje spelare behöver ha sett ledtrådarna själv.
- **LLM-konsekvens:** modellen kan ändå motsäga sig eller bli för pratglad. Faktakort, spärrlistor och tester minskar risken men tar den inte bort.
- **LLM-kostnad och svarstid** växer med fler NPC:er och fler spelare.
- **Byggares kvalitet och missbruk:** granskning, kvoter och zoner behövs från början, inte efteråt.
- **Omfattning:** byggarsystemet och äventyrsinnehållet är de största enskilda arbetena. De kan delas upp och skjutas, så att F1 och F2 går att släppa utan F3 och F5.
- **Spelarlagring:** journal, uppdrag, post och rykte hör hemma i spelarfilen eller databasen, via de mekanismer som redan finns (`PlayerAccountService.UpdateAsync`, Postgres), så att inget förloras.
