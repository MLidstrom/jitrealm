# Features som lockar spelare till JitRealm

**Datum:** 2026-12-17
**Status:** Idéunderlag och prioriteringsförslag. Ingen kod är ändrad.
**Noterat 2027-01-02:** Dokumentet beskriver läget 2026-12-17. Sedan dess finns bland annat en webbklient med karta, kommandoförslag och grafisk scen, och kommandot `alias`. Vad som är byggt står i [ROADMAP.md](ROADMAP.md).

## Utgångspunkt

JitRealm har redan en ovanlig kärna: LLM-NPC:er som minns, en levande by, ett socialt lager (tell, whisper, mail, grupp, rykte, vänner, chat, Hall of Fame) och en värld som kan ändras i drift. De största luckorna handlar därför inte om fler kommandon, utan om att:

1. **locka in nya spelare** – göra det enkelt att börja spela,
2. **ge dem ett första mål** – veta vad man ska göra de första 15–30 minuterna,
3. **ge dem skäl att komma tillbaka** – vanor, relationer och pågående historier.

## Sammanfattning och prioritering

| Prioritet | Område | Varför |
|---|---|---|
| 1 | Webb-/mobilklient + guidad första kvart | Störst effekt på antalet nya spelare |
| 2 | Uppdragsjournal, NPC-drivna questlines, återkommande evenemang och NPC-brev | Ger mål, riktning och vana |
| 3 | Gemensamma mysterier och gruppinnehåll | Skapar community och anledning att bjuda in vänner |
| 4 | Spelarekonomi/hantverk och progression med val | Långsiktig retention och roller |
| 5 | Byggande i liten form | Starkt ägande, men kräver moderering – bör komma sist |

---

## 1. En webb-/mobilklient (största tillväxthaken)

I repot finns ingen webbklient – bara `docs/WEB_FRONTEND_PLAN.md`. Telnet och SSH är en hög tröskel för nya spelare.

**Förslag:**

- Samma backend, en enkel webbläsarklient via WebSocket.
- Inloggning med kontonamn och lösenord, inga extra installationer.
- Klickbara utgångar, autocomplete, karta och fungerande layout på mobil.
- Möjlighet att dela en länk till spelet och att ta skärmbilder.

**Varför:** Det är förmodligen den enskilt största faktorn för att få in nya spelare och göra community och delning enklare.

---

## 2. En guidad första kvart

Välkomstguiden finns, men den är textbaserad. Gör första sessionen till en liten scen.

**Förslag:**

- Bertram eller Lily tar emot spelaren, ger ett enkelt uppdrag och förklarar tre saker: prata, gå och plocka upp.
- En tydlig "Vad kan jag göra nu?"-ruta och en minikarta över Millbrook.
- Se till att spelaren pratar med en NPC och får ett svar som visar att NPC:n minns dem innan minut 10.
- Belöning efter första uppdraget: en titel, några mynt och en ledtråd till nästa sak.

**Varför:** Låg insats, direkt effekt på konvertering och på hur spelet upplevs de första minuterna.

---

## 3. Uppdragsjournal med NPC-drivna kedjor

Mål, planer, minnen och perception finns redan, men det saknas en synlig uppdragsjournal och riktiga questlines.

**Förslag:**

- Kommandon som `journal` eller `quests` med 3–5 korta kedjor i Millbrook.
- Personliga uppdrag från NPC:er som bygger på relation och rykte, till exempel bära ett brev, medla i en tvist eller lösa ett litet mysterium.
- Belöningar som kopplar till befintliga system: mynt, en besvärjelse, ett namngivet vapen eller en titel.
- Undvik generiska "döda X"-räknare. Använd LLM-NPC:erna och det sociala spelet i stället för att konkurrera med dem.

**Varför:** Ger riktning och något att återvända till utan att bygga ett tungt system.

---

## 4. Gemensamma mysterier och delad kunskap

Detta finns redan som idé i `docs/plan_social_mystery_2026-12-13.md` och är den starkaste multiplayer-anledningen.

**Förslag:**

- En anslagstavla med ett mysterium i taget.
- En delad journal där spelare kan bidra med ledtrådar och slutsatser.
- Ett fast mötestillfälle där mysteriet kulminerar.

**Varför:** Får spelare att prata, samarbeta och komma tillbaka vid en bestämd tid.

---

## 5. Återkommande evenemang

**Förslag:**

