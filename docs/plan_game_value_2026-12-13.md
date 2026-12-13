# Plan: spelvärde och spelarinteraktion

Skapad: 2026-12-13. Status: **förslag.** Det enda som är ändrat i spelet är stridsreglerna (se avsnitt 2). Punkterna väntar på Mats val (se avsnitt 8).

**Beslut 2026-12-13: vi väntar med PvP.** Det betyder ingen spelare-mot-spelare-strid, ingen duell och inga topplistor som bygger på att slå andra spelare. Frivillig konkurrens kan komma senare. Allt som rör PvP är markerat nedan.

Mål: en spelare ska tycka att det är ett bra spel, och spelare ska ha skäl att umgås, samarbeta och konkurrera med varandra.

Underlag: en genomgång av `World/` (rum, NPC:er, föremål, daemoner, `std/adventure.cs`, `std/player*.cs`) och kommandona i `Mud/Commands/`. Siffror nedan är räknade i koden; bedömningar av tempo och spelkänsla är mina uppskattningar och är markerade så. Jag har inte spelat igenom allt som en ny spelare.

## 1. Vad som finns i dag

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
| Sociala kommandon | `say`, `shout`, `whisper`, `who`, `emote` med namn på någon (personlig text), 14 färdiga emotes. |
| Ekonomi | Mynt (GC/SC/CC), köp och sälj i butik och värdshus, `exchange`, `give`. |
| Värld som lever | Tid, väder, NPC:er som går mellan platser, ambient reaktion på spelarnas handlingar. |
| Verktyg | Wizards bygger rum, NPC:er och föremål i spelet (`dig`, `link`, `create`) och ändringar slår igenom direkt. |

## 2. Bedömning

### Styrkor
- Systemen är ovanliga och hänger ihop: väder och tid påverkar magin, rykten sprids, NPC:er minns och reagerar. Det är det som ger spelet en egen karaktär.
- NPC:erna kan prata fritt och minns spelare. Det är ett försprång mot de flesta MUD:ar.
- Wizardverktygen gör det billigt att bygga ut världen.

### Brister (spelvärde)
1. **Innehållet tar slut snabbt.** Med 610 XP från bounties plus några dödade monster når en spelare ungefär nivå 6–7 på en eller två timmar (min uppskattning), och därefter finns inget att göra. Alla tre bounties är engångs.
2. **Världen är liten och rak.** Ett par rum i varje riktning, strandens ände är en återvändsgränd, och Whisperwood leder bara till gravhögen. Det finns få skäl att utforska, inga dolda platser och inga val.
3. **Få mål och få belöningar.** Bounties är rena kill-räknare. Det finns ingen berättelse som utvecklas, inga föremål att jaga utöver ett svärd, en vargpäls och gravklingan.
4. **Progressionen är platt.** Nivåer ger bara siffror. Ingen väljer något, så spelare blir lika varandra.
5. **Pengar har inget att köpa.** Efter första rustningen och några drycker finns inget att spara till eller spendera på.
6. **Döden saknar kostnad.** Man vaknar på torget med halv HP efter 5 sekunder. Det är snällt, men gör också striderna spänningslösa.
7. **Postkontoret har en postmästare men inget postsystem.** Rummet signalerar en funktion som inte finns.

### Brister (spelarinteraktion)
Detta är den största luckan. Spelare kan i dag bara prata, viska, ropa och ge saker. Det finns:
- **ingen grupp** (delad XP, delad bounty, tillsammans i strid),
- **ingen säker handel** mellan spelare,
- **inget meddelande till en spelare som är utloggad** (post),
- **inget gemensamt mål** som kräver fler än en spelare,
- **inget som visar andra spelares framgångar** utöver rykten,
- **ingen anledning att samlas på samma plats** (inget socialt nav med funktion),
- **ingen tydlig spelare-mot-spelare-regel**. Jag har inte verifierat om `kill` mot en annan spelare är möjligt och vad som då händer. Kontrollerat 2026-12-13: `kill <spelare>` fungerade utan skydd, även mot wizards och mot de fredliga NPC:erna (Lily, Tom, Bertram, butiksägarna). Den som dödade fick dessutom XP lika med offrets max-HP. **Rättat 2026-12-13:** `CombatRules` (`Mud/CombatRules.cs`) avgör nu vem som får attackera vem, och `KillCommand`, `ctx.Attack` och NPC-kommandot `attack` frågar den. Spelare får inte attackera spelare, ingen får attackera en wizard, och `IPeaceful` (på `NPCBase`, Lily och Tom) skyddar byns egna NPC:er utom mot wizards. Monster och djur går att attackera som förut. Fem tester i `CombatRulesTests`.

