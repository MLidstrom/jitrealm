# Plan: fyra nya spelarkommandon: `alias`, `follow`/`lose`, `brief`/`verbose` och `afk`

**Skapad:** 2026-12-18
**Status:** Genomförd 2026-12-18/19 (brief/verbose 17715eb, afk 78fbe7f, alias 04b2a78, follow/lose 87f66bf), CI grön. Besluten i 8 är tagna 2026-12-18. Inte byggt: automatisk idle för afk och NPC-följare.
**Underlag:** Läsning av `CommandRegistry`, `CommandFactory`, `GameServer.Commands.cs`, `CommandLoop.cs`, `GoCommand`, `Movement`, `LookCommand`, `RoomView`, `WhoCommand`, `TellCommand`, `NameList` och `PartyService`, och en genomgång av vilka kommandon som saknas (2026-12-18). Jämförelsen med andra LPMud:ar bygger på allmän kännedom om vanliga bibliotek, inte på en källa jag har kunnat läsa; den enda källa jag hittade (LPMud-FAQ:n från 1998) nämner aliaser som något nästan alla har.

---

## 1. Mål

Fyra kommandon som nästan alla LPMud:ar har och som vi saknar:

1. **`alias`** låter en spelare göra egna genvägar (`gac` för `get all from corpse`).
2. **`follow` och `lose`** låter en spelare följa efter en annan och gå med varje gång den går, och skaka av sig den som följer.
3. **`brief` och `verbose`** väljer om rummets beskrivning visas i sin helhet varje gång man går in i ett rum.
4. **`afk`** visar att man är borta en stund, så att andra inte väntar på svar i onödan.

Ordningen nedan är också den jag föreslår att de byggs i: minst risk först.

## 2. Vad ändras för spelarna

- Man kan korta ned sådant man skriver ofta.
- Man kan följa en kamrat utan att skriva riktningen varje gång.
- Rummen blir snabbare att läsa för den som kan dem.
- Andra ser att någon är borta, och `tell` säger det till den som skriver.
- Ingenting ändras för den som inte använder kommandona. Inget spelbalans- eller regelbeslut i övrigt: ingen bonus, ingen nytta i strid.

## 3. Gemensamt

- **Registrering:** en klass per kommando i `Mud/Commands/` (`CommandBase`), registrerad i `CommandFactory.cs`. Kategori: `alias`, `brief`, `verbose` och `afk` under *Utility*, `follow` och `lose` under *Navigation*.
- **Två ingångar för inmatning:** telnet och SSH går genom `GameServer.ProcessCommandAsync`, enspelarkonsolen genom `CommandLoop`. Allt som ska gälla alla inmatningar läggs på ett ställe som båda anropar. Detta gäller `alias`, som är det enda av de fyra som läser den rå raden.
- **Lagring per spelare** i spelarens eget tillstånd (`IStateStore`), som `ignored`, `friends` och `pose`. Det följer med spelaren och sparas med den. Följdinformation som inte ska sparas hålls i minnet (som `Parties`).
- **Text:** all speltext följer `docs/LANGUAGE_GUIDE.md` och går genom `Names`/`Grammar`; `LanguageLintTests` ska vara grön. Kommandon som andra ska se publicerar via `ctx.Act`/`RoomNotifier`, och `RoomChannelLintTests` ska vara grön.
- **Hjälp:** en rad i `help` per kommando (kommer av beskrivningen) och en rad i `help social` eller ett nytt ämne där det passar.
- **Tester:** ett testfall per regel nedan, i samma stil som `CommandTextTests` och `SocialTests`. Inga tester som kräver Postgres.

---

## 4. `brief` och `verbose`

**Vad:** `brief` slår på kort läge, `verbose` slår av det. Utan argument visas vilket läge man har. Standard: verbose, alltså som i dag.

**Effekt:** när man går in i ett rum (`go`, riktningarna, `flee`, `join`) visas bara rummets namn, utgångarna och vilka som är där, inte beskrivningen eller himlen. `look` utan argument visar alltid allt. Vid inloggning visas rummet fullt.

**Hur:**
- Läget sparas som `brief` i spelarens tillstånd.
- `GoCommand.WalkAsync` anropar i dag `new LookCommand().ExecuteAsync(...)` efter flytten. Det byts mot en ny metod i `LookCommand` för ankomst, som respekterar läget. `join` använder samma flytt och måste anropa den också (kontrolleras vid bygget).
- `RoomView` ändras inte. Det är det ställe där NPC:ernas prompt och `look` får samma underlag, och NPC:er ska fortfarande se hela rummet.

**Risker:** en spelare kan missa en detalj i en beskrivning som ändrats (till exempel ett nytt föremål nämnt i texten). Det är läget de själva valt.

**Tester:** läget sparas och visas; en flytt i kort läge visar namn, utgångar och närvarande men inte beskrivningen; `look` visar allt i båda lägena; ett nytt tecken har standard verbose.

## 5. `afk`