- En kalender i spelet med värdshuskvällar, marknadsdagar, säsongsfester och väderstyrda händelser.
- Befintlig `mail` kan påminna, och `who`/`chat` kan samla folk.
- Både wizards och spelare bör kunna arrangera enklare kvällar.

**Varför:** Återkommande evenemang skapar vanor och word-of-mouth.

---

## 6. Gruppinnehåll för 2–6 spelare

Gruppsystemet finns, men det finns få skäl att använda det.

**Förslag:**

- Gruppuppdrag och co-op-pussel eller dungeons med skalning.
- En "letar efter grupp"-tavla eller matchning.
- Delad XP finns redan i stridsbelöningarna – bygg vidare på det.

**Varför:** Ger spelare en anledning att bjuda in vänner.

---

## 7. Progression med val och samling

Nivåer ger i dag mest siffror. Lägg till valfrihet och samlande.

**Förslag:**

- Vid level-up: välj mellan perks, besvärjelser eller vapenstilar.
- Achievements, titlar och märken (Hall of Fame finns redan).
- En samlingsjournal för fiskar, örter, lore, namngivna vapen och platser.
- Säsongsbetonade kosmetiska belöningar.

**Varför:** Ger långsiktiga mål utan att göra spelet obalanserat.

---

## 8. Säker spelarekonomi och hantverk

Posten med paket finns. Nästa steg:

**Förslag:**

- Direkt handel mellan spelare med bekräftelsefönster så att ingen blir lurad.
- Marknadstavla eller spelarbodar.
- Hantverk: smide, matlagning och alkemi med insamlade material.

**Varför:** Skapar roller, gör mynt meningsfulla och ger folk skäl att söka upp varandra.

---

## 9. Byggande – börja litet

Att låta spelare bygga egna rum är lockande men riskabelt (moderering, säkerhet).

**Förslag:**

- Börja med ett gemensamt byggprojekt, till exempel bygg en bro eller pynta värdshuset inför en fest.
- Använd färdiga mallar och låt wizards godkänna.
- Om det fungerar kan spelarbostäder komma senare.

**Varför:** Ger ägande och långsiktig retention, men bör inte vara första steget.

---

## 10. Asynkrona skäl att komma tillbaka

Detta passar JitRealm särskilt bra eftersom NPC:erna redan minns.

**Förslag:**

- NPC-brev eller mail när man varit borta: till exempel "Lily undrar var du höll hus."
- En automatisk bykrönika eller "nyhetstidning" som sammanfattar vad som hänt och skvallret som gått.
- En roterande daglig liten uppgift eller ett rykte.

**Varför:** Ger spelaren en anledning att logga in även när ingen annan är online.

---

## 11. Tillgänglighet och QoL

**Förslag:**

- Autocomplete, alias och karta.
- Klickbara utgångar, särskilt i webbklienten.
- Färgteman och smidig återupptagning av sessionen.

**Varför:** Inte en feature som lockar i sig, men det avgör om folk stannar.

---

## Rekommenderad MVP

Om man vill börja smalt och få mest effekt per insats:

1. **Webbklient + guidad första kvart.**
2. **Uppdragsjournal med 3–5 questlines.**
3. **NPC-brev och en enkel evenemangskalender.**
4. Därefter: **gemensamma mysterier och gruppinnehåll.**
5. Sist: **spelarekonomi/hantverk, djupare progression och byggande i liten form.**

## Undvik eller skjut upp

- **PvP** – det är redan beslutat att vänta med det.
- **Fler rena "döda X"-bounties** – JitRealms särart är det sociala och NPC:er som minns, inte stridsgrind.
- **Storskaligt spelarbyggande innan moderationsverktyg finns** – börja med ett gemensamt projekt.

## Mätetal att följa

För att veta om satsningarna fungerar:

- Andel nya spelare som klarar första uppdraget.
- Andel som pratar med minst en NPC under första sessionen.
- Återkomst efter 1 och 7 dagar.
- Andel som deltar i grupp eller evenemang.
- Antal aktiva mysterier/uppdrag som slutförs per vecka.

## Koppling till befintliga dokument

- `docs/WEB_FRONTEND_PLAN.md` – webbklienten.
- `docs/plan_social_mystery_2026-12-13.md` – sociala mysterier, gemensam kunskap, evenemang och byggande.
- `docs/ROADMAP.md` – övergripande fasplanering.
- `docs/NPC_MEMORY_AND_GOALS_PLAN.md` – NPC-minnen och mål som kan bära NPC-brev, personliga uppdrag och bykrönika.