## 3. Förslag: spelarinteraktion (högst prioritet)

| # | Förslag | Varför det fungerar | Storlek | Ligger nära |
|---|---------|---------------------|---------|-------------|
| I1 | **Grupp** (`group`, `party`): inbjudan, gemensam gruppkanal, delad XP vid dödande, delad bounty-framgång för medlemmar i samma rum. | Det första som gör att två spelare vill spela ihop. | M | `CombatRewards`, `RecordKill` i `player.adventure.cs` |
| I2 | **Privat- och gruppkanal** (`tell`, `gt`) och en `chat`-kanal som man kan stänga av. | Snabb kommunikation mellan rum. `shout` räcker inte. | S | `Mud/Commands/Social/` |
| I3 | **Säker handel** (`trade <spelare>`): båda lägger fram saker och mynt och godkänner. | Skapar en spelarekonomi och skäl att möta andra. | M | `GiveCommand`, `CoinHelper` |
| I4 | **Post** i postkontoret: `mail <spelare> <text>`, `mail`, `mail read`, med bifogat mynt eller föremål. Postmästaren (en NPC) levererar och kommenterar. | Ger postkontoret en funktion och gör att man kan nå en utloggad vän. | M | `IHasCommands` i rummet, spelarens fil under `players/` |
| I5 | **Gemensamma händelser** med tidtabell: till exempel en flock vargar som anfaller byn, ett varghövdingsbesök, en handelskaravan. Kräver flera spelare, annonseras med `echo` och rykten, och ger belöning till alla som deltog. | Det är det som gör en server levande: något händer, ni måste ses. | M–L | `RUMOUR_D`, `ISpawner`, ett nytt `EVENT_D` |
| I6 | **Hall of Fame** och tavlor: topp-lista över nivå, dödade monster och uppdrag, uppslag på värdshuset. `who` visar nivå och plats. | Ger jämförelse och samtalsämnen. | S | `WhoCommand`, `ScoreCommand` |
| I7 | **Värdshuset som socialt nav**: `buy a round` (bjuda alla i rummet), tärningsspel och kortspel mellan spelare med insats, sånger och berättelser. | Ett rum där man vill stanna kvar. | M | tavernrummet, `IHasCommands` |
| I8 | **Skjuts upp (PvP):** duell (`duel <spelare>`), frivillig och med insats. Gör inte nu. Det enda som ingår nu är att stänga av `kill` mot spelare, om det inte redan är avstängt. | – | S (avstängning) | `KillCommand`, `CombatRewards` |
| I9 | **Samarbetsuppdrag och pussel** som kräver två: två spakar i gravhögen, en bro som en håller nere medan en annan går över, en bossfight med roller. | Tvingar fram samarbete. | M | rum med `IHasCommands` |
| I10 | **Spelarens rykte hos byn**: NPC:erna (LLM och vanliga) hälsar och prissätter efter vad spelaren gjort (hjälpt, stulit, dödat vänner). Spelare kan berömma eller varna varandra. | Gör handlingar märkbara för alla. | M | `NpcMemorySystem`, `MemoryPromotionRules` |

**Förslag på första steg:** I1, I2, I4 och I6. De är små till medelstora, ger omedelbar effekt och bygger på det som redan finns.

## 4. Förslag: innehåll och områden

Spelvärlden behöver mer att upptäcka, och områden för olika nivåer så att det finns något att sträva mot. Förslag på fem områden, ungefär 25 rum totalt:

| Område | Nivå | Innehåll (förslag) |
|--------|------|--------------------|
| **Kvarnen och bäcken** | 1–2 | Vattenkvarnen som redan nämns på tavlan och i torgets text men inte finns. Kvarnägaren (LLM), bybor som behöver hjälp, råttor i källaren. Lätta uppdrag för nybörjare. |
| **Strandgrottan** | 2–4 | Strandens återvändsgränd får en grotta med smugglare och ett skeppsvrak. Första rum med skatt och en dold utgång. |
| **Vägen österut och korsvägen** | 3–5 | En väg från by-torget till en handelsplats med marknad, en vägvaktare, banditer och en karavan som kan eskorteras (kopplar till I5). |
| **Whisperwood djupare** | 4–6 | Jägarens stuga, en häxas hydda (ett pussel och ett val), en glänta med varghövdingen, en dold stig. Förlänger skogen som i dag bara är två rum. |
| **Gravhögens djup** | 6–9 | Gravhögen blir ett litet fängelsehål på tre våningar med gravkammare, fällor, en nyckelkedja, en slutboss och gruppkrav (I9). Barrow Wight blir mellanboss. |

Dessutom:
- **Dolda utgångar och hemliga rum** (stödet finns: `HiddenExits`) som belönar den som läser beskrivningar.
- **Föremål med egenskaper**: några unika vapen och rustningar, magiska föremål (en lykta som lyser på natten, en stav för himlamagin), nycklar, kartor och brev som är ledtrådar.
- **Fler monster** med olika beteenden (flyr, ropar på hjälp, bara på natten, kräver eld eller silver) så att striderna inte är samma sak varje gång.
- **Byns liv**: marknadsdagar, högtider och årstider som styrs av `TIME_D`.

Storlek: ungefär 3–5 rum per dag av arbete med wizardverktygen och mallarna, plus balansering.

## 5. Förslag: uppdragssystem

I dag finns bounties med en kill-räknare i `std/adventure.cs`. Förslag: ett riktigt uppdragssystem som bygger vidare på det.

**Kärna (M):**
- Ett `IQuest`-kontrakt och en `QUEST_D`-daemon som håller uppdragen och spelarens framsteg (i spelarens state, som bounties nu).
- Flera typer av mål: döda, hämta ett föremål, leverera, tala med, utforska ett rum, vänta en viss tid, samla ihop en grupp.
- Flera steg i kedja, villkor (nivå, tidigare uppdrag, rykte) och belöningar (XP, mynt, föremål, rykte, en ny plats som öppnas).
- Kommandot `quest` visar aktiva uppdrag, nästa steg och en loggbok, med kort text per steg.
- Uppdragsgivare som NPC:er (inklusive LLM-NPC:erna), som kan introducera uppdraget i sina egna ord och reagera när det är klart.
- Ledtrådar och berättelse: brev, rykten och tavlor som pekar mot nästa steg.

**Varianter som ger variation:**
- **Dagliga och veckovisa** uppdrag som återkommer (så att det alltid finns något att göra).
- **Gruppuppdrag** som kräver två eller fler (I1, I9).
- **Uppdrag som LLM:en genererar** utifrån händelser i världen (en NPC saknar något, en spelare har dödat något), med fasta mallar och kontroll så att texten inte kan lova det spelet inte kan hålla.
- **Spelarposterade uppdrag**: en spelare lämnar en belöning på tavlan för andra.

**Berättelsen:** en röd tråd över de fem områdena, till exempel "något väcker de gamla gravarna" med Barrow Wight som en del och en större slutstrid. Rykten och LLM-NPC:erna kan prata om den.

## 6. Förslag: andra system som saknas