**Vad:** `afk [text]` markerar att man är borta, med en valfri text (till exempel "äter"). Man är tillbaka så fort man skriver något annat kommando, och då visas "You are no longer away." `afk` igen slår av det.

**Effekt:**
- `who` visar `[afk]` och hur länge, med texten om en finns.
- Den som skriver `tell` eller `whisper` till en som är borta får meddelandet levererat som vanligt och dessutom en rad: "Bob is away: äter."
- `look` visar "Bob (away)" i rummets lista. Det går genom `RoomViewEntry` så att en NPC:s prompt visar samma sak (principen: NPC:er ser det spelare ser).
- Ingen rad skickas till andra när någon går bort eller kommer tillbaka.

**Hur:**
- Tillstånd `afk` (text) och `afk_since` i spelarens tillstånd, rensas vid inloggning och utloggning.
- Kommandot som avslutar frånvaron läggs där kommandon tas emot (samma ställe som alias, i `GameServer`; konsolen har inga andra spelare, så där gör det inget).
- **Ignorering:** den som ignoreras av den frånvarande får ingen extra rad, så att frånvaron inte avslöjar något som en ignorering annars döljer.
- Texten rensas och kortas som annan spelartext (som `pose`: kontrolltecken bort, högst 80 tecken).

**Risker:** reputationens närvaropoäng räknar speltid (1 per 2 timmar, högst 20). Någon som är borta men inloggad får poäng. Det går redan i dag och ändras inte här; jag nämner det bara.

**Möjligt senare steg (inte i första versionen):** automatiskt "idle" efter en viss tid utan inmatning. `ISession` har ingen tid för senaste inmatning i dag (jag sökte efter Idle, LastActivity, LastInput), så det kräver en liten ändring i sessionerna.

**Tester:** `afk` sätter och rensar; ett annat kommando rensar; `who` och `look` visar märket; `tell` till en som är borta ger raden; ingen rad när mottagaren ignorerar avsändaren; utloggning rensar.

## 6. `alias`

**Vad:**
- `alias` listar dina genvägar.
- `alias <namn> <text>` skapar eller ersätter en.
- `unalias <namn>` tar bort en.

Man skriver `gac sword` och det blir `get all from corpse sword`: det man skriver efter genvägen läggs till sist. `$*` i texten sätts in där argumenten ska stå i stället för sist (`alias k kill $*` är då samma sak).

**Hur:**
- Ett litet steg, `AliasExpander`, anropas från både `GameServer.ProcessCommandAsync` och `CommandLoop` innan raden delas i ord. Det byter bara första ordet.
- Lagras som `aliases` (namn till text) i spelarens tillstånd.
- **Gränser:**
  - högst 30 genvägar,
  - namnet 1 till 12 bokstäver eller siffror,
  - texten högst 200 tecken,
  - en genväg kan inte börja med `alias`, `unalias`, `password`, `sshkey`, `quit`, `exit` eller `q`,
  - **en enda omgång:** en genväg som pekar på en annan genväg expanderas inte, så det blir aldrig en loop.
- **En genväg är ett kommando.** Ingen `;`-kedja i första versionen: en kedja skulle låta en rad göra många saker och kringgå sådant som begränsar hur ofta man kan skriva (till exempel ett kommando per tick).
- **Skydd av det som finns:** en genväg får inte ha samma namn som ett kommando eller en alias som redan finns (`CommandRegistry.GetCommand`), annars kan man råka stänga av `quit` eller `look`. Då får man ett svar som säger det.
- NPC:er och `force` påverkas inte: genvägar gäller bara det spelare skriver.
- Eftersom `password` är en dialog som tar flera rader får aldrig en genväg innehålla ett lösenord. Hjälptexten säger att genvägar sparas som vanlig text och inte ska användas för hemligheter.

**Tester:** expansion med och utan `$*`; argument läggs till sist; ingen expansion av genväg i genväg; avvisade namn (befintligt kommando, förbjudna ord); gränserna; `unalias`; listan; genvägarna överlever utloggning; en rad som inte börjar med en genväg ändras inte.

## 7. `follow` och `lose`

Det största av de fyra, eftersom det rör rörelsekoden.

**Vad:**
- `follow <spelare>` gör att du går med när den spelaren går. Utan argument visas vem du följer. `follow off` (eller `unfollow`) slutar.
- `lose` gör att de som följer dig slutar, och `lose <spelare>` bara den.

**Hur:**
- En ny `FollowService` i `Mud/Social/`, i minnet som `PartyService` (hålls inte kvar när servern stängs). Den håller par av följare och ledare.
- `Movement.TravelAsync` är den gemensamma vägen för `go`, `flee` (via `WalkAsync`) och `join`. När ledaren har kommit fram får varje följare i **samma rum som ledaren lämnade** göra samma resa med sitt eget `CommandContext` och sina egna rader ("Bob follows Mats north", i de tre personformerna, genom `MovementLines`). Följaren ser det nya rummet som vid en vanlig flytt (respekterar `brief`).
- Följaren går inte med om hen slåss (`InCombat`), är på väg att göra något annat, eller om ledarens utgång är dold (se 8).
- Cykler och kedjor: A följer B som följer A är förbjudet; man följer bara en. Följare i en kedja (A följer B som följer C) går med i tur och ordning, högst två led, så att en lång kedja inte ger många flyttar i samma tick.
- Högst 6 följare per ledare, samma tak som en grupp.
- Följande upphör vid utloggning (av någon av dem), när ledaren dör eller när någon av dem inte är i samma rum när det ska ske.
- Följande går genom spelloopen på samma tråd som allt annat; ingen ny låsning.