| System | Vad | Storlek |
|--------|-----|---------|
| **Klasser eller specialiseringar** | Några vägar (krigare, vandrare, himlamagiker) med egna färdigheter och val vid nivåhöjning. Kommandona `skills`, `train`. Gör spelare olika och ger skäl att samarbeta. | L |
| **Färdigheter** | Tränas genom användning (svärd, lås, läkekonst), som en MUD-klassiker. | M |
| **Hantverk och insamling** | Samla råvaror (malm, örter, skinn), smeden och en annan NPC tillverkar. Produkter som bara kan göras med hjälp av en annan spelare eller NPC. Ger mynt en mening. | M–L |
| **Mynt att spendera på** | Bostad (en egen kammare på värdshuset), uppgraderingar, fler butiker, en auktionstavla (spelare-till-spelare). | M |
| **Död med konsekvens** | Små kostnader: du tappar lite XP eller mynt, ett gravmärke på platsen där du dog som du kan hämta saker från. Måttligt, inte straffande. | S–M |
| **Tutorial och onboarding** | De första fem minuterna: en guidande NPC, hjälptext som dyker upp när man behöver den, ett första litet uppdrag. Ett kommando `newbie` eller ett mentorsystem där erfarna spelare får belöning för att hjälpa. | S–M |
| **Karta** | `map` som ritar upptäckta rum. Stor hjälp för att orientera sig i en växande värld. | M |
| **Hjälp och handbok** | Bra `help` per ämne, och en liten spelguide i spelet. | S |
| **Moderering och skydd** | Rapportera (`report`), ignorera (`ignore`), stumma, filter. Behövs när fler än vänner spelar. Kopplas till `ban` som finns. | S–M |
| **Berättare/DM-läge** | Wizards kan trigga händelser, flytta NPC:er och starta uppdrag live. Verktyg finns (`force`, `echo`, `summon`), men ingen struktur för ett event. | S |

## 7. Rekommenderad ordning

1. **Grundläggande interaktion (1–2 veckor):** I2 tell/kanaler, I6 Hall of Fame, I4 post, I1 grupp, tutorial och `help`. Små steg som direkt gör att två spelare märker varandra.
2. **Innehåll som håller (2–3 veckor):** uppdragskärnan (avsnitt 5), kvarnen och strandgrottan, en handfull nya föremål och monster, död med liten kostnad.
3. **Samarbete (2 veckor):** I3 handel, I5 första gemensamma händelsen, I9 första gruppuppdraget, vägen österut.
4. **Djup (längre):** klasser och färdigheter, hantverk, Gravhögens djup, Whisperwood djupare, rykte hos byn. Duell (I8) väntar tills PvP tas upp igen.

Efter varje steg: provköra med boten och med två riktiga spelare samtidigt. Boten räcker för enskilda funktioner men inte för att bedöma om spelare gillar att samarbeta.

## 8. Beslut som behövs

1. **Inriktning:** ska spelet främst vara samarbete (PvE), socialt och berättande, eller en blandning? Med PvP uppskjutet är samarbete det som återstår. Frågan är om striden mot monster ska vara kvar som en del (äventyr) eller tonas ned (socialt mysterie- och byggarspel, se anteckningen om en alternativ plan).
2. **PvP: avgjort 2026-12-13, vi väntar.** Kvar att göra: kontrollera och vid behov stänga av `kill` mot spelare (se avsnitt 2).
3. **Antal spelare:** hur många förväntar du dig samtidigt? Det styr hur mycket gemensamma händelser, grupper och LLM-kostnad som är rimligt.
4. **Berättelse:** vill du en röd tråd (förslag: gravhögen och något som väcks) eller fristående uppdrag?
5. **Klasser:** ja eller nej? Ja ger mer variation men kräver mer balansering.
6. **LLM:** fler LLM-NPC:er (uppdragsgivare, karavanledare) kostar mer per anrop. Vilken nivå av kostnad är ok?
7. **Första steget:** vilket paket ur avsnitt 7 ska göras först?

## 9. Risker

- **Balans:** nya områden och uppdrag måste ge rimlig XP och svårighet. Det är en bedömning som bara går att göra genom spel.
- **Underhåll:** mer innehåll betyder mer att testa. Varje område bör få tester för spawn, utgångar och uppdrag, som de befintliga rummen.
- **Missbruk:** handel, post och grupper öppnar för missbruk (mynt-fusk, spam, trakasserier). Moderering och loggning bör följa med.
- **LLM-kostnad och svarstid** växer med fler NPC:er och fler spelare.
- **Spelarlagring:** uppdrag, post och rykte läggs i spelarfilen eller databasen. Det behöver gå via de mekanismer som redan finns (`PlayerAccountService.UpdateAsync`, Postgres) så att inget förloras.