**Samspel:** `ignore` gäller: den som ignoreras av en spelare kan inte följa den, och blir inte tillsagd varför. Wizards kan följas, och följa andra, på samma villkor som andra spelare (se 8, beslut 2). `group` och `follow` är oberoende: man kan följa någon utan att vara i dess grupp.

**NPC:er:** NPC:er följer inte i första versionen. En NPC som följer en spelare vore en egen funktion (mål, vägval, `PATHING_D`) och ingår inte här.

**Risker:**
- Rörelsekoden är central. Ett fel kan flytta en spelare till fel rum eller lämna en spelare halvvägs. Mildring: följaren flyttas med samma `TravelAsync`, som redan lämnar spelaren kvar om rummet inte går att ladda.
- En följare som ledaren inte vill ha. Mildring: ledaren får en rad när någon börjar följa, och `lose` finns (se 8).
- Enspelarkonsolen har inga andra spelare, så `follow` finns inte där, som `group`.

**Tester:** följaren hamnar i samma rum; raderna läser rätt för den som går, den som följer och de andra (`CommandTextTests`); en följare i strid följer inte; `lose` tar bort; cykler vägras; taket; utloggning rensar; ignorering hindrar; en dold utgång (se 8); `flee` tar med sig följare som går mot samma rum (jag föreslår att `flee` *inte* drar med följare, se 8).

---

## 8. Beslut

Tagna 2026-12-18:

1. **`alias`: får en genväg ersätta ett vanligt kommando, och ska `;` tillåtas?** Nej till båda. Ett namn som redan är ett kommando får inte bli en genväg, annars kan någon stänga av `quit` eller `look` av misstag. Utan `;` är varje genväg ett kommando och kringgår inte hur ofta man får skriva.
2. **`follow`: vem får följa vem?** Vem som helst som inte ignoreras av ledaren. Ledaren får en rad när någon börjar följa, och `lose` tar bort följaren. Wizards kan följas på samma villkor. Det är enklare än att begränsa till gruppen och hjälper en ny spelare som vill hänga på en erfaren.
3. **`follow` och dolda utgångar:** följaren går inte genom en dold utgång och får inte veta varför. Samma regel som för `flee`: en hemlig passage ska inte avslöjas.
4. **`follow` och `flee`:** den som flyr drar inte med sig följare. Följarna ser att ledaren flydde.
5. **`brief`:** standard är verbose, så att inget ändras för den som inte väljer det. Himlen (tid och väder) utelämnas i kort läge.
6. **`afk` och NPC:er:** NPC:er ser märket, genom `RoomView`. Automatiskt idle ingår inte i första versionen, eftersom det kräver ändring i sessionerna.
7. **Ordning och pushar:** `brief`, `afk`, `alias`, `follow`, i den ordningen, med en push per färdig del (CI kostar pengar).

## 9. Faser

| Fas | Innehåll | Klart när |
|-----|----------|-----------|
| 1 | `brief` och `verbose` | Test för läget och för flytt i kort läge är gröna |
| 2 | `afk` | Märket syns i `who`, `look`, och `tell` svarar |
| 3 | `alias` och `unalias` | Expansion fungerar i både telnet/SSH och konsolen |
| 4 | `follow` och `lose` | Följare flyttas säkert och raderna läser rätt |

Varje fas avslutas med hela testsviten grön, CI grön, och en uppdatering av `help`, CLAUDE.md (de delar som beskriver kommandon) och den här planens status.

## 10. Risker i korthet

| Risk | Följd | Mildring |
|------|-------|----------|
| `follow` rör central rörelsekod | Fel rum eller halv flytt | Samma `TravelAsync`, test, ingen kedja av följare |
| En genväg stänger av ett kommando | Spelaren kan inte avsluta eller titta | Namnet får inte vara ett kommando |
| En genväg med flera kommandon | Kringgår begränsningar | Ingen `;`, en genväg är ett kommando |
| `afk` avslöjar en ignorering | Integritet | Ingen extra rad till den som ignoreras |
| `brief` döljer ny information | Spelaren missar något | Spelarens eget val; `look` visar allt |
| Följare avslöjar en dold utgång | Hemlig passage kommer ut | Följare tar inte dolda utgångar |

## 11. Dokumentation som uppdateras vid genomförande

`help`-texterna (kommer av kommandobeskrivningarna), `help social`/`HelpTopics`, CLAUDE.md (kommandotabellen och avsnittet om rörelse), och den här planens status.
