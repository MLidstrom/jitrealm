# Plan: Snygg webb- och mobilklient för JitRealm

**Datum:** 2026-12-21
**Tillagt 2027-01-02:** fas 6, konton med e-postadress och bekräftelsemail. Den behövs innan registreringen öppnas för alla.
**Avstämd mot koden 2027-01-02:** de 42 öppna rutorna i avsnitt 8 och 10 är genomgångna. 19 är avbockade och 23 är öppna; en rad i kursiv under varje ruta säger varför.
**Status (2027-01-02):** Gränssnittets texter finns på engelska och svenska (`web/src/lib/i18n/`), men det går inte att välja språk än. En push till `main` läggs ut på en testserver när kontrollerna är gröna (`.github/workflows/deploy.yml`).
**Status (2026-12-27):** Fas 0 och 1 byggda 2026-12-21. Större delen av fas 2 är byggd och committad (se statusraden i avsnitt 8; kryssrutorna där är inte genomgångna). Spelvyn byggdes om efter en mockup 2026-12-26, med mörkblått förvalt tema (gränssnittet är engelska, i18n med svenska kommer senare), se [plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md). Wizard-arbetsytan, delning och härdningen (fas 4 och 5) är inte gjorda.
**Målgrupp:** utvecklare, designers och världsbyggare i JitRealm
**Relaterade dokument:**

- `docs/player_growth_ideas_2026-12-17.md` — visionen och MVP-ordningen som denna plan detaljerar
- `docs/WEB_FRONTEND_PLAN.md` — äldre teknisk skiss; **denna plan ersätter den där de krockar**
- `docs/plan_social_mystery_2026-12-13.md` — sociala system som klienten ska lyfta fram
- `docs/LANGUAGE_GUIDE.md` — hur spelet namnger saker i text
- `docs/NPC_MEMORY_AND_GOALS_PLAN.md` — NPC-minnen, mål och kunskapsbas
- `SECURITY.md` — hotmodell, TLS, hemligheter och rapportering
- `CLAUDE.md` — arkitektur, kommandon och konventioner

---

## 1. Sammanfattning

JitRealm är redan en komplett MUD-server med konton, värld, strid, NPC:er med minnen och
ett inbyggt kommandospråk. Det som saknas är **dörren in**: en klient som gör att en ny
spelare kan hitta hit, bli välkomnad och förstå vad den ska göra — utan att installera
något och utan att kunna telnet.

Detta dokument beskriver en webb- och mobilklient med namnet **Millbrook** (arbetsnamn)
och designriktningen **Postmark**. Klienten ska:

1. Kännas gjord för JitRealm, inte som en mall. Sval, läsbar och saklig, med byskyltens
   och postkontorets enkla former i stället för generiska AI-designmönster (se 2.12).
2. Vara **mobil först**: en kolumn, tummen når allt, tangentbordet stör inte, och den går
   att lägga till på hemskärmen som en PWA.
3. Tala med **samma backend, samma regler och samma spelvärld** som telnet och SSH.
   Ingen spelogik dupliceras i klienten.
4. Göra spelets styrkor **synliga**: rummen, kartan, personerna, samtalen, uppdragen och
   världens skönhet — inte bara en ström av text.
5. Vara **säker nog att exponera mot internet**: server-side autentisering med samma
   `PlayerAuthenticator`, HttpOnly-cookies, TLS, CSP, rate limits och tydliga gränser.

### 1.1 Leveranser i ordning

| Nr | Leverans | Innehåll | När |
|---|---|---|---|
| 1 | **Webbaserad MVP** | Registrering, inloggning, spela, rum med klickbara utgångar, status, inventarium, enkel karta (nuvarande rum och grannar), kommandofält med autocomplete, mobillayout, återanslutning, PWA-skal | Fas 0–2 |
| 2 | **Berättelse och socialt** | Kompislista/vem är online, grupp, brev, rykte, uppdragsjournal (när spelet har data för det), förbättrad karta och personkort | Fas 3 |
| 3 | **Tillväxt och wizard** | Dela-som-postkort, onboarding-kort för nya spelare, push-notiser (valfritt), wizard-arbetsyta med filredigering och kompilering | Fas 4 |
| 4 | **Härdning och release** | Säkerhetsgranskning, lasttest, tillgänglighetsrevision, driftsättning, dokumentation | Fas 5 |

### 1.2 Framgångsmått

Mät i första hand det som `player_growth_ideas_2026-12-17.md` pekar ut:

- **Tid till första kommando:** median under 2 minuter från registrering till att spelaren
  har rört sig eller sagt något.
- **Första NPC-samtal:** andel nya spelare som pratar med en NPC under första sessionen.
- **D1/D7-retention:** andel som återvänder dagen efter respektive en vecka senare.
- **Första uppdraget klart:** andel nya spelare som slutför minst ett uppdrag.
- **Mobilanvändning:** andel sessioner från mobil och andel lyckade återanslutningar.
- **Tekniskt:** inga regressioner i telnet/SSH, p95-tid för kommando under 150 ms,
  inga ohanterade WebSocket-undantag i loggen.

Inga siffror på besöksmängd eller konvertering utlovas; mätvärdena sätts upp i Fas 2
(minimalt: serverlogg + räknare i `UsageReport`, senare anonym produktanalys med samtycke).

### 1.3 Omfattning

**Ingår:**

- Ny `ISession`-implementation för webben (`WebSession`) och en in-process Kestrel-värd.
- Autentisering, registrering, utloggning och sessionshantering över HTTP + WebSocket.
- Statisk SvelteKit-app (SPA) med designsystem, spelvy, statuspaneler och mobil-PWA.
- Strukturerad tillståndsbild (rum, spelare, inventarium, karta, strid) ovanpå befintliga
  `RoomView`, `IPlayer`, `RoomMap` och `WorldState`.
- Wizard-arbetsyta i ett senare skede, återanvänder `WizardFilesystem` och `AtomicFile`.
- Tester, CI, driftsättning och säkerhetsdokumentation.

**Ingår inte:**

- Att ersätta telnet eller SSH. De ska fortsätta fungera oförändrat.
- Ny spelogik i klienten (strid, ekonomi, NPC-beteende, världsregler).
- PvP, storskaligt byggande eller andra features som growth-dokumentet säger "senare".
- Native iOS/Android-appar. PWA räcker först; native är en senare fråga.
- Konton via tredjepart (Google/Discord) i MVP. Kan läggas till senare utan att ändra
  kontomodellen.
- En egen realtidsmotor (SignalR, Redis, separat Node-server). Vi håller det enkelt:
  en process, en källa till sanning.

### 1.4 Vägledande principer

1. **Spelet är sanningen.** Klienten visar och skickar kommandon; den äger ingen state som
   kan hamna i otakt med servern. Servern skickar auktoritativa tillståndsbilder.
2. **Texten är upplevelsen.** Designen ramar in texten, konkurrerar inte med den. Inga
   blinkande paneler, inga röda varningsfärger i onödan, ingen "dashboard-känsla".
3. **Mobilen är huvudplattformen.** Desktop är en utökad version av mobilen, inte tvärtom.
4. **Progressiv förfining.** Allt fungerar utan JavaScript-tunga paneler; wizard-editorn
   laddas bara när en wizard öppnar den; kartan och journalen är förbättringar ovanpå
   en fullt spelbar textklient.
5. **Säkerhet är inte ett lager på slutet.** Auth, cookies, CSP och gränser designas i Fas 1.
6. **Tillgänglighet är en del av designen.** Kontrast, tangentbord, skärmläsare och
   rörelsenedsättning är krav, inte "nice to have".
7. **Inga AI-tells.** Inga generiska AI-paletter, standardtypsnitt, mallayouter eller
   poetisk UI-copy. Copy och design granskas med checklistan och lint-grindarna i 2.12.

---

## 2. Designriktning: Postmark

### 2.1 Känsla

Designriktningen **Postmark** kommer från Millbrooks postkontor och byskyltar: stämplar,
adressrader, anslag och vägvisare. Ytan är sval och ren, inte en gammal bok. Det enda
utsmyckade elementet är **rumsstämpeln** (`RoomPostmark`) som visas varje gång spelaren
byter rum: en kompakt stämpel med rumsnamn, tid och väder. Den markerar en ny scen och
visar samtidigt sådant spelet redan vet.

**Nyckelord:** sval, saklig, läsbar, vardaglig, bykänsla, hantverksmässig.

**Inte:** varm crème med terrakotta och boktrycksserif (det vanligaste AI-designklustret),
lyktor och pappersstruktur, neonterminal, cyberpunk, glasmorfism, generisk mörk dashboard,
glansiga knappar, emoji i menyer, poetisk UI-copy. Se 2.12 för de konkreta förbuden.

### 2.2 Färgpalett och teman

Tre teman. Första besöket följer systemets `prefers-color-scheme`; Daylight används när
systemet inte anger något, i dokumentationen och i OG-bilden.

| Token | Daylight (ljust) | Dusk (mörkt) | High contrast |
|---|---|---|---|
| `--bg` | `#EEF2EE` | `#0F1A1F` | `#000000` |
| `--bg-raised` | `#FFFFFF` | `#16262C` | `#0A0A0A` |
| `--bg-sunken` | `#E2E8E2` | `#0A1215` | `#000000` |
| `--ink` | `#16232B` | `#E6EEEA` | `#FFFFFF` |
| `--ink-muted` | `#4D5F66` | `#A6B8B8` | `#E6E6E6` |
| `--ink-faint` | `#566A70` | `#7D9294` | `#CFCFCF` |
| `--accent` | `#C23A2B` | `#E26050` | `#FFD43B` |
| `--accent-soft` | `#E9A39A` | `#F0A093` | `#FFE58A` |
| `--positive` | `#2F6B4F` | `#7DB696` | `#7CFF7C` |
| `--time` (tid och väder) | `#7D5C10` | `#DFB24A` | `#FFD43B` |
| `--danger` | `#A62E23` | `#F27363` | `#FF6B6B` |
| `--info` | `#2D5F8A` | `#7FB0D8` | `#6BD5FF` |
| `--line` (dekor) | `#C8D2CC` | `#2A3B41` | `#FFFFFF` |
| `--line-strong` (kant på fält och knappar) | `#6F8187` | `#5F7A82` | `#FFFFFF` |
| `--focus` | `#C23A2B` | `#DFB24A` | `#FFD43B` |

Kontrasten är uträknad mot `--bg`, `--bg-raised` och `--bg-sunken`: text i `--ink`, `--ink-muted`,
`--ink-faint` och `--time` ger minst 4,5:1 i Daylight och Dusk, och `--line-strong` minst 3:1
(WCAG 1.4.11 för kanter på fält och knappar). `--line` är bara dekor och används aldrig som
ensam markering av ett fält. `--accent` används som text och ikon endast på `--bg` och
`--bg-raised`; på `--bg-sunken` ger den 4,29:1 i Daylight, och i Dusk ger den 4,47:1 på
`--bg-raised`. Kontrollen körs om i CI när paletten ändras.

**Användning:**

- Bakgrunden är en jämn, sval yta. Inga texturer, papperskorn eller träeffekter.
- `--accent` (postlåderöd) används sparsamt: primärknappar, aktiv flik, fokusring och
  markeringen av nuvarande rum i kartan. Aldrig som stor bakgrund bakom text.
- Kontrasten ska klara WCAG AA (4,5:1 för brödtext, 3:1 för stor text) och verifieras i
  CI med axe och manuellt i varje tema.
- Spelets ANSI-färger mappas in i paletten (se 5.4) så att `MudFormatter`-färgerna passar
  i alla teman; high contrast använder rena färger.

### 2.3 Typografi

| Roll | Typsnitt | Stil | Användning |
|---|---|---|---|
| Display | **Bricolage Grotesque** (variable, self-hosted via Fontsource) | 600–700 | Sidrubriker, rumnamn, ordmärket, postkort |
| UI/brödtext | **Public Sans** (variable) | 400–600 | Knappar, paneler, formulär, hjälptext |
| Speltext | **IBM Plex Mono** | 400–500, 15–16 px, radavstånd 1,6 | Transcript, kommandofält, kod |
| Siffror | Public Sans tabular | – | HP, nivå, tid, mynt |

**Regler:**

- Rumsnamnet i transcriptet sätts i Bricolage Grotesque 600, 1,3 rem, direkt i
  `RoomPostmark` tillsammans med tid/väder. Ingen ornamental avdelare.
- Transcriptet är IBM Plex Mono eftersom spelet är textbaserat och ANSI-kolumner ska
  stämma; UI utanför transcriptet är Public Sans.
- Max radlängd i transcriptet: 72 tecken på desktop (centrerad kolumn), fri bredd på mobil.
- Inga externa CDN:er. Typsnitten buntas och subsettas (latin + svenska tecken).
- Förbjudna typsnitt i klienten: Inter, Space Grotesk, Fraunces, Playfair Display,
  JetBrains Mono. De får inte finnas i `package.json` eller byggd CSS; kontrolleras av
  `npm run design:lint` (2.12).

### 2.4 Form och material

- **Hörn:** 4 px på knappar, fält och utgångsskyltar; 8 px på paneler, sheets och modaler.
  Inga 999 px-pillor för allt; endast små statusdetaljer får vara runda.
- **Kanter:** 1 px `--line`. Aktivt tillstånd får en 2 px `--accent`-kant eller en svag
  bakgrundston (12 % av accenten); inga glödande kanter.
- **Skuggor:** endast på svävande lager (bottom sheet, modal, toast), låg opacitet.
  Inga drop-shadows på vanliga kort och ingen `backdrop-filter`/glasmorfism.
- **Rumsstämpeln (signaturen):** `RoomPostmark` är en liten rektangulär stämpel med en
  2 px ram i `--accent` (eller `--line` när den inte är aktiv), rumsnamn i Bricolage och
  en rad med tid och väder i `--time`. Den ligger i vänstermarginalen på desktop och
  inline på mobil. Ingen animation; den ritas en gång per rumsbyte.
- **Ikoner:** Lucide (linjära, 1,5 px) och tre egna funktionella SVG:er: kompassros
  (kartan), poststämpel (delning), pil (utgångar). Inga dekorativa ikoner i menyer och
  inga emoji. Alla dekorativa ikoner får `aria-hidden`.

### 2.5 Rörelse och ljud

- **Rörelse:** endast funktionella övergångar: 140–180 ms ease-out för sheets och paneler.
  Ny text i transcriptet visas direkt utan toning. Inga scroll-reveals, parallax, pulsande
  element eller loopande animationer.
- **`prefers-reduced-motion: reduce`:** stänger av alla övergångar utom omedelbara
  tillståndsändringar; ingen auto-scroll-animation.
- **Ljud:** inget ljud i klienten. Inga WebAudio-signaler, inga ljudfiler och ingen
  ljudinställning i MVP eller senare faser.

### 2.6 Ton och copy (engelska som UI-språk i MVP)

UI-kromet är sakligt och rakt. Spelvärldens stämning kommer från serverns text; klienten
lägger inte till egna poetiska rader, utropstecken eller omskrivningar.

| Plats | Text |
|---|---|
| Landningssida, rubrik | "Millbrook remembers." |
| Landningssida, underrubrik | "A text MUD where NPCs keep memories of your conversations." |
| Primär CTA | "Create an account" |
| Sekundär CTA | "Log in" |
| Registrering | "Choose a name: 3 to 20 letters and numbers." |
| Lösenord | "8 to 128 characters." |
| Inloggning | "Log in." |
| Tomt transcript | "Type a command, or pick an exit below." |
| Återanslutning | "Connection lost. Reconnecting." |
| Försök | "Retry now" |
| Återansluten | "Connected." |
| Utloggad | "Signed out." |
| Okänt kommando | "Unknown command. Type help for the command list." |
| Förbjuden väg (wizard) | "Wizards only." |
| Dubbelinloggning | "This account is open in another tab or device." |
| 404 | "Page not found." |
| Offline | "No connection. Reconnect to keep playing." |
| Ny version | "A new version is ready." + "Reload" |
| Mobil "more" | "More" |

All copy ligger i `web/src/lib/i18n/en.ts` (senare `sv.ts`). Spelets egna texter
översätts inte av klienten; de kommer från servern. Reglerna i 2.12 gäller alla strängar
i `en.ts` och `sv.ts`.

### 2.7 Layouter

#### Desktop (≥ 1100 px)

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  Millbrook           [Room name]             ◐ Day 12:40       ⚙  Mats ▾     │
├───────────────┬──────────────────────────────────────────────┬───────────────┤
│ CHARACTER     │  ┌─ THE SLEEPY DRAGON INN ───────────────┐  │  IN THE ROOM  │
│ Mats          │  │ Day 12:40 · Clear · 14°C              │  │  Bertram      │
│ Level 3 · 42/60│  └───────────────────────────────────────┘  │  a cat        │
│ ▓▓▓▓▓▓░░░░    │                                              │  Lily         │
│               │   Warm light spills across worn oak tables. │               │
│ EQUIPMENT     │   ...                                        │               │
│ Rusty sword   │                                              │  EXITS        │
│ Linen tunic   │   You say: "Good evening."                  │  → north      │
│               │   Bertram says: "Welcome, traveller!"       │  ↓ south      │
│ PACK          │                                              │  → east       │
│ 2 bread       │   ┌────────────────────────────────────┐     │               │
│ 14 copper     │   │ > _                                │     │  MAP          │
│               │   └────────────────────────────────────┘     │  [mini map]   │
│ [Journal]     │                                              │               │
│ [Map]         │                                              │               │
└───────────────┴──────────────────────────────────────────────┴───────────────┘
```

- Vänster kolumn: karaktär, HP/XP, utrustning, ryggsäck (kollapsbara sektioner).
- Mitten: transcript + kommandofält. Fältet är alltid synligt längst ned i mittenkolumnen.
  Varje rumsbyte inleds med `RoomPostmark` (rum, tid, väder).
- Höger kolumn: personer i rummet, utgångar som skyltar, mini-karta, ev. stridsbanderoll.
  Panelerna kan döljas; på < 1100 px blir de flikar/drawers.
- Topprad: rumnamn, tid/väder, inställningar och kontomeny.

#### Tablet (700–1099 px)

Två kolumner: transcript + kommandofält i huvudytan; högerkolumnen blir en drawer som
öppnas med en knapp ("Room") och innehåller personer, utgångar och karta. Vänsterkolumnen
blir en "Character"-drawer.

#### Mobil (< 700 px)

```
┌─────────────────────────────┐
│ ☰  The Sleepy Dragon Inn  ◐ │  ← sticky top bar, 48 px
├─────────────────────────────┤
│                             │
│   [transcript, en kolumn]    │
│   ...                        │
│                             │
│   ┌─────────────────────┐   │
│   │ You say: ...        │   │
│   └─────────────────────┘   │
│                             │
│  [→ north] [↓ south] [→ east]│  ← utgångsskyltar, alltid nåbara
├─────────────────────────────┤
│ > __________________  [→]  │  ← composer, safe-area
└─────────────────────────────┘
```

- **Sticky top bar:** rumnamn (trunkerat), tid/väder, meny (☰) för karaktär, karta,
  socialt, journal och inställningar. Menyn öppnar en bottom sheet.
- **Utgångsskyltar:** en horisontell rad precis ovanför composern med rummets synliga
  utgångar (och "More" om de är många). Att trycka på `north` skickar `go north` direkt.
  Skyltarna scrollar horisontellt och syns alltid, även när transcriptet scrollats.
- **Composer:** fäst vid botten, `font-size: 16px` (för att undvika iOS-zoom), skickar med
  Enter/knappen. På mobil visas en kommandopalett-knapp bredvid för autocomplete.
- **Keyboard:** `visualViewport` används för att hålla composern ovanför tangentbordet;
  transcriptet scrollar till senaste raden när tangentbordet öppnas.
- **Bottom sheets:** karaktär, inventarium, karta, personer, socialt, journal, inställningar.
  Draghandtag, fokusfälla, stäng med Escape/svep ned; de täcker max 88 % av höjden.
- **Safe areas:** `env(safe-area-inset-bottom)` på composer; `100dvh` på app-skalet; undvik
  `100vh` så iOS-adressfältet inte klipper innehållet.
- **Touch:** alla klickytor minst 44×44 px; inga hover-only-funktioner; long-press på en
  rad kopierar texten (med toast "Copied").

### 2.8 Skärminventering

| Skärm / läge | Innehåll | Prioritet |
|---|---|---|
| **Landing** | Enbart inloggningssidan (ändrat 2027-01-02): spelets namn och en panel med två flikar, Log in och Create an account. Inget spelutdrag, ingen slogan, ingen bild och inga val av tema eller textstorlek; de finns i spelets Settings. Privacy-länk underst. | MVP |
| **Login** | Namn + lösenord, "Remember me" (30 d) / session (12 h), glömt lösenord-hänvisning (inget självbetjäningsflöde i MVP — admin kan återställa med CLI), felmeddelanden, rate-limit-hint | MVP |
| **Register** | Namn, lösenord, upprepa, kravlista (3–20 tecken, alfanumeriskt; lösenord 8–128), reglerlänk, "Already have an account?" | MVP |
| **First-run welcome** | Kort välkomstkort överst i transcriptet med serverns egen välkomsttext (`Newcomer`, `help start`) och de tre första sakerna att prova; klienten skriver ingen egen berättartext; visas en gång (serverflagga `welcomed` finns redan via `Newcomer`) | MVP |
| **Play** | Transcript, composer, utgångsskyltar, toppbar, status (mobil: via sheet) | MVP |
| **Character** | Namn, titel, HP, nivå/XP, tid spelad, utrustning, förmågor (spells), AFK/paus | MVP |
| **Inventory** | Ryggsäck med stackar, antal, använd/äta/drick/utrusta/släpp via åtgärdsmeny; "look" på föremål | MVP |
| **Room / People** | Personer i rummet (NPC/spelare), pose/AFK, klick öppnar personkort med "Look", "Talk", "Give"; utgångar | MVP |
| **Map** | SVG-baserad karta byggd från `RoomMap` + besökta rum; nuvarande rum markerat med statisk ring; utgångar klickbara; list-fallback för skärmläsare | MVP (nuvarande rum och grannar) / Fas 3 (besökta rum, full karta) |
| **Composer palette** | Autocomplete på kommandon, lokala kommandon, spelarnamn i rummet, föremål, riktningar; tangentbord: ↑/↓, Tab, Enter | MVP |
| **Combat** | Stridsbanderoll med HP-stapel för motståndare och spelare, runda, "flee"-knapp; uppdateras från state | MVP (enkel) / Fas 3 (polish) |
| **Social** | Who, vänner, grupp (skapa/bjud in/lämna), brev (lista/läs/skriv/svara), rykte | Fas 3 |
| **Journal** | Uppdragslista från `quest`-data när servern skickar sådan; tills dess är skärmen dold (ingen platshållartext) | Fas 3 (förberedelse i MVP) |
| **Settings** | Tema (3), teckenstorlek, animering, tidsstämplar, kompakt läge, språk (en/sv), "Sign out" | MVP (grund) / Fas 3 (full) |
| **Wizard workspace** | Filutforskare, redigerare (CodeMirror 6), spara med konfliktkontroll, kompileringsfel, reload | Fas 4 |
| **Reconnect/offline** | Banner, "Retry now", endast senaste osparade input, sessionsutgång | MVP |
| **Share postcard** | Genererar bild av rum + utdrag + karaktärsnamn; ladda ned/kopiera; ingen privat information; opt-in | Fas 4 |
| **404 / error** | Enkel sida: "Page not found." och länken "Go to the game" | MVP |

### 2.9 Delningsfunktion (postkort)

Fas 4, men designas redan nu:

- Knapp i toppmenyn: "Share this moment" (endast när spelaren står i ett rum).
- En modal visar ett förhandsvisat postkort: rumnamn i Bricolage Grotesque, den korta
  beskrivningen (max 180 tecken), spelarens namn och titel, ett litet poststämpelmotiv,
  tidsstämpel och "Millbrook · JitRealm".
- Renderas på `<canvas>` i klienten (samma typsnitt som appen, laddas via `document.fonts`),
  exporteras som PNG 1200×630 (Open Graph-bild) eller 1080×1350 (story). Inget skickas
  till servern; inga hemliga data; spelaren kan välja "Hide my name".
- En statisk OG-bild för landningssidan (`og-image.png`) skapas som ett byggsteg/SVG och
  visar rumsstämpeln, inte en AI-genererad illustration.

### 2.10 Tillgänglighet (WCAG 2.2 AA)

- **Semantik:** `<header>`, `<nav>`, `<main>`, `<aside>`, `<form>`, korrekta rubriker och
  `aria-label` på ikonknappar. Transcriptet är en `role="log"` med `aria-live="polite"`;
  stridsrader och fel använder `aria-live="assertive"` (begränsat).
- **Fokus:** synlig fokusring i `--focus` (2 px, 2 px offset) på allt interaktivt; fokus
  fångas i modaler/sheets och återlämnas vid stängning; "skip to input"-länk.
- **Tangentbord:** alla funktioner nåbara; genvägar: `/` fokusera composer, `?` hjälp,
  `g` gå till karta (när inte i input), `Esc` stäng sheet, `Ctrl/Cmd+K` kommandopalett.
- **Skärmläsare:** nya transcript-rader annonseras i grupper om högst 1 per 500 ms så
  skärmläsaren inte avbryts; rumstillstånd (utgångar/personer) annonseras på begäran via
  knapp; kartan har en textuell lista.
- **Kontrast och färg:** aldrig färg som enda signal — HP har siffror, strid har text,
  länkar är understrukna vid hover/focus; tema High contrast testas.
- **Rörelse:** `prefers-reduced-motion`; inga automatiska karuseller/blink.
- **Textstorlek:** stödjer webbläsarens zoom upp till 200 % utan att layouten bryts;
  `rem`-baserad typografi; composer-ikonen göms inte vid zoom.
- **Inmatning:** autocomplete fungerar med tangentbord och skärmläsare (`combobox`-mönster
  med `aria-activedescendant`); fel kopplas med `aria-describedby`.
- **Tid:** inga tidsbegränsade uppgifter i UI; återanslutningsbanner har ingen nedräkning.
- **Test:** axe-playwright i CI + manuell genomgång med NVDA (Windows) och VoiceOver (iOS)
  före release; checklista i `web/docs/accessibility-checklist.md`.

### 2.11 Språk och internationalisering

- UI-språk i MVP: **engelska** (spelets text och kommandon är engelska). Arkitekturen
  förbereder svenska: all copy i `en.ts`, datum/tal via `Intl`, inga hårdkodade strängar i
  komponenter.
- `html lang="en"` (senare dynamiskt `sv`); `lang`-attribut på speltext om annat språk.
- Spelet självt har redan svenska tecken i namn/texter; typsnitt och layout testas med
  åäö och långa ord.

### 2.12 Inga AI-tells

Klienten ska se ut som någon byggde den för JitRealm, inte som en mall. Generiska
AI-designer känns igen på ett fåtal återkommande drag; inget av dem är tillåtet här.
Varje designbeslut ska kunna svara på frågan "varför just Millbrook och JitRealm?".

**Förbjudna visuella mönster**

- Varm crème/off-white (`#F4F1EA` och liknande) med högkontrastserif och terrakotta som
  accent; nästan-svart med en enda neonaccent (acid green eller vermilion); broadsheet
  med hårstreck, noll radie och täta spalter. Dessa tre är standardutseendet för
  AI-genererad design och används inte.
- Lila/indigo/blå gradienter, gradienttext, glasmorfism/`backdrop-filter`, glöd eller
  neon, kraftiga skuggor, stora rundade kort och 999 px-pilljor överallt.
- Hero med badge ("Now in beta"), tre-kortsfunktionsrutnät, påhittade siffror,
  testimonials eller logotyper, "coming soon" och räknare.
- Dekorativa illustrationer av typen lyktor, svävande öar, stjärnhimlar eller generiska
  gradients; AI-genererad konst; stockfoton; papperskorn/brus och ornamentala avdelare.
- Scroll-reveal, parallax, loopande animationer, pulsande kartnoder och auto-typing.
- Emoji som ikoner, blandade ikonstilar eller ikoner i färg.
- Mood-ord som komponentnamn eller token: "Ember", "Parchment", "Ink & Ember" och
  liknande. Använd funktionella namn: `RoomPostmark`, `Transcript`, `ExitList`,
  `--accent`.

**Undantag, 2026-12-26 (beslut D1 i [plan_graphical_client_2026-12-23.md](plan_graphical_client_2026-12-23.md)):**
klienten har ett mörkblått tema (`darkblue`) efter mockupen, och det är förvalt. Det får ha mörkblå
ytor med en guldfärgad accent. Övriga regler i avsnittet gäller även det temat: inga gradienter,
ingen glöd eller skugga i gränssnittet, inga pillformer, samma tre typsnitt. Daylight, dusk,
contrast och valet att följa enheten finns kvar, och ett tema som redan är valt ändras inte.

**Undantag, 2026-12-26 (beslut G0.8 i samma plan):** AI-ritad grafik är tillåten i spelet, det vill säga
spelscenen och föremålens bilder. Ljus och glöd inne i scenen hör till spelets grafik. Förbuden gäller
fortfarande gränssnittets utsmyckning.

**Förbjudna typsnitt:** Inter, Space Grotesk, Fraunces, Playfair Display och JetBrains
Mono får inte användas i klienten. Endast Bricolage Grotesque, Public Sans och
IBM Plex Mono används (2.3).

**Copy-regler**

Reglerna gäller `en.ts`, `sv.ts` och all UI-text, inklusive `aria-label`, felmeddelanden,
toasts och tomma tillstånd.

- Inga em-streck (`—`) eller tankstreck i UI-strängar, inga utropstecken och ingen ellips
  (`…`) i status- eller felsträngar.
- Inga buzzwords eller floskler: seamless, robust, elevate, unleash, delve, embark,
  magical, journey, realm, cutting-edge, game-changing, revolutionary, effortless,
  leverage, empower, "not just", "inte bara", "oops" och "whoops". Säg den konkreta saken.
- Ingen "inte bara X, utan Y"-konstruktion, ingen rytmisk tre-punktslista utan verkligt
  innehåll, ingen defensiv hedging och ingen sammanfattande slutkläm.
- Etiketter och rubriker är sakliga: "Inventory", "Log in", "Retry now". Inga
  frågerubriker och ingen -ing-hysteri.
- Fel säger vad som hände och vad användaren kan göra: "Connection lost. Reconnecting."
  Inte "The road fades...". UI-kromet ber inte om ursäkt och personifieras inte.
- Ett ord per handling genom hela flödet, samma term för samma sak, sentence case och
  aktiv form.
- Spelets text från servern får ha sin egen röst. Klientens krom ska inte försöka tävla
  med den.
- Läs högt: låter det som en människa som kan spelet? Om en rad skulle kunna stå på vilken
  cozy-spel-landningssida som helst ska den skrivas om eller strykas.

**Landningssidan**

Landningssidan är inte en marketing-sida. Den visar ett riktigt utdrag ur spelet och
inloggnings-/registreringsformuläret. Inga påhittade citat, siffror, logotyper eller
"features"-sektioner.

**Mekaniska grindar**

- `web/scripts/design-lint.mjs` (körs i CI och med `npm run design:lint`) skannar
  `src/**/*.{svelte,ts,css}` och `en.ts`/`sv.ts` efter:
  - förbjudna typsnitt och Fontsource-paket;
  - mood-token (`ember`, `parchment`, `ink-ember`) och råa hex-färger utanför tokens;
  - `gradient`, `backdrop-filter`, `border-radius: 999px` (utom tillåtna statusdetaljer);
  - förbjudna ord, em-streck, ellips och utropstecken i UI-strängar (produktnamnen
    `JitRealm` och `Millbrook` är undantagna, annars slår `realm` på namnet);
  - emoji i UI-strängar och mallar.
  Linten stoppar bygget vid träff.
- Stylelint tillåter inga råa färgvärden i komponenter; endast `var(--...)`.
- Byggcheck: endast de tre tillåtna Fontsource-paketen; inga externa URL:er i CSS/HTML
  (utöver samma-origin API/WS).
- `web/docs/design-review.md` innehåller checklistan ovan och fylls i vid granskning.
  En människa (projektägaren) signerar desktop och mobil i Daylight och Dusk före Fas 2
  är klar och före release. Automatiska tester kan inte avgöra om designen känns
  mallbaserad.
- **Tre frågor på varje skärm:** (1) Skulle skärmen kunna tillhöra vilken generisk
  AI-genererad spelwebbplats som helst? (2) Använder den ett standard-AI-typsnitt, en
  AI-palett eller en återkommande layout? (3) Säger texten något som bara kan sägas om
  JitRealm och Millbrook? Om 1 eller 2 är ja, eller 3 är nej, gör om.
- Varje ny komponent visas i `/design`-galleriet. Ingen komponent släpps in utan att
  vara listad där.

**Det som inte är en AI-tell:** enkelhet, tom yta, få typsnittsstorlekar, en enda
accentfärg, korta texter, synlig fokus och fungerande tangentbord. Det är kvalitet.

---

## 3. Arkitektur

### 3.1 Överblick

```
┌──────────────────────────────────────────────────────────────────────────┐
│  Browser (SvelteKit SPA, samma origin)                                   │
│  ├─ Statiska filer (HTML/CSS/JS/typsnitt)                                │
│  ├─ HTTP /api/auth/*, /api/commands, /api/wizard/* (wizard, Fas 4)       │
│  └─ WebSocket /ws  (JSON: auth, input, output, state, notice, ping)     │
└───────────────────────────────┬──────────────────────────────────────────┘
                                │ HTTPS / WSS via reverse proxy (Caddy/nginx)
┌───────────────────────────────▼──────────────────────────────────────────┐
│  JitRealm-processen (.NET 11)                                            │
│  Kestrel (in-process, samma DI-värld som GameServer)                     │
│    ├─ WebGateway: tar emot HTTP/WS, sessionscookie, /ws-upgrade          │
│    ├─ WebAuthEndpoints: login/register/logout/session                    │
│    ├─ WebSessionStore: slumpade tokens, hashade, HttpOnly-cookie         │
│    ├─ WebConnection: en WS-anslutning: inputkö, outputkanal, ping        │
│    └─ WebStateBuilder: bygger state från WorldState/RoomView/IPlayer     │
│                                                                          │
│  GameServer (befintlig, utökad med web)                                   │
│    ├─ RunAsync-loopen: tar emot pending web-logins, applicerar dem i     │
│    │  spelloopen, publicerar state (throttlat)                           │
│    ├─ WebSession : ISession  ── samma sessionshantering som telnet/SSH   │
│    ├─ PlayerAuthenticator / PlayerAccountService / BanManager (återbruk) │
│    └─ WorldState / RoomView / IPlayer / RoomMap / CommandRegistry        │
└──────────────────────────────┬───────────────────────────────────────────┘
                               │
                    Befintlig telnet + SSH (oförändrade)
```

Allt körs i **samma process**. Det finns ingen separat Node-server, ingen databas för
sessioner och ingen andra kopia av spelreglerna. Kestrel används som värd för både
statiska filer och API/WebSocket; `FrameworkReference Include="Microsoft.AspNetCore.App"`
läggs i `JitRealm.csproj` (paketet följer med .NET 11, ingen NuGet-version att underhålla).

### 3.2 Arkitekturbeslut (ADR-sammanfattning)

| ID | Beslut | Varför | Alternativ som valdes bort |
|---|---|---|---|
| A1 | **Samma process, Kestrel** | En källa till sanning; delar `WorldState`, `SessionManager`, `PlayerAuthenticator`; enklare driftsättning och felsökning; spelloopen är redan en enda tråd. | Separat Node-gateway (dubbel auth, extra process, risk för divergerande regler); `HttpListener` (äldre och svagare än Kestrel). |
| A2 | **JSON over WebSocket + HTTP för auth** | Klienten behöver struktur (rum, personer, HP, karta) för en snygg UI; JSON är lätt att logga och testa; WebSocket ger push utan polling. | Rå telnetsträng över WS (kräver att klienten tolkar allt själv, svårt att bygga tillståndspaneler); SSE + POST (mer komplicerat för tvåvägskommunikation). |
| A3 | **`WebSession : ISession`** | `ISession` är redan den abstraktion som `GameServer`, kommandon och `SessionManager` använder. Separerar webbläsarens livscykel från telnet/line-edit/split-screen. | Återanvända `TelnetSession` med en `ISessionTransport` (blands in telnet-IAC, line editor, NAWS och split-screen i webben). |
| A4 | **SvelteKit 3 + Svelte 5 + TypeScript, static adapter** | Statisk SPA som kan serveras av Kestrel; enkel komponentmodell, små bundles, utmärkt för animationer och a11y; samma val som den äldre skissen. | React/Next (tyngre, SSR behövs inte), Blazor (större nedladdning, sämre designflexibilitet), vanilla JS (för mycket eget ramverk). |
| A5 | **DOM-baserad ANSI-renderare, inte xterm.js** | Speltexten är en ström av rader och SGR-färger — inte ett fullskärms-TUI (webbsessionen slår inte på split-screen/line-edit). DOM ger textval, skärmläsare, typsnitt, teman och mobilanpassning. | xterm.js (canvas/terminalkänsla, svårt att göra snyggt och tillgängligt på mobil), Monaco (för tungt; CodeMirror 6 räcker för wizard). |
| A6 | **Session i HttpOnly-cookie, serverlagrad token** | Skyddar mot XSS-stöld av token; samma-origin; ingen JWT-nyckel att rotera; kan återkallas vid logout. | Token i `localStorage` (XSS-känsligt); JWT i cookie (återkallelse kräver blacklist ändå). |
| A7 | **Servern skickar tillståndsbilder (state snapshots)** | Klienten får rum, personer, utgångar, HP, inventory och karta i ett väldefinierat format; `RoomView` är redan enda stället som beräknar rummets utseende (inkl. dolda utgångar). | Klienten parsar terminaltexten (bräckligt, duplicerar regler, risk att dolda utgångar läcker). |
| A8 | **Self-hostade typsnitt och ikoner, inga CDN** | Integritet, CSP utan externa tillåtar, fungerar offline/PWA, inga tredjepartsanrop. | Google Fonts/CDN (CSP-luckor, beroende av tredje part). |
| A9 | **Endast världsmutationer på spelloopen** | Samma regel som resten av drivrutinen: world state rörs bara av looptråden; HTTP/WS-trådar läser/skriver bara köer och sessionsobjekt. | Låsa `WorldState` från HTTP-trådar (risk för datakapplöpning/deadlocks med spelloopen). |
| A10 | **Bounded köer och tydlig backpressure** | En klient som slutar läsa får inte växa minnet obegränsat; långsamma klienter stängs med tydlig orsak. | Obegränsade `Channel`/`ConcurrentQueue` (minnesläcka), fire-and-forget-skrivningar (redan en känd svaghet i telnet). |

### 3.3 Tråd- och körningsmodell

JitRealm kör spelloopen på en dedikerad tråd (`GameLoopContext`/`GameLoop.ForceLoopThread`).
Webben får **inte** bryta det:

- **Kestrel-trådar (HTTP):**
  - Läser `WebSessionStore` (trådsäker `ConcurrentDictionary`), validerar cookies och
    `Origin`, skapar/avslutar sessioner.
  - `POST /api/auth/login|register` anropar `PlayerAuthenticator`/`PlayerAccountService`
    (befintliga, trådsäkra efter granskning — verifieras med parallelltest i Fas 1).
    Lösenordshashning (PBKDF2 600 000 iterationer) är CPU-tung och ska inte blockera
    spelloopen; den får köras på HTTP-tråden/trådpoolen.
  - Lägger ett `WebLoginRequest` i en bounded kö när autentiseringen lyckats.
  - `GET` för statiska filer och `/api/commands` läser bara konfiguration/registry
    (read-only).
- **Spelloopen (en tråd):**
  - Tömmer login-kön: skapar `WebSession`, anropar `CompleteLoginAsync`/`SetupPlayerInWorldAsync`
    (samma kod som telnet, refaktorerad till `ISession`), registrerar i `SessionManager`.
  - Läser inkommande spelarkommandon från webbens inputköer och kör dem via befintliga
    `Commands`-flödet.
  - Bygger och skickar state-snapshots (endast när något ändrats, throttlat) och output
    från kommandon.
- **WebConnection (per anslutning):**
  - En receive-loop läser WS-frames, validerar JSON och storlek, lägger input i en
    bounded kö (max 20 rader; äldre rader kastas eller anslutningen stängs vid flood).
  - En send-loop tömmer en bounded outputkanal (t.ex. 512 meddelanden eller 1 MB) till
    WS. Är kön full stängs anslutningen med kod 1013 ("try again later") och loggas;
    inget växer obegränsat.
  - Ping/pong var 25:e sekund; uteblivet pong i 60 s → stäng (dead connection).
  - `WebSession.WriteLineAsync` och `WriteAsync` skriver **inte** direkt till socketen;
    de lägger ett outputmeddelande i kön och returnerar snabbt (så spelloopen aldrig
    blockerar på en långsam klient).
- **Allt som ändrar `WorldState` sker i spelloopen.** `WebStateBuilder` anropas endast där.

### 3.4 Återanvändning av befintlig kod

| Befintlig komponent | Används till | Viktigt |
|---|---|---|
| `ISession` | `WebSession` implementerar gränssnittet | Kommandon och `GameServer` fungerar oförändrat där de redan använder `ISession`. |
| `SessionManager` | Samma register för alla sessioner | `GetByPlayerName` m.m. fungerar även för webb. |
| `PlayerAuthenticator` | All autentisering, throttling, bans, registreringsgräns | "The one place that decides whether a name and password may log in, for every way of connecting." Webben får inte ha en egen auth-väg. |
| `PlayerAccountService` | Kontoläsning/skrivning, PBKDF2, atomiska filer | Använd `ValidateNewPlayerName`/`ValidatePassword`; ändringar via `UpdateAsync`. |
| `RoomView.Of` | Rumets namn, beskrivning, sky, synliga utgångar, personer | Enda stället som beräknar rummet; dolda utgångar filtreras redan. |
| `IPlayer` / `IHasInventory` / `IHasEquipment` | Spelarens HP, nivå, XP, utrustning, ryggsäck | Undvik att casta till `PlayerBase` i drivrutinen (samma regel som idag). |
| `WorldState.MapFor(roomId)` / `RoomMap` | Karta över besökta rum | Läs endast; inga hemliga utgångar visas. |
| `CommandRegistry` / `CommandFactory` | `/api/commands` och kommandopalett | Inkludera `IsWizardOnly`-flaggan; filtrera bort wizardkommandon för icke-wizards. |
| `WizardFilesystem.ResolvePath(sessionId, path, worldRoot)` / `ToFilesystemPath` | Wizardens fil-API (Fas 4) | Redan path-traversal-skyddad; behåll `worldRoot`-kontrollen och lägg till tilläggs-/storlekskontroll. Metoden tar sessionens id för arbetskatalogen: webben skickar alltid absoluta sökvägar och ett eget id per webbsession. |
| `AtomicFile.WriteTextAsync` | Spara wizardfiler | Samma atomiska mönster som konton/save. |
| `Log.For(...)` | Loggning | Ny category `"Web"`; logga aldrig lösenord eller hela tokens. |
| `DriverSettings` / befintlig validering | Ny `WebSettings` | Samma stil: properties med defaults, validering i `Validate()`/`Program.cs`. |
| `DataPath.Resolve` | Hitta `web/`-bygget | Fungerar både i repo och publicerad app. |

### 3.5 Nya och ändrade filer

| Fil | Typ | Ansvar |
|---|---|---|
| `Mud/Configuration/WebSettings.cs` | Ny | `Enabled`, `Port` (default 8080), `BindAddress` (default `127.0.0.1`), `MaxConnections` (100), `LoginTimeoutSeconds` (30), `SessionHours` (12), `RememberMeDays` (30), `BehindProxy` (false), `TrustedProxies` (tom), `CertificatePath`/`CertificatePassword` (tomma, valfri direkt-TLS), `AllowedOrigins` (tom = samma origin), `StaticPath` (`web/build`), `Debug` (false). |
| `Mud/Network/Web/WebGateway.cs` | Ny | Bygger och startar Kestrel (`WebApplication`/`IHost`), mappar statiska filer, `/api/*`, `/ws`; hanterar start/stopp, connection cap, `Origin`-kontroll, security headers. |
| `Mud/Network/Web/WebAuthEndpoints.cs` | Ny | `POST /api/auth/login`, `/register`, `/logout`; `GET /api/session`; JSON-fel med stabila koder; sätter/läser cookie; anropar `PlayerAuthenticator`. |
| `Mud/Network/Web/WebSessionStore.cs` | Ny | Slumpmässiga 32-byte tokens (base64url), lagrar SHA-256 av token → `WebSessionAuth` (spelarnamn, skapad, utgår, remember-me, wizard-flagga läses från konto vid login), `TryTake/Validate/Revoke`, städning av utgångna. |
| `Mud/Network/Web/WebConnection.cs` | Ny | WebSocket-livscykel: receive-loop, JSON-validering, inputkö, send-loop med bounded kanal, ping/pong, close-koder, statistik. |
| `Mud/Network/Web/WebSession.cs` | Ny | `ISession`-implementation: output via `WebConnection`, `ReadLineAsync` från inputkö, `ReadCharAsync` returnerar null, `IsConnected`, `SupportsAnsi=true`, `SupportsSplitScreen=false`, `TerminalUI=null`, `HideInput` no-op (klienten döljer lokalt), `CloseAsync`. |
| `Mud/Network/Web/WebProtocol.cs` | Ny | DTO:er för klient→server (`input`, `resize`, `ping`) och server→klient (`auth`, `output`, `state`, `notice`, `error`, `pong`, `close`), `ProtocolVersion = 1`, JSON-konventioner (camelCase, ignorera okända fält, maxlängder). |
| `Mud/Network/Web/WebStateBuilder.cs` | Ny | Bygger `WebState` från `WorldState`, `WebSession` och spelaren: rum via `RoomView.Of`, utgångar, personer, HP/XP, inventory/utrustning, strid, tid/väder, socialt (valfritt), karta (valfritt), features. |
| `Mud/Network/Web/WebStatePublisher.cs` | Ny | Jämför senaste skickade snapshot (hash/revision) per webbsession och skickar throttlat (max ~4/s) eller vid viktiga händelser; hoppar över om inga webbsessioner. |
| `Mud/Network/Web/WebCommandCatalog.cs` | Ny | Bygger `/api/commands` från `CommandRegistry` (name, aliases, usage, description, category, wizardOnly) + lokala kommandon cachade per rum. |
| `Mud/Network/Web/WebWizardEndpoints.cs` | Ny (Fas 4) | Lista/läsa/skriva filer under `World/`, versionshash, atomisk skrivning, kompileringsresultat; wizard-only. |
| `Mud/Network/Web/AuthHashGate.cs` | Ny | Global samtidighetsgräns för lösenordshashning (se 6.2). |
| `Mud/Network/Web/WebHeaders.cs` | Ny | CSP, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy`, `X-Frame-Options`/`frame-ancestors`, HSTS (när TLS-terminering görs av proxy eller Kestrel). |
| `Mud/Network/GameServer.cs` | Ändrad | `_web`-fält; `RunAsync` accepterar även `Web.Enabled`; startar/stoppar `WebGateway`; tömmer web-loginkö; publicerar state varje tick; stänger webbsessioner vid shutdown. |
| `Mud/Network/GameServer.Login.cs` | Ändrad | `CompleteLoginAsync(ISession, string)`; ny `OnWebLogin(WebLoginRequest)`; dela registreringslogik (`HandleCreatePlayerAsync`/`CreateAccountAsync`) med webben; `CloseUnlessLoggedInAsync` för web (login-timeout). |
| `Mud/Network/GameServer.Players.cs` | Ändrad | `SetupPlayerInWorldAsync(ISession, PlayerAccountData)`; hoppa över split-screen/line-edit/`RenderInputLineAsync` för `WebSession` (eller via capability); skicka första state + välkomst. |
| `Mud/Network/ISession.cs` | Ändrad (minimalt) | Lägg till `bool SupportsInteractiveEditor => true;` (default true; `WebSession` false) eller hantera i `TextEditor`/`EditCommand` med `session is WebSession`. Föreslår interface-default. |
| `Program.cs` | Ändrad | `Web`-sektion, CLI `--web`/`--web-port`, bind/validera `WebSettings`, skicka till `GameServer`. |
| `appsettings.json` | Ändrad | Ny `Web`-sektion med defaults (Enabled false). |
| `JitRealm.csproj` | Ändrad | `FrameworkReference Microsoft.AspNetCore.App`; kopiera `web/build` till output/publish. |
| `JitRealm.Tests/Web*Tests.cs` | Ny | Se avsnitt 8. |

### 3.6 HTTP-ytor (sammanfattning)

| Metod | Väg | Auth | Syfte |
|---|---|---|---|
| `POST` | `/api/auth/register` | nej (rate-limited) | Skapa konto + logga in (cookie). Kropp: `{name, password}`. |
| `POST` | `/api/auth/login` | nej (rate-limited) | Logga in (cookie). Kropp: `{name, password, rememberMe}`. |
| `POST` | `/api/auth/logout` | cookie | Återkalla session, rensa cookie. |
| `GET` | `/api/session` | cookie | `{authenticated, name, isWizard}` för startsidan/återupptagning. |
| `GET` | `/api/commands` | cookie | Kommandokatalog för autocomplete/palett. |
| `GET` | `/api/health` | nej | `{status:"ok", version}` (inga hemligheter). |
| `GET` | `/api/wizard/files?path=` | wizard | Lista/stat (Fas 4). |
| `GET` | `/api/wizard/file?path=` | wizard | Läs fil + hash (Fas 4). |
| `PUT` | `/api/wizard/file` | wizard | Spara `{path, content, baseHash}`; 409 vid konflikt (Fas 4). |
| `POST` | `/api/wizard/reload` | wizard | Tvinga omkompilering (Fas 4). |
| `GET` | `/ws` | cookie | WebSocket-uppgradering; samma-origin. |

### 3.7 Driftsättning

- **Utveckling:** `dotnet run -- --server --web` (läser `Web.Port`, default 8080) och
  `npm run dev` i `web/` med Vite-proxy till `http://localhost:8080` för `/api` och `/ws`.
- **Produktion:** `dotnet publish` bygger och kopierar `web/build`; JitRealm serverar allt.
  Rekommenderad arkitektur bakom en reverse proxy (Caddy eller nginx) som terminerar TLS
  och sätter `X-Forwarded-For`/`X-Forwarded-Proto`. `Web.BehindProxy=true` gör att
  `RemoteAddress` och cookie/secure-logik använder `X-Forwarded-*` **endast** från
  konfigurerade betrodda proxyservrar (lista `Web.TrustedProxies`), aldrig från klienten.
- **Direkt TLS i Kestrel:** valfritt `Web.CertificatePath`/`CertificatePassword` (via
  miljövariabler/hemligheter); annars proxy. Inga certifikat i git.
- **Bindning:** default `127.0.0.1`; `Web.BindAddress: "any"` kräver uttrycklig
  konfiguration och loggar en varning (samma mönster som telnet/SSH).
- **Container/backup:** webbuilden är statiska filer; sessionslagret är i minnet och
  töms vid omstart (spelarna får logga in igen; deras speldata sparas som vanligt i
  `players/` och `save/`). Ingen separat databas.
- **Cache:** fingerprints på alla assets (Vite), `Cache-Control: immutable` för
  fingerprintade filer, `no-store` för `index.html` och API-svar.
- **Health:** `/api/health` för lastbalanserare/uptime-monitor; `/api/metrics` (endast
  loopback/localhost eller wizard) om vi vill exponera `UsageReport`-läsning.

---

## 4. Backend — detaljerad design

### 4.1 Konfiguration och kommandoraden

Ny sektion i `appsettings.json`:

```json
"Web": {
  "Enabled": false,
  "Port": 8080,
  "BindAddress": "127.0.0.1",
  "MaxConnections": 100,
  "LoginTimeoutSeconds": 30,
  "SessionHours": 12,
  "RememberMeDays": 30,
  "BehindProxy": false,
  "TrustedProxies": [],
  "CertificatePath": "",
  "CertificatePassword": "",
  "StaticPath": "web/build",
  "AllowedOrigins": [],
  "Debug": false
}
```

| Inställning | Standard | Regel |
|---|---|---|
| `Enabled` | `false` | Måste vara `true` för att starta Kestrel. |
| `Port` | `8080` | 1–65535; fel vid start om upptagen/ogiltig. |
| `BindAddress` | `127.0.0.1` | `any`/`*` tillåts men loggar varning; rekommendera proxy. |
| `MaxConnections` | `100` | Räknar **oautentiserade + autentiserade** WS-anslutningar; `0` = obegränsat (logga varning). |
| `LoginTimeoutSeconds` | `30` | Tid från WS-öppning till lyckad auth; därefter stängs anslutningen. |
| `SessionHours` | `12` | Livstid för vanlig sessionscookie. |
| `RememberMeDays` | `30` | Livstid om "Remember me" valts (cookie + serverpost). |
| `BehindProxy` | `false` | Endast med `TrustedProxies`; annars ignoreras `X-Forwarded-*`. |
| `StaticPath` | `web/build` | Relativ till appens arbetskatalog; `DataPath.Resolve`-mönster. |
| `TrustedProxies` | tom | Adresser som får sätta `X-Forwarded-*` (krävs när `BehindProxy=true`). |
| `CertificatePath` / `CertificatePassword` | tomma | Direkt TLS i Kestrel. Lösenordet kommer från miljövariabel eller hemlighet, aldrig från en incheckad fil. |
| `Debug` | `false` | Endast utveckling; se 4.8. |

CLI: `--web` slår på webben (samma stil som `--server`), `--web-port <n>` överstyr porten.
Om `--server` saknas men `--web` finns ska servern starta i serverläge med webben (och
eventuellt telnet beroende på `Server.TelnetEnabled`). `GameServer.RunAsync`-kontrollen
utökas: minst en av telnet, SSH eller web måste vara aktiverad, annars samma tydliga fel.

### 4.2 Autentisering och sessionsflöde

**Principer:**

- Webben har **ingen egen auth**. `PlayerAuthenticator` är fortfarande enda stället som
  avgör om namn/lösenord får logga in (throttling per IP, kontolåsning, ban).
- `PlayerAccountService.ValidateNewPlayerName(name, ReservedNames)` och `ValidatePassword`
  används för registrering. Lösenord skickas endast över HTTPS och loggas aldrig.
- Kontots `IsWizard` läses från kontofilen vid login och sätts på sessionen; klienten
  kan aldrig begära wizard via JSON.

**Flöde — registrering och inloggning:**

```
Browser                         Kestrel/WebAuth                PlayerAuthenticator / spelloop
   │ POST /api/auth/register {name,password}                                │
   ├──────────────────────────────►│                                      │
   │                               │ IsRegistrationBlocked(remote)        │
   │                               │ ValidateNewPlayerName + password     │
   │                               │ skapa konto (atomiskt, UpdateAsync)  │
   │                               │ RecordRegistration(remote)           │
   │                               │ skapa token (32 B slump) + cookie    │
   │◄── 201 {name} + Set-Cookie ───┤                                      │
   │ GET /ws (cookie)              │                                      │
   ├──────────────────────────────►│ validera cookie + Origin             │
   │                               │ köa WebLoginRequest ────────────────►│ CompleteLoginAsync(ISession)
   │◄── WS 101 + {"type":"auth"} ──┤                                      │ SetupPlayerInWorldAsync
   │◄── {"type":"output", ...} ────┤◄─────────────────────────────────────┤ state + välkomst
   │ {"type":"input","text":"look"}                                       │
   ├──────────────────────────────►│ inputkö ────────────────────────────►│ kommando i spelloopen
   │◄── output/state ──────────────┤◄─────────────────────────────────────┤ svar + ny state
```

**Login-svar (HTTP):**

| Status | Kropp | När |
|---|---|---|
| `200` | `{ "name": "Mats", "isWizard": false }` + `Set-Cookie` | Lyckad inloggning. |
| `400` | `{ "error": "invalid_request" }` | Saknade/ogiltiga fält, för långa strängar. |
| `401` | `{ "error": "invalid_credentials" }` | Fel namn/lösenord (samma svar för okänt namn och fel lösenord). |
| `403` | `{ "error": "banned" }` | Bannad (efter giltiga credentials; samma princip som telnet). |
| `429` | `{ "error": "throttled", "retryAfterSeconds": n }` | `PlayerAuthenticator` säger Throttled; `Retry-After`-header. |
| `503` | `{ "error": "unavailable" }` | Spelloopen svarar inte / kö full (sällsynt). |

**Registrering (HTTP):** `201 {name}` + `Set-Cookie` vid lyckat konto; `400 invalid_name` eller
`invalid_password` med `reason` från `ValidateNewPlayerName`/`ValidatePassword` (det reserverade
namnet `new` ger också `invalid_name`); `409 name_taken`; `429 registration_blocked` med
`Retry-After` när IP-gränsen (3 per timme) är nådd; `503 unavailable`.

**Cookie:**

- Namn: `__Host-jitrealm` (kräver `Secure`, `Path=/`, ingen `Domain`) i produktion;
  i lokal HTTP-utveckling `__Host-` utan Secure kan inte användas — använd då
  `jitrealmsid` + `Secure=false` endast när `Web.BehindProxy=false` och bind är loopback.
- Attribut: `HttpOnly; SameSite=Lax; Path=/; Max-Age=...` (+ `Secure`).
- Token: 32 slumpade bytes (`RandomNumberGenerator`), base64url; **endast SHA-256-hashen**
  lagras i `WebSessionStore` som nyckel. Cookie-värdet är klartoken.
- `WebSessionStore` rensar utgångna poster var 5:e minut och vid logout. Max antal
  sessioner per konto (t.ex. 5) för att förhindra token-spam; äldsta vräks.
- Vid serveromstart töms sessionslagret (klienten får 401 och visar login). Spelarens
  världsobjekt sparas/laddas som idag; inget nytt persistent sessionslager i MVP.

**CSRF/Origin/CORS:**

- Cookie är `SameSite=Lax`; alla muterande endpoints kräver `Content-Type: application/json`
  och kontrollerar `Origin`/`Referer` mot samma origin (eller `AllowedOrigins`).
- WebSocket-uppgradering kräver giltig cookie och `Origin` = samma origin (annars 403).
- Ingen `Access-Control-Allow-Origin: *`. CORS är avstängt (samma origin).
- Logout är POST (inte GET) för att undvika CSRF via länk.

**Registrering:** Samma gräns som SSH: `PlayerAuthenticator.IsRegistrationBlocked(remote)`
3 konton per timme per IP, `RecordRegistration` efter lyckat skapande. Den befintliga
logiken i `GameServer` som skapar konto + registrerar bör brytas ut till en delad metod
(t.ex. `PlayerRegistrationService` eller `PlayerAccountService.CreateAccountAsync`) så
telnet, SSH och web använder exakt samma validering och gräns. Webbens `remote` är
klientens IP (via betrodd proxy om konfigurerad).

**WebSocket-auth:** Efter `101 Switching Protocols` skickar servern inget förrän
`WebLoginRequest` körts i spelloopen. Lyckas det skickas `{"type":"auth","playerName":...,
"isWizard":...,"protocol":1,"features":[...]}` följt av första state och output. Misslyckas
det (t.ex. kontot borttaget, redan inloggad, kö full) skickas `{"type":"error",...}` och
anslutningen stängs med kod 4001/4003/1013. Klienten visar felet och länkar till login.

**Dubblettinloggning:** Samma regel som telnet: `_loggedInPlayers.Add(name)` är atomärt och
sker innan awaits i `CompleteLoginAsync`. Är namnet redan inloggat får den nya anslutningen
ett tydligt fel (inte tyst stängning). Den gamla anslutningen kopplas inte ner i MVP:
klienten visar "This account is open in another tab or device." (2.6) och stänger med
kod 4003; "logga ut andra" kan bli en senare inställning.

### 4.3 Protokoll v1 (JSON over WebSocket)

- **Endpoint:** `GET /ws` (samma origin). `Sec-WebSocket-Protocol: jitrealm.v1` är valfritt
  men rekommenderas; servern väljer det om klienten skickar det.
- **Frames:** textframes, JSON, UTF-8. Max **8 KB** per klientmeddelande; större → stäng
  1009. Serverns frames kan vara större men hålls under 64 KB per state (annars dela).
- **Konventioner:** `type` (sträng) avgör form; okända fält ignoreras; alla strängar har
  maxlängder (input 1024 tecken, resize 40–300 × 10–120). Protokollversionen står i `auth`
  (`protocol`); `state` bär `revision`.
- **Klient → server:**

| `type` | Fält | Beskrivning |
|---|---|---|
| `input` | `text` | En kommandorad (utan radbrytning). Tom sträng ignoreras. Max 1024 tecken. |
| `resize` | `width`, `height` | Terminalstorlek i tecken (kolumner × rader) för formatering (min 40×10, max 300×120). Klienten räknar om från fönstrets pixelstorlek och teckenbredd. |
| `ping` | `t` | Klientens ping; servern svarar `pong` med samma `t`. |
| `hello` | `client`, `version` | Valfri telemetri/version; servern kan ignorera. |

- **Server → klient:**

| `type` | Fält | Beskrivning |
|---|---|---|
| `auth` | `protocol`, `playerName`, `isWizard`, `features` | Första meddelande efter lyckad inloggning. `features` är en lista: `"state"`, `"map"`, `"social"`, `"journal"`, `"wizard"`, `"share"`. |
| `output` | `text` | Text från spelet, med SGR/ANSI-färgkoder (inga fullskärms-kontrollsekvenser eftersom webbsessionen inte använder split-screen). Kan innehålla `\n`; klienten renderar radvis. |
| `state` | `revision`, `state` | Auktoritativ tillståndsbild (se 4.4). `revision` ökar monotont per session; klienten ignorerar äldre. |
| `notice` | `level` (`info`\|`success`\|`error`), `text` | Kort UI-avisering (t.ex. "Mail waiting at the post office"). |
| `error` | `code`, `message` | Protokoll-/spelfel (t.ex. `not_authenticated`, `rate_limited`, `too_many_messages`). |
| `pong` | `t` | Svar på ping. |
| `close` | `code`, `reason` | Info före stängning (klienten visar orsaken). |

**Exempel:**

```json
{ "type": "input", "text": "go north" }
{ "type": "resize", "width": 60, "height": 30 }
```

```json
{ "type": "auth", "protocol": 1, "playerName": "Mats", "isWizard": false,
  "features": ["state", "map", "social", "journal"] }
{ "type": "output", "text": "You walk north into the village square.\r\n" }
{ "type": "state", "revision": 42, "state": { "room": { "name": "Village Square", "exits": [{ "direction": "north", "label": "north" }, { "direction": "south", "label": "south" }] }, "player": { "hp": 42, "maxHp": 60 } } }
```

**Stängningskoder:**

| Kod | Betydelse |
|---|---|
| `1000` | Normal stängning (klienten loggade ut / stängde fliken). |
| `1001` | Servern stänger (shutdown). |
| `1009` | Meddelandet för stort. |
| `1013` | Överbelastad / kö full / för många anslutningar. |
| `4001` | Inte autentiserad / sessionen utgången. |
| `4003` | Förbjuden (t.ex. redan inloggad annanstans, bannad). |
| `4008` | Login-timeout. |

### 4.4 Tillståndsbilden (`state`)

Byggs av `WebStateBuilder` i spelloopen. Fälten är valfria för klienten (progressiv UI),
men servern skickar alltid det som är tillgängligt. Exempel:

```json
{
  "revision": 42,
  "room": {
    "name": "The Sleepy Dragon Inn",
    "description": "Warm light spills across worn oak tables...",
    "sky": "Dusk settles over Millbrook. The air is cool and calm.",
    "exits": [{ "direction": "north", "label": "north" }],
    "present": [
      { "id": "npcs/innkeeper.cs#000001", "kind": "living", "name": "Bertram",
        "properName": true, "pose": null, "away": false, "note": "innkeeper" },
      { "id": "npcs/cat.cs#000001", "kind": "living", "name": "a cat", "properName": false }
    ]
  },
  "player": {
    "name": "Mats", "title": "a traveller", "level": 3, "xp": 420, "xpNext": 600,
    "hp": 42, "maxHp": 60, "afkWay": null, "isWizard": false,
    "inventory": [
      { "id": "Items/rusty_sword.cs#000001", "name": "a rusty sword", "stack": 1,
        "equipped": true, "slot": "right hand", "canUse": false, "canEat": false }
    ],
    "equipment": [{ "slot": "right hand", "name": "a rusty sword" }],
    "coins": "14 copper"
  },
  "combat": { "active": true, "round": 3, "opponent": { "name": "a goblin", "hp": 8, "maxHp": 14 } },
  "social": { "unreadMail": 1, "party": null, "followers": [] },
  "map": {
    "current": "Rooms/village_square.cs",
    "visited": ["Rooms/start.cs", "Rooms/village_square.cs", "Rooms/tavern.cs"],
    "places": [
      { "id": "Rooms/village_square.cs", "name": "Village Square", "x": 2, "y": 1, "visited": true }
    ]
  },
  "features": ["state", "map", "social", "journal"],
  "serverTime": "2026-12-21T08:53:31Z"
}
```

**Byggregler:**

- `room.name`, `description`, `sky`, `exits` och `present` kommer **uteslutande** från
  `RoomView.Of(state, room, viewerId)` — inga egna parsningar, ingen läcka av
  `HiddenExits`. Utgångar är sorterade/visade som i `look`.
- `present` innehåller inte spelaren själv (samma som `RoomView`).
- `player` läses via `IPlayer`/`ITimeDaemon`-vänliga gränssnitt; `coins` formateras med
  `CoinHelper`/befintlig formattering; inga wizardfält exponeras för icke-wizards.
- `combat` fylls endast när spelaren är i strid; annars `null`/utelämnas.
- `map` byggs från `WorldState.MapFor(roomId)` + spelarens besökta rum (persisteras i
  player state; MVP kan börja med nuvarande rum + grannar och utöka i Fas 3). Dolda
  utgångar ritas inte och avslöjas inte av kartan.
- `features` speglar vad servern har påslaget och vad spelaren får se (t.ex. `wizard` endast
  för wizards; `journal` endast när data finns).
- Stora listor (inventory) kan bli långa; servern behöver inte skicka hela inventory varje
  gång om den inte ändrats — `WebStatePublisher` jämför del-hashar per sektion och skickar
  hela snapshot först när något ändrats (eller utelämnar oförändrade sektioner i en
  framtida optimering; för MVP räcker hel snapshot med max 64 KB).

### 4.5 `WebSession` och refaktorering av inloggning

**`WebSession : ISession`:**

- `SupportsAnsi = true`, `SupportsSplitScreen = false`, `TerminalUI = null`,
  `SupportsInteractiveEditor = false`, `TerminalSize` från senaste `resize` (default 80×24).
- `WriteLineAsync(text)`: skickar `output` med `text + "\n"` (normalisera till `\n`; klienten
  visar radbrytning). `WriteAsync(text)`: skickar `output` med `text` oförändrat.
- Båda lägger meddelandet i `WebConnection`-outkanalen (bounded). Är kön stängd/full
  returneras en avbruten Task eller så stängs anslutningen — men spelloopen ska aldrig
  blockera: `WebSession` ska returnera snabbt och markera sessionen som frånkopplad vid
  overflow (implementationsdetalj som testas i backlogtest).
- `ReadLineAsync`: läser från inputkön (max 20 rader) med `TaskCompletionSource`/bounded
  `Channel`; avbryts vid stängning. `ReadCharAsync`: returnerar `null`/avbruten (webbsessionen
  använder inte teckenvisa editorer). `HasPendingInput` reflekterar inputkön.
- `HideInput`: no-op (klienten ansvarar för att dölja lösenordsfältet; servern skickar
  aldrig lösenordet i klartext via output). `CloseAsync`: skickar close-frame (via
  connection), tar bort från `SessionManager`, signalerar avslut.
- `SessionId`: `web-000001` (samma mönster som `ssh-`/`telnet-`).
- `RemoteAddress`: från connection (via betrodd proxy om konfigurerad) för throttling.

**Refaktorering (Fas 1, görs innan webben kopplas på):**

1. Ändra `CompleteLoginAsync(TelnetSession session, string name)` →
   `CompleteLoginAsync(ISession session, string name)` (och `OnClientConnected`/`OnSshLogin`
   anropar den; webbsökvägen anropar samma metod).
2. Ändra `SetupPlayerInWorldAsync(TelnetSession session, PlayerAccountData accountData)` →
   `SetupPlayerInWorldAsync(ISession session, PlayerAccountData accountData)`.
   - Behåll all världslogik (rum, spawns, klon, inventory, sessionens `PlayerId/PlayerName/
     IsWizard`, `Sessions.Add`, välkomst, MOTD, `Newcomer.ShouldWelcome`, rykte, brev).
   - Skydda terminal-specifika delar:
     ```csharp
     if (session is TelnetSession telnet && session.SupportsAnsi)
     {
         await telnet.EnableSplitScreenAsync();
         telnet.EnableLineEditMode();
         await UpdateSessionStatusBarAsync(telnet);
         await RenderInputLineAsync(telnet);
     }
     ```
     (eller `if (session.TerminalUI is not null && session.SupportsSplitScreen)`; se
     befintliga anrop).
   - För `WebSession`: skicka första `state` och välkomsttexter via `WriteLineAsync`;
     klienten visar välkomstkortet (om `Newcomer.ShouldWelcome`), MOTD och "look" i
     transcriptet.
3. `HandleCreatePlayerAsync`: bryt ut kontoskapandet (validera namn/lösenord, skapa konto,
   registrera IP) till en delad metod som både telnet/SSH/web anropar; webben har egna
   HTTP-fel men samma regler och samma `PlayerAuthenticator`-gräns. Undvik att kopiera
   3-försöksloopen; HTTP-login är en begäran per försök och throttlingen räknar per IP.
4. `TextEditor`: om `session.SupportsInteractiveEditor == false`, svara med ett tydligt
   meddelande ("The full-screen editor needs a terminal. Use `ledit` or the web editor
   (wizard).") och returnera; `ledit` fungerar oförändrat. Wizardens webbredigerare är
   Fas 4.
5. `CloseUnlessLoggedInAsync`: fungerar för `ISession`; webbsessionen har kortare timeout
   (`Web.LoginTimeoutSeconds`, default 30 s) och loggar "web login timed out".

**Kommandon som fungerar oförändrat:** alla `ICommand` via `CommandRegistry` (say, go,
look, get, drop, give, kill, flee, equip, use, eat, drink, exchange, help, read, score,
who, whisper, chat, group, mail, pose, profile, afk, alias, follow, brief, etc.) samt
lokala kommandon via `LocalCommandDispatcher`. Webbklienten skickar bara kommandotext;
inga kommandon behöver veta att transporten är webb, förutom wizard-editorn och
terminal-specifika meddelanden (som `EditCommand`/`TextEditor`).

### 4.6 Gränser, backpressure och resurser

| Resurs | Gräns | Beteende vid överskridande |
|---|---|---|
| WS-anslutningar | `Web.MaxConnections` (100), 0 = obegränsat | Nya avvisas med HTTP 503/close 1013; loggas. |
| WS-meddelande | 8 KB, input max 1024 tecken | Close 1009 / `error too_large`. |
| Inputkö per session | 20 rader | Nya rader avvisas; klienten får `error rate_limited`; upprepade → stäng. |
| Kommandofrekvens | Token bucket: 5 kommandon/s, burst 10 | `error rate_limited`; inget kommando körs. |
| Outputkö per session | 512 meddelanden / 1 MB | Anslutningen stängs (1013), loggas "slow client". |
| Login-timeout | `Web.LoginTimeoutSeconds` (30) | Stäng med "Login timed out" / 4008. |
| Ping | 25 s, timeout 60 s | Anslutningen stängs och sessionen städas. |
| HTTP-kropp | 16 KB för auth, 256 KB för wizard-fil | 413. |
| Sessioner per konto | 5 | Äldsta sessionen återkallas. |
| Auth-försök | `PlayerAuthenticator` (LoginThrottle per IP) | 429 + `Retry-After`; ban enligt befintlig logik. |
| Registrering | 3 konton/timme/IP | 429/403 med tydligt meddelande. |

- Alla gränser konfigurerbara där det är rimligt; standardvärdena ska vara säkra.
- Ingen `Task.Run`-storm för skrivningar; en send-loop per anslutning.
- `WebGateway` stänger alla webbsessioner prydligt vid `ShutdownAsync` (skicka close 1001,
  vänta max 2 s på send-looparna, töm `SessionManager`).

### 4.7 Wizard-API (Fas 4)

- Alla endpoints kräver giltig session **och** `session.IsWizard` (samma flagga som
  `IsWizardOnly`-kommandon; läses från kontot, aldrig från klienten). Icke-wizard får 403
  med samma svar som okänd resurs, så att wizard-API:et inte avslöjas; försöket loggas ändå.
- **Lista:** `GET /api/wizard/files?path=/Rooms` → kataloglista (namn, typ, storlek,
  ändrad) begränsad till `World/` via `WizardFilesystem.ResolvePath(sessionId, path, worldRoot)`.
- **Läs:** `GET /api/wizard/file?path=/Rooms/tavern.cs` → `{path, content, hash, size}`
  (hash = SHA-256 av innehållet; max 256 KB; endast tillåtna filtyper: `.cs`, `.template`,
  `.txt` under `World/`; inga binärfiler).
- **Spara:** `PUT /api/wizard/file` `{path, content, baseHash}`:
  - 403 om inte wizard; 400 vid ogiltig sökväg/filtyp/för stor fil; 409 om filens nuvarande
    hash skiljer sig från `baseHash` (någon annan har ändrat); 200 med ny hash.
  - Skriv med `AtomicFile.WriteTextAsync` (temp + rename) och normalisera radbrytningar
    enligt `.editorconfig` (UTF-8, LF).
  - Efter skrivning: låt `WorldWatcher` plocka upp ändringen (befintlig debounce) och
    returnera kompileringsresultat om det finns (ObjectManager-resultat) eller 202
    "saved, compiling". `POST /api/wizard/reload` kan tvinga fram en omkompilering och
    returnera felrader.
  - Logga: wizardnamn, sökväg, gammal/ny hash, tid; **inte** filinnehåll i loggen.
- **Säkerhet:** `WizardFilesystem.ResolvePath` kontrollerar redan att full sökväg ligger
  under `World/`; lägg till en andra kontroll mot `Path.GetFullPath(worldRoot)` efter
  eventuella symboliska länkar (realpath om möjligt) och neka `.`/`..`-segment, enhetsbokstäver
  och UNC. Inga filer utanför `World/`. Inga hemligheter (`.env`, `appsettings.json`,
  `players/`, `save/`).
- **UI:** CodeMirror 6 laddas lazy (endast wizard); filutforskare i sidopanel; flikar;
  spara-knapp med konfliktvarning; felpanel med rad/kolumn från Roslyn; mobil läsläge
  utan redigering.

### 4.8 Loggning och observabilitet

- `Log.For("Web")` för: start/stopp av Kestrel (port, bind, TLS/proxy-läge), inloggning
  (namn + IP + resultat, aldrig lösenord), registrering, logout, WS-connect/disconnect
  (orsak), slow client, rate limit, wizard-filsparningar, kompileringsfel.
- Räknare (i minnet, exponeras i `UsageReport`/`/api/health` vid behov): aktiva WS,
  högsta outputkö, antal avvisade meddelanden, antal login-försök/lyckade, genomsnittlig
  state-storlek. Inga personuppgifter i metrik.
- `save/server.log` får webbloggar via befintlig `FileLoggerProvider`; `llm_debug.log`
  påverkas inte.
- Felsökning: `Web.Debug` (endast dev, default false) loggar protokollhändelser utan
  innehåll; aldrig tokens/cookies/lösenord.

---

## 5. Frontend — detaljerad design

### 5.1 Teknikstack och beroenden

| Del | Val | Kommentar |
|---|---|---|
| Ramverk | **SvelteKit 3 + Svelte 5 (runes) + TypeScript** | Kompilatorn ger små bundles och snabb reaktivitet; Svelte 5:s runes gör state enkel att resonera om. |
| Bygge | Vite 6 (följer SvelteKit), `@sveltejs/adapter-static` | Ren SPA med `fallback: 'index.html'`; Kestrel serverar `web/build`. |
| UI-primitiver | **bits-ui** (tillgängliga headless-komponenter) | Dialog, sheet, tooltip, popover med fokusfångst och ARIA; styling sker med våra tokens. |
| Ikoner | **@lucide/svelte** (paketet för Svelte 5; `lucide-svelte` är för Svelte 4) + några egna SVG:er | Linjära, lätta att färga via `currentColor`. |
| Typsnitt | `@fontsource-variable/bricolage-grotesque`, `@fontsource-variable/public-sans`, `@fontsource/ibm-plex-mono` | Self-hostade, subsettade; ingen extern request. |
| ANSI | **anser** eller egen liten SGR-parser (`ansi.ts`) | Se 5.4; egen parser ger kontroll över temamappning och prestanda. |
| Wizard-editor | **CodeMirror 6** (lazy chunk, endast wizard) | Lättare än Monaco; C#-highlighting via `@codemirror/lang-csharp` (eller enkel lexer). |
| Test | Vitest + `@testing-library/svelte`, Playwright, `@axe-core/playwright` | Se avsnitt 8. |
| PWA | Vite-plugin eller handskriven service worker + `manifest.webmanifest` | Endast app-skal cachas; API/WS är alltid nätverk. |
| Pakethanterare | npm (låst `package-lock.json`), aktuell Node LTS (24 eller senare) i CI | Inga globala verktyg i produktion. |

**Varför inte xterm.js/Monaco:** xterm.js ritar en terminalduk (canvas) och gör textval,
skärmläsare och typsnittsanpassning svåra; webbsessionen är dessutom radbaserad och
använder inte split-screen. Monaco är stort (>1 MB) och overkill för wizardens filer;
CodeMirror 6 laddas bara för wizards och håller player-bundlen liten.

**UI-språk:** engelska i `en.ts`; svenska förbereds (`sv.ts`). Inga strängar hårdkodas i
komponenter (förutom debug/short labels). `Intl` för datum/tal.

### 5.2 Projektstruktur

```
web/
  package.json
  vite.config.ts
  tsconfig.json
  static/
    manifest.webmanifest
    icons/ (192, 512, maskable)
    og-image.png (byggsteg/SVG)
  src/
    app.html
    app.css                  ← tokens, reset, typografi, teman
    routes/
      +layout.ts             ← ssr = false, prerender = false
      +layout.svelte         ← tema, toast-host, session
      +page.svelte           ← landing / redirect till /play om inloggad
      login/+page.svelte
      register/+page.svelte
      play/+page.svelte      ← spelvyn (laddar GameShell)
      settings/+page.svelte  ← eller dialog i GameShell
      +error.svelte
    lib/
      api.ts                 ← fetch-wrappers, felmappning
      protocol.ts            ← typer för WebSocket-meddelanden (speglar WebProtocol.cs)
      connection.ts          ← WS-anslutning, reconnect, ping, close-koder
      gameStore.svelte.ts    ← state, transcript, revision, features
      ansi.ts                ← SGR-parser → spans med token-klasser
      format.ts              ← text, siffror, tid, mynt
      storage.ts             ← localStorage/IndexedDB (tema, utkast, transcript-val)
      shortcuts.ts           ← tangentbord
      i18n/en.ts, sv.ts
      components/
        auth/ AuthCard, LoginForm, RegisterForm
        layout/ TopBar, AppMenu, ThemeSwitcher, ToastHost, ModalHost
        play/ GameShell, RoomHeader, Transcript, TranscriptLine, RoomPostmark,
              Composer, CommandPalette, CompletionList, ExitChips, PeoplePanel,
              PersonCard, CharacterSheet, InventorySheet, MapSheet, MapCanvas,
              JournalSheet, SocialSheet, CombatBanner, ReconnectBanner,
              InputLine, SettingsSheet, SharePostcard, WizBadge
        wizard/ WizardWorkspace, FileTree, CodeEditor, CompilePanel (lazy)
        ui/ Button, IconButton, Chip, Sheet, Card, Field, Switch, Segmented,
            Spinner, EmptyState, Tooltip
      stores/ session.svelte.ts, theme.svelte.ts, toasts.svelte.ts
  tests/ (vitest), e2e/ (playwright)
```

### 5.3 State och anslutning

- **`connection.ts`** äger WebSocket:
  - Ansluter till `${location.origin.replace(/^http/, 'ws')}/ws` (samma origin, cookies
    följer automatiskt).
  - Status: `idle | connecting | authenticating | open | reconnecting | closed`.
  - Vid `close`: visar `ReconnectBanner`; återanslut med exponentiell backoff
    0,5 s → 1 → 2 → 4 → 8 → max 15 s, med jitter, om koden är återanslutningsbar
    (1001/1006/1013 och 4008); vid 4003 (redan inloggad/bannad) visas meddelande och ingen
    automatisk loop; vid 4001 (sessionen utgången) → login-sida.
  - Ping var 25:e s (klienten skickar `{type:"ping",t}`); pong-timeout 60 s → stäng och
    återanslut.
  - Skickar `resize` när fönstret ändras (debounce 150 ms), och vid öppning.
  - MVP köar inga kommandon när anslutningen är nere: composern visar "Connection lost.
    Reconnecting." och är inaktiverad, så att inget körs i oväntad ordning. Utkastet sparas
    lokalt.
- **`gameStore.svelte.ts`**:
  - `state: WebState | null`, `revision: number` (ignorera äldre), `features: string[]`.
  - `transcript: TranscriptLine[]` (ringbuffer max 2000 rader; äldre kastas, DOM max
    ~400 rader med `content-visibility`/virtualisering; se 5.8).
  - `connectionStatus`, `lastError`.
  - Metoder: `applyOutput(text)`, `applyState(state)`, `reset()`, `setFeature`.
  - **Ingen spellogik** i storen: den formaterar bara text och reagerar på state.
- **`session.svelte.ts`**: `{authenticated, name, isWizard}` från `/api/session`;
  används av landing/login/play-routing; efter login sätts flaggan och WS kopplas.
- **`theme.svelte.ts`**: `daylight | dusk | contrast` + `textScale` (90–130 %) +
  `reducedMotion`; sparas i `localStorage`; sätts som `data-theme` på `<html>`; följer
  `prefers-color-scheme` vid första besöket (systemets val, inte alltid mörkt).
- **`toasts.svelte.ts`**: kortlivade aviseringar (max 3 samtidigt, `aria-live`).
- **`storage.ts`**: transcript-val är opt-in (default av; spara senaste 200 rader i
  `sessionStorage`, rensas vid logout). Tema/språk/textstorlek i `localStorage`.
  Inga tokens/lösenord i storage (cookie är HttpOnly).

### 5.4 ANSI-renderaren

Spelets `MudFormatter` skickar SGR-koder (t.ex. `\u001b[1;33m`, `\u001b[0m`). Webbsessionen
undviker fullskärmssekvenser, men klienten ska vara robust:

- **Parser:** `ansi.ts` tokeniserar en sträng i `{text, classes}` genom att läsa
  `ESC [ ... m` (SGR). Okända sekvenser kastas (eller visas inte) — aldrig `innerHTML`.
- **Mappning:** koder → semantiska klasser/tokens: fet, kursiv, understruken, dämpad,
  `--ansi-black/red/green/yellow/blue/magenta/cyan/white` och bright-varianter, samt
  bakgrund motsvarande. Färgerna definieras per tema i `app.css` så spelets gula/gröna
  texter passar paletten; high contrast använder rena färger.
- **Rendering:** varje rad blir en `<div class="line">` med `<span>`:ar; `textContent`
  används alltid (ingen HTML-injektion från speltext/namn/chat). Radbrytning: servern
  skickar redan rader för de flesta kommandon; klienten radbryter långa rader med CSS
  (`overflow-wrap:anywhere`) och behåller indrag (t.ex. hjälptexter) via `white-space: pre-wrap`.
- **Prestanda:** parsing cachas per sträng (WeakMap/Map med storleksgräns); inkommande
  output batchas per animation frame; max 200 rader parsas per frame, resten köas.
- **Val/ kopiering:** texten är riktig DOM-text → markera/kopiera fungerar; "Copy" på rad
  via long-press/kontextmeny.
- **Teman:** byter tema uppdaterar CSS-variabler direkt; ingen omparsning behövs.
- **Tester:** enhetstester för koder, nästlade stilar, reset, okända sekvenser, långa
  rader, svenska tecken, XSS-liknande text (`<img onerror=...>` visas som text).

### 5.5 Komponenter och beteenden

| Komponent | Ansvar och detaljer |
|---|---|
| `TopBar` | Rumnamn (klick → Room sheet), tid/väder från state.room.sky (kort), indikator för anslutning, menyknapp (mobil), avatar/meny (desktop). |
| `ExitChips` | Visar `state.room.exits` som rektangulära utgångsskyltar (4 px radie, riktningspil + riktning); klick skickar `go <direction>`. Horisontell scroll; "More" om > 5. Alltid synlig ovanför composern på mobil; i högerkolumnen på desktop. Dolda utgångar finns inte i state. |
| `Transcript` | `role="log"`, `aria-live="polite"`, `aria-relevant="additions"`. Auto-scroll endast om användaren är nära botten; annars "New messages" med pil. Renderar `TranscriptLine` (ansi.ts). Visar `RoomPostmark` när rumnamn ändras. Tom-state: "Type a command, or pick an exit below." |
| `TranscriptLine` | Rad med ev. tidsstämpel (valfritt, i sidmarginal på desktop, gömd på mobil), ANSI-spans, long-press copy. Namn och länkar i texten är inte klickbara i MVP, för att undvika oavsiktliga kommandon. |
| `Composer` | `<form>` med `<input>`/`<textarea>` (1 rad, auto-grow upp till 4 rader), skickar `input`. Historik med ↑/↓ (endast lokal session, max 50). `Enter` skickar. Kommandon är enradiga, så `Shift+Enter` ignoreras i MVP. Mobil: `enterkeyhint="send"`, `autocapitalize="off"`, `autocorrect="off"`, `spellcheck="false"`, `font-size:16px`. Kommandopalett-knapp (ikon) på mobil. |
| `CompletionList` | `combobox`-mönster: filtrerar kommandon (serverkatalog + lokala kommandon i state + namn i rummet + föremål i inventory + riktningar). Visar användning och beskrivning; Tab/Enter väljer; Esc stänger; `aria-activedescendant`. För kommandon med obligatoriska argument fyller den i kommandot + mellanslag, kör inte. |
| `CommandPalette` | `Ctrl/Cmd+K` eller knapp: sökbar lista över alla kommandon (kategorier), senaste kommandon, "What can I do now?" (hjälptext; MVP: `help`-kommandots text). Välj → fyller composern. Wizardkommandon visas endast för wizards. |
| `RoomHeader` (desktop) | Rumnamn i Bricolage Grotesque och sky-rad; delar utseende med `RoomPostmark` men utan stämpelram. Ingen ornamental avdelare. |
| `PeoplePanel` / `PersonCard` | Lista `state.room.present`; klick öppnar kort med "Look at X" (skickar `look <namn>`), "Talk" (fokuserar composern med `tell <namn> ` eller `say `), "Give" (fyller `give `). För NPC: visa `note` (t.ex. "shopkeeper"). Pose/AFK visas. |
| `CharacterSheet` | HP-bar (siffror + färg), nivå/XP, titel, tid, utrustning, mynt; inga åtgärdsknappar; åtgärder går via inventory och kommandon. |
| `InventorySheet` | Grupperade stackar (`state.player.inventory`); varje rad har åtgärdsmeny: Look, Get/Use/Eat/Drink/Equip/Unequip/Drop beroende på `canUse/canEat` och utrustningsstatus; fyller/skickar kommandon. Sökfält vid > 12 föremål. |
| `MapSheet` | SVG från `state.map`: rum som noder (x/y från RoomPlace), kanter enligt utgångar (endast synliga/upptäckta), nuvarande rum markerat med en statisk ring i `--accent` (ingen pulsering), besökta vs kända. Klick på intilliggande rum → `go <riktning>` (bara om utgången är synlig i nuvarande rum). Textuell lista under kartan för skärmläsare. |
| `SocialSheet` | Who-lista (från `state.social` eller `who`-kommando), vänner, grupp (skapa/bjud in/lämna), brev (olästa, läs/skriv), rykte. MVP: länkar till kommandon; Fas 3: dedikerade vyer med serverstate. |
| `JournalSheet` | Förberedd för framtida quest-data; i MVP visar den "Journal" endast om feature `journal` är på och data finns, annars dold. |
| `CombatBanner` | Visas när `state.combat.active`; visar runda, motståndarens HP-bar, spelarens HP; knappar "Attack" (`kill <namn>`), "Flee" (`flee`), "Consider". Stängs när striden tar slut. |
| `ReconnectBanner` | Fast överst under topbar; "Connection lost. Reconnecting." + försök nr; "Retry now"-knapp; vid 4003: meddelande och knapp till login. |
| `SettingsSheet` | Tema (3: Daylight, Dusk, High contrast), textstorlek (90–130 %), animering (följer system/reduced), tidsstämpel på/av, transcript-sparning på/av, språk (en/sv när översättning finns), "Sign out". Inget ljud. |
| `SharePostcard` | Fas 4; se 2.9. |
| `WizardWorkspace` | Fas 4; lazy-laddad; se 4.7 och 5.10. |
| `AuthCard` | Landnings-/login-/registerkort med tema-väljare; felmeddelanden med `role="alert"`; lösenordsfält med visa/dölj-knapp; Enter skickar; rate-limit visas som text. |

### 5.6 Viktiga användarflöden

1. **Ny spelare (mobil):** landningssida → "Create an account" → namn/lösenord → skickas
   → cookie sätts, redirect till `/play`, WS öppnas → `auth` + state → välkomstkort med
   tre förslag ("look", "get sword", "go north"; startrummet har ingen NPC, och Bertram finns i värdshuset), exit chips synliga → spelaren
   trycker "north" → utdata + nytt state → rumnamn uppdateras, kartan uppdaterar.
2. **Återvändande:** landning → "Log in" → login → WS → state → transcript visar
   välkomst/MOTD/look; om redan inloggad annanstans → tydligt fel.
3. **Samtal med NPC:** klick på person → PersonCard → "Talk" fokuserar composern med
   `tell Bertram ` → spelaren skriver → svar i transcript (ANSI) → state uppdateras
   (personens pose/note kan ändras).
4. **Strid:** `kill goblin` → CombatBanner glider in; HP-barer uppdaterar från state;
   "Flee" skickar `flee`; när striden är över försvinner banderollen och transcriptet
   visar loot/XP.
5. **Karta:** öppna Map sheet → se nuvarande rum + besökta; tryck på grannrum → `go <riktning>`;
   stäng sheet → transcript visar rörelsen.
6. **Återanslutning:** nätet bryts → banner → automatisk backoff → `auth` + färsk state
   (revision överskriver gammal); transcriptet behålls lokalt; "Connected."
7. **Utloggning:** meny → Sign out → POST logout → WS stängs 1000 → redirect till landing.
8. **Wizard (Fas 4):** meny → "Wizard workspace" (endast om `isWizard`) → filutforskare →
   öppna fil → CodeMirror → spara → konflikt/kompilering → felpanel/status.

### 5.7 Mobil, PWA och tangentbord

- **App-skal:** `html, body, #app { height: 100dvh; overscroll-behavior: none; }`; inga
  dubbla scrollbar; transcriptet scrollar, topbar och composer är fasta.
- **Safe areas:** `padding-bottom: max(0.5rem, env(safe-area-inset-bottom))` på composer;
  topbar `padding-top: env(safe-area-inset-top)`.
- **Tangentbord:** `window.visualViewport`-listener justerar `--kb-height`; när
  tangentbordet öppnas (height krymper) scrollas transcriptet till botten endast om
  användaren var nära botten. Composer förblir synlig. Testa iOS Safari + Android Chrome.
- **PWA-manifest:** `name: "JitRealm: Millbrook"`, `short_name: "Millbrook"`,
  `display: "standalone"`, `background_color: "#EEF2EE"`, `theme_color: "#EEF2EE"`,
  ikoner 192/512/maskable, `start_url: "/play"`, `scope: "/"`.
- **Service worker:** cachar app-skalet (HTML/JS/CSS/typsnitt/ikoner) med versionerad
  cache; `/api/*` och `/ws` alltid nätverk (network-only); offline-sida "No connection.
  Reconnect to keep playing."; ingen offlinespelning. Uppdatering: ny SW aktiveras efter
  reload; visa "A new version is ready." med knappen "Reload".
- **Installationsprompt:** visa diskret knapp i menyn när `beforeinstallprompt` finns;
  aldrig automatisk popup. iOS: instruktionskort "Share → Add to Home Screen" (en gång).
- **Rotation/landskap:** fungerar; i landskap minskar topbar och sheets får max 80 % höjd.
- **Tillgänglighet på mobil:** fokus ringar, 44 px ytor, inga hover-menyer; sheets har
  `role="dialog"`, `aria-modal`, rubrik och fokusfångst; stängknapp 44 px.

### 5.8 Prestanda och budget

| Mått | Budget |
|---|---|
| Första sidladdning (initial JS + CSS, gzip) | ≤ 180 KB (player-vy, utan wizard-chunk) |
| Total överföring landningssida | ≤ 250 KB (exkl. typsnitt; typsnitt subset ≈ 90–150 KB) |
| Wizard-chunk (CodeMirror m.m.) | lazy, ≤ 400 KB gzip |
| Kommando → synlig rad (lokalt nät) | < 150 ms p95 (server + WS) |
| State-snapshot | < 16 KB typiskt, hård gräns 64 KB |
| Lighthouse (mobil) | Performance ≥ 90 (spelsidan med scenen ≥ 70, beslut 2026-12-30), Accessibility ≥ 95, Best Practices ≥ 95, SEO ≥ 90 (landning) |
| Lång session (2 h, 2 000 rader) | stabilt minne; DOM-rader ≤ 400 |

**Tekniker:**

- Svelte 5 runes + Vite tree-shaking; inga tunga UI-bibliotek; ikoner importeras en och en.
- CodeMirror och wizard-komponenter i dynamisk `import()`; `SharePostcard` laddar canvas-kod lazy.
- Transcriptet: ringbuffer i storen; DOM renderar endast senaste ~400 rader (eller
  `content-visibility:auto` + `contain-intrinsic-size`), äldre rader virtualiseras bort;
  vid scroll uppåt kan äldre laddas från minnet (max 2000).
- Output batchas per `requestAnimationFrame`; ANSI-parsning cachas; undvik reaktiv
  omrendering av hela listan (använd keyed each med stabila id:n).
- Typsnitt: `font-display: swap`, preload endast Public Sans + Bricolage Grotesque (woff2
  subset); IBM Plex Mono laddas med `font-display: optional` eller preload vid spelvyn.
- Bilder: ingen hero-rasterbild i MVP (CSS/SVG-illustration); OG-bild statisk PNG
  komprimerad (≤ 100 KB).
- `prefers-reduced-data`/långsamt nät: hoppa över animationer och lazy-ladda icke-kritiska delar.

### 5.9 Tillgänglighet i implementationen

- `app.css`: `:focus-visible` globalt med 2 px outline + offset; `::selection` i en lätt
  `--accent`-ton; `@media (prefers-reduced-motion: reduce)` nollställer animationer/transitions.
- `Transcript`: `role="log" aria-live="polite" aria-relevant="additions"`; server-output
  som innehåller flera rader annonseras samlat högst var 500 ms; `aria-busy` används inte, live-regionen uppdateras i stället.
- `Composer`: `<label class="sr-only" for="cmd">Command</label>`, `aria-describedby` för
  hjälp/autocomplete-hint, `aria-autocomplete="list"`, `aria-expanded`, `aria-controls`.
- Sheets/dialoger: bits-ui ansvarar för fokusfångst/`aria-modal`; `aria-labelledby` pekar
  på rubrik; stängknapp har `aria-label`.
- Ikonknappar: alltid `aria-label`; verktygstips via `title` + synlig text där det går.
- Färg: HP-bar har `aria-valuenow/valuemin/valuemax` + siffra; strid/status har text;
  länk understruken; fokus ring synlig i alla teman.
- Tangentbord: Tab-ordning: topbar → transcript (scrollbar) → exit chips → composer →
  meny; "Skip to command input"; inga fällor utanför modaler.
- Skärmläsartest: NVDA + Firefox/Chrome, VoiceOver + Safari iOS; checklista i
  `web/docs/accessibility-checklist.md`.
- `lang="en"` i `app.html`; `html[lang]` uppdateras till `sv` när svenskt UI är aktivt.

### 5.10 Wizard-arbetsyta (Fas 4)

- Endast synlig om `isWizard` och feature `wizard`; lazy-laddar `WizardWorkspace`.
- Layout: vänster filutforskare (träd under `World/`, sökfält), mitten CodeMirror 6
  (C#-highlighting, radnummer, sök, spara Ctrl/Cmd+S), underpanel
  "Compile" med fel (rad/kolumn/message) och status; flikar för öppna filer.
- Filoperationer via `/api/wizard/*` (4.7); klienten har ingen direkt filsystemsåtkomst.
- Spara-konflikt: om 409 visas "Changed on disk" med valet "Reload". Skriva över kräver en ny läsning och en
  separat bekräftelse och ingår inte i första versionen; sammanslagning görs för hand.
- Mobil: wizard-editorn är läsbar men redigering rekommenderas på desktop; en varning
  visas på små skärmar.
- Säkerhet: CodeMirror behöver varken externa resurser, `blob:`-workers eller `eval`;
  filinnehåll renderas endast i editorn, inte via `innerHTML`.

### 5.11 Utvecklingsverktyg och designkvalitet

- **Designgallery (dev-only route `/design`):** visar tokens, typografi, knappar, chips,
  sheets, transcript-rader med ANSI-exempel, HP-barer, teman och high contrast — gör
  designjusteringar snabba och visuella regressioner synliga. Inkluderas inte i
  produktionsbygget (`import.meta.env.DEV`).
- **Svelte-check** i CI; ESLint + Prettier (eller Biome) med samma stil som repo
  (följ `web/.editorconfig`: 2 blanksteg för TS/Svelte, LF, slutrad).
- **Playwright screenshots** på desktop 1440×900, tablet 820×1180, mobil 390×844 och
  360×800 i båda temana; sparas som artefakter i CI.
- **Copy- och AI-tell-granskning:** alla texter i `en.ts`/`sv.ts` läses av någon som kan
  språket och körs genom `npm run design:lint` (2.12). Undvik em-streck, ellipser,
  utropstecken, buzzwords och poetisk UI-krom. Checklistan i `web/docs/design-review.md`
  ska vara ifylld och signerad före Fas 2 är klar och före release.
- **Designbeslut som behöver bekräftas innan implementation:** namn ("Millbrook" är
  arbetsnamn), slutlig typografi och landningssidans utdrag (vilken scen från spelet som
  visas). Inga illustrationer i MVP; om en bild senare beställs ska den göras av en
  människa och granskas mot 2.12.

---

## 6. Säkerhet

### 6.1 Hotmodell

Webbklienten gör JitRealm tillgängligt från internet. Angriparen antas kunna:

- skicka godtyckliga HTTP- och WebSocket-meddelanden, inklusive stora mängder och långsamma
  anslutningar;
- skapa konton och försöka brute-forcea andra konton eller lösenord;
- försöka få sin text (namn, chat, emote, profil, brev) renderad som HTML/JS i andra
  spelares webbläsare;
- försöka komma åt filer utanför `World/` via wizard-API:et om den har wizardkonto;
- utnyttja att `World/`-kod är JIT-kompilerad (se `SECURITY.md`: den som kan skriva i
  `World/` har serverprocessens rättigheter — webben får inte utöka den ytan).

**Skyddsvärden:** konton och lösenordshashar, sessionscookies, spelvärldens state,
spara filer/kontofiler, serverns process och CPU, wizard/World-filer, loggar.

**Tillitsgränser:**

```
Internet ──TLS──► proxy (Caddy/nginx) ──► Kestrel (WebGateway) ──kö──► spelloop ──► WorldState
                        │                        │                              │
                 betrodd proxy           cookie/Origin/CSP             PlayerAuthenticator/
                 (X-Forwarded-*)         rate limits                   PlayerAccountService
```

World-kodens sandbox (Roslyn-validering, förbjudna namnrymder) är **inte** en
säkerhetsgräns mot fientlig världskod (dokumenterat i `SECURITY.md`). Webbplanen ändrar
inte detta; den lägger till en säker transport och en snäv fil-API för wizards.

### 6.2 Kontroller

| Område | Kontroll | Var / hur |
|---|---|---|
| Transport | TLS via reverse proxy (rekommenderat) eller Kestrel-certifikat; HSTS när TLS är aktivt; inga mixed-content-resurser (allt self-hosted). | Drift + `WebHeaders` |
| Lösenord | Endast HTTPS; PBKDF2-SHA256 600 000 iterationer (befintligt); skickas aldrig till klienten, loggas aldrig; lösenordsfält `type=password`, `autocomplete="current-password"/"new-password"`. | `WebAuthEndpoints` |
| Brute force | `PlayerAuthenticator` per IP + kontolåsning; HTTP 429 med `Retry-After`; **global samtidighetsgräns för hashning** (t.ex. `SemaphoreSlim(max(2, ProcessorCount))`) så en distribuerad login-flod inte mättar CPU; kö-överflöd → 503. | `WebAuthEndpoints` + ny `AuthHashGate` |
| Registrering | 3 konton/timme/IP via `PlayerAuthenticator.IsRegistrationBlocked`/`RecordRegistration`; samma namn-/lösenordsregler som telnet/SSH; inga självbetjänings-återställningar i MVP. | Delad registreringsmetod |
| Session | 32 byte slump (256 bit), base64url; endast SHA-256-hash i minnet; `HttpOnly`, `SameSite=Lax`, `Secure`, `Path=/`, `__Host-`-prefix i produktion; TTL 12 h/30 d; max 5 per konto; återkallas vid logout; rensas vid omstart. | `WebSessionStore` + cookie |
| CSRF | Muterationer kräver JSON `Content-Type` + `Origin`/`Referer` = samma origin; `SameSite=Lax`; logout är POST; inga state-ändrande GET. | `WebGateway`/endpoints |
| WebSocket | Cookie krävs före upgrade; `Origin`-kontroll (samma origin/`AllowedOrigins`); subprotokoll `jitrealm.v1`; max frame 8 KB; close-koder; ping/pong; ingen cross-origin. | `WebGateway`/`WebConnection` |
| XSS | All speltext/namn/chat renderas som text (`textContent`), aldrig `innerHTML`; ANSI-parsern släpper bara igenom kända SGR-koder och bygger spans; CSP utan `unsafe-inline`/`unsafe-eval`. SvelteKits startskript i `index.html` är inline: sätt `csp.mode` till `hash` i `sveltekit()` i `vite.config.ts` (för prerenderade sidor och SPA-fallback skrivs policyn då som `<meta>` med hashar), eller lägg hasharna i headern; verifieras i `WebHeadersTests`. En `<meta>`-policy stöder inte `frame-ancestors`, så den delen kommer från headern. | `ansi.ts`, `WebHeaders` |
| CSP och headers | `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; font-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`; `X-Content-Type-Options: nosniff`; `Referrer-Policy: strict-origin-when-cross-origin`; `Permissions-Policy` minimal; `Cross-Origin-Opener-Policy: same-origin`; `X-Frame-Options: DENY` (extra). | `WebHeaders` |
| DoS/gränser | `MaxConnections` (WS + login), login-timeout, input/outputköer, kommandofrekvens, ping-timeout, max HTTP-kropp, max meddelandestorlek; långsamma klienter stängs. | 4.6 |
| Fil-API (wizard) | `WizardFilesystem.ResolvePath` + extra realpath-/rotkontroll; tillåtna filtyper (`.cs`, `.template`, `.txt` under `World/`); max 256 KB; 409 vid konflikt; atomisk skrivning; wizard-flagga från kontot; åtkomst nekas för icke-wizards; inga hemligheter (`.env`, `appsettings.json`, `players/`, `save/`, `hostkeys/`). | `WebWizardEndpoints` |
| Proxy | `X-Forwarded-For`/`-Proto` litas på **endast** från `TrustedProxies`; annars används socketens adress; `BehindProxy=false` som default; varna vid `BindAddress=any` utan TLS/proxy. | `WebGateway` |
| Inputvalidering | Alla JSON-fält typ-/längdkontrolleras; okända fält ignoreras; kommandon går genom befintlig `CommandRegistry`/`CommandContext` (samma regler, wizard-gating); inga klientstyrda wizardflaggor. | `WebProtocol`/`WebConnection` |
| Felmeddelanden | Generiska HTTP-fel (`invalid_credentials`, `throttled`, `invalid_request`); interna undantag loggas, läcker inte stacktrace/connection strings till klienten. | Endpoints |
| Loggning | Logga anslutning, login-resultat, registrering, logout, wizardfilsparning; aldrig lösenord, cookies, tokens, hela prompt-innehåll eller privat chat i `save/server.log`. | `Log.For("Web")` |
| Beroenden | Låst `package-lock.json`, `npm ci` i CI, `npm audit --omit=dev` (granskas, inte blint blockerande), Dependabot/renovate rekommenderas; inga CDN:er. | CI |
| Statiska filer | Servera endast `web/build`; neka dotfiler (`.env`, `.git`), kataloglistning och källkodskartor i produktion; SPA-fallback endast för icke-API-rutter. | `WebGateway` |
| PWA | Service worker-scope `/`, cachar endast app-skal; `/api`/`/ws` aldrig cache; uppdatering versionerad; inga hemligheter i cache. | `sw.js` |
| Privatliv | Endast nödvändig cookie (ingen analys-/reklamcookie i MVP); landsida länkar till integritetsinformation; serverloggar med IP har rimlig retention (dokumenteras i `SECURITY.md`). | Dokumentation |

### 6.3 Säkerhetstestning

Automatiserade tester (detaljer i avsnitt 7):

- Cookie-attribut, `__Host-`-namn i prod-läge, att token inte går att gissa (entropi),
  att endast hash lagras, utgång/återkallelse.
- `Origin`-kontroll avvisar främmande origin för både POST och WS; saknad `Origin` avvisas
  för muterande anrop där webbläsare alltid skickar den.
- XSS-payloads i namn, säg/emote, profil, brev, chat och rumstitel renderas som text i
  Playwright (DOM innehåller inga `<script>`/`<img>`-element från speltext).
- CSP-headern innehåller inga `unsafe-*`; inga externa resurser laddas (Playwright
  request-interception).
- Path traversal: `/api/wizard/file?path=../appsettings.json`, `..\..\`, absolut sökväg,
  UNC, `%2e%2e`, symlink (om testmiljö kan skapa) → 400/403, ingen fil läses/skrivs.
- Rate limits: 429 efter tröskel för login/registrering, WS-input, meddelandestorlek;
  långsam klient kopplas bort utan att spelloopen blockerar.
- Auth-hashning: samtidiga login-anrop begränsas av `AuthHashGate`; spelloopen påverkas
  inte (tick-tid mäts i integrationstest).
- Bannade konton får 403 efter korrekt lösenord (inte före, för att undvika enumeration).
- Inga hemligheter i loggar (test som skickar kända strängar och läser loggfilen).

Manuell säkerhetsgenomgång före release: header-scan (securityheaders.com / observatory),
TLS-test (SSL Labs), cookie-kontroll i webbläsaren, `npm audit`, granskning av
`SECURITY.md`-uppdateringen och en kort penetrationstestning av auth/WS-flödet.

### 6.4 Dokumentation

Uppdatera `SECURITY.md` med:

- Webbklientens arkitektur och hotmodell (kort), TLS-krav, proxy-konfiguration,
  `TrustedProxies`.
- Cookie-/sessionspolicy, livstid, antal sessioner, hur man återkallar (omstart/logout).
- Rate limits och maxvärden, hur man stänger av webben (`Web.Enabled=false`).
- Wizard-API:ets begränsningar och varför wizardkonton ska vara betrodda.
- Loggning/retention och hur man rapporterar sårbarheter.
- Checklista för driftsättning (HTTPS, HSTS, brandvägg, backup, `Server.BindAddress`).

---

## 7. Teststrategi

### 7.1 .NET-tester (xUnit, i `JitRealm.Tests`)

| Testfil | Innehåll |
|---|---|
| `WebSettingsTests.cs` | Defaultvärden, validering (port, bind, max connections, sessionstider), `--web`/`--web-port`-parsning, `AllowedOrigins`-normalisering. |
| `WebSessionStoreTests.cs` | Tokenformat/entropi (längd, unika), hash lagras inte klartoken, skapa/validera/utgång/återkalla, max 5 per konto, städning. |
| `WebProtocolTests.cs` | Serialisering/deserialisering av alla meddelandetyper, okända fält ignoreras, maxlängder avvisas, versionskontroll. |
| `WebSessionTests.cs` | `ISession`-beteende: WriteLine/WriteAsync → outputmeddelanden, ReadLineAsync kö/avbrott, CloseAsync, `SupportsSplitScreen=false`, `SupportsInteractiveEditor=false`, outputkö-overflow stänger. |
| `WebConnectionTests.cs` (integration) | Riktig Kestrel på port 0 + `ClientWebSocket`: cookie-auth, `auth`-frame, `input` → output/state, resize, ping/pong, stora frames → 1009, långsam klient stängs, origin avvisas, dubblettlogin → 4003. |
| `WebAuthEndpointsTests.cs` | Registrering/login/logout via `HttpClient` med cookies, 400/401/403/429, cookie-attribut, `__Host-` i prod-läge, ban efter giltiga credentials, throttling, registreringsgräns, hash-gate. |
| `WebStateBuilderTests.cs` | State matchar `RoomView` (namn, beskrivning, sky, utgångar, personer), **dolda utgångar saknas**, spelaren själv inte i `present`, inventory/utrustning/HP/nivå, strid, karta utan hemliga rum, wizardfält göms för icke-wizards. |
| `WebWizardEndpointsTests.cs` | Endast wizard; lista/läs/spara; 409 vid baseHash-konflikt; traversal- och filtypsavvisning; storleksgräns; atomisk skrivning; kompilering/reload. |
| `WebHeadersTests.cs` | CSP och säkerhetsheaders på statiska filer och API; inga `unsafe-*`; SPA-fallback men inte för `/api/*`; dotfiler nekas. |
| `TelnetSshRegressionTests` (befintliga + nya) | Telnet/SSH-flöden fungerar oförändrat efter `CompleteLoginAsync(ISession)`-refaktoreringen; wizard `edit` fungerar på telnet men avvisas med hint på webb. |

**Testmiljö:** Kestrel på slumpad port (`0`), `Web`-inställningar i minne, `Web.Enabled`
styr start; tester ska inte kräva PostgreSQL (minnessystemet avstängt; `PlayerAccountService`
mot temporär katalog; `TestWorld`/`InMemoryNpcMemory` som befintliga tester). Inga
extern Loopback-nätverk utanför processen utom Kestrel på localhost. Tider injiceras via
`TimeProvider`/`Func<DateTimeOffset>` där det behövs (login-timeout, sessioner, ping).

**Prestandatest (manuellt/CI nattlig):** skript med `ClientWebSocket` (eller k6) som
öppnar 100–200 anslutningar, loggar in, skickar 2 kommandon/s i 10 minuter, mäter
`srv`-tick-tid (befintlig `Metrics`/`perf`) och minne; en långsam klient som inte läser
ska inte påverka andra; 24 h-soak före större release.

### 7.2 Frontendtester

| Nivå | Verktyg | Innehåll |
|---|---|---|
| Enhet | Vitest | `ansi.ts` (SGR, nästning, reset, okända koder, långa rader, svenska tecken, XSS-text), `format.ts`, `protocol.ts`-typer, reconnectschema/backoff, kommandocomplete-logik, i18n-nycklar kompletta. |
| Komponent | Vitest + Testing Library | `Composer` (skicka, historik, tangentbord, disabled vid reconnect), `CompletionList` (combobox/ARIA), `Transcript` (live-region, auto-scroll-pin, radgräns), `InventorySheet`, `CharacterSheet`, `MapSheet` (SVG + textlista), `ReconnectBanner`, `SettingsSheet`, `AuthCard` (fel, loading). |
| E2E | Playwright | Desktop + mobil viewport: registrera → auto-inloggad → första state → `look` → klick på utgång → rumsbyte; login/logout; fel lösenord/rate limit; återanslutning (stäng WS och verifiera reconnect); dubblettlogin; a11y-kontroll med axe (inga allvarliga brott); wizard-arbetsyta (om feature på); tema-byte; tangentbordsnavigation. |
| Visuell | Playwright screenshots | Fyra storlekar × tre teman; jämförs mot baseline (tolerans för text/typsnitt); artefakter i CI. |
| Prestanda | Lighthouse CI | Landningssida och `/play` (efter inloggning, mockad state) mot budget i 5.8. |
| Tillgänglighet | axe-playwright + manuell checklista | WCAG 2.2 AA-punkter i 2.10; kontrast, fokus, skärmläsare, 200 % zoom, reduced motion. |

**Testdata:** en minimal testvärld (befintliga `TestWorld`) + en lokal server med
`Web.Enabled=true`, `Memory.Enabled=false`, telnet av eller på separat port. E2E kör mot
en riktig JitRealm-instans startad av testfixturen (eller `dotnet run -- --server --web
--web-port ...` i CI) med en temporär data-/kontokatalog.

### 7.3 CI och kvalitetsgrindar

- **Jobb 1 (`dotnet`):** restore, build (warnings as errors? minst 0 varningar som idag),
  `dotnet test JitRealm.Tests` (befintliga drygt 1 000 testfall plus nya), artifacts vid fel.
- **Jobb 2 (`web`):** `npm ci`, `npm run check` (svelte-check), `npm run lint`, `npm test`
  (Vitest), `npm run build`; Playwright mot byggd app + JitRealm-testinstans; axe;
  Lighthouse (valfritt på PR, alltid på main/nattlig).
- **Beroenden:** `npm audit --omit=dev`, `dotnet list package --vulnerable` (information,
  inte hårt stopp om inget kritiskt).
- **Sekretess:** inga riktiga hemligheter i CI; tjänster som Postgres/LLM inte nödvändiga
  för webbtesterna; tester ska gå att köra offline (förutom localhost).
- **Körlokalt:** `dotnet run -- --server --web` + `cd web && npm run dev` (proxy), eller
  `npm run build` + `dotnet run -- --server --web` för produktionsläge.

---

## 8. Genomförande i faser

Uppskattningarna är i arbetdagar för en utvecklare med viss designkompetens; med separat
designer kan Fas 2–4 delas parallellt (design + utveckling) och kalendertiden kortas.
Varje fas avslutas med gröna tester, uppdaterad dokumentation och en demo.

### Fas 0 — Beslut och skelett (2 dagar)

**Mål:** låsa arkitekturen, skapa byggstenarna och CI.

- [x] Bekräfta öppna beslut i avsnitt 9 (namn, stack, tema, `Web.Enabled` default).
- [x] Lägg till `FrameworkReference Microsoft.AspNetCore.App` i `JitRealm.csproj`;
      verifiera att `dotnet build` fungerar med befintliga dependencies.
- [x] Skapa `web/` med SvelteKit 3 + Svelte 5 + TS + adapter-static; `npm run build`
      producerar `web/build/index.html`.
- [x] Tom `WebGateway` som startar Kestrel på `Web.Port`, serverar en statisk "hello"-sida
      och `/api/health`; stängs snyggt med `GameServer`.
- [x] CI-jobben `dotnet` och `web` (utan E2E ännu) + `npm ci`.
- [x] Beslut om typsnittslicenser (OFL) och att self-hosta.

**Status 2026-12-21:** Fas 0 är byggd. Klienten står på SvelteKit 3 med `adapter-static` 4, som
kräver Node 22.17 eller senare. Konfigurationen ligger i `web/vite.config.ts`.
CI har fått ett eget jobb för `web/` (`.github/workflows/web.yml`).

**Klart när:** `dotnet run -- --server --web` visar en statisk sida på localhost; befintliga
tester är gröna; inga ändringar i telnet/SSH-beteende.

### Fas 1 — Backend: sessioner, auth, protokoll (6 dagar)

**Mål:** en klient kan registrera sig, logga in och spela över WebSocket med samma regler
som telnet.

- [x] Refaktorera `CompleteLoginAsync`/`SetupPlayerInWorldAsync` till `ISession`; skydda
      terminal-specifika delar; telnet/SSH-regressionstester.
- [x] Dela ut kontoskapande/registrering från `HandleCreatePlayerAsync` till en gemensam
      metod som anropar `PlayerAuthenticator`/`PlayerAccountService`.
- [x] `WebSettings` + validering + `appsettings.json`-sektion + CLI `--web`/`--web-port`.
- [x] `WebSessionStore` med slumpade tokens, hashning, TTL, max per konto, städning.
- [x] `WebAuthEndpoints`: register, login, logout, session; cookies, `Origin`, throttling,
      `AuthHashGate`, rate limits, generiska fel.
- [x] `WebSession : ISession` + `WebConnection` (inputkö, bounded outputkanal, ping/pong,
      close-koder) + `WebGateway` (static files, `/ws` upgrade, connection cap, headers).
- [x] `WebProtocol` DTO:er och JSON-konventioner; `/api/commands`.
- [x] `ISession.SupportsInteractiveEditor` (default true; `WebSession` false) och hint i
      `TextEditor`.
- [x] `WebStateBuilder` (rum via `RoomView`, spelare via `IPlayer`, inventory, strid,
      karta-grund) + `WebStatePublisher` (throttling, hash-jämförelse, revision).
- [x] Integrationstester med riktig Kestrel + `ClientWebSocket`; enhetstester för
      store/protocol/state/settings; säkerhetstester för cookies/origin/limits.

**Status 2026-12-21:** Fas 1 är byggd. Avvikelser och tillägg mot avsnitt 3–4:

- Nytt meddelande från servern: `{"type":"input_mode","secret":true|false}`. Klienten döljer då
  raden (kommandot `password`).
- Ett ändrat lösenord eller en ban stänger sessionen vid nästa anslutning (kod 4001/4003).
- Publiceringen av tillstånd ligger i `GameServer.Web.cs`, inte i en egen `WebStatePublisher`.
- `state` har `room`, `player`, `combat` och `map`. `map` är rummen spelaren stått i under
  anslutningen (sparas inte; kommer i Fas 3). `xpNext`, `social` och `serverTime` skickas inte än.
- `/api/commands` listar kommandoregistret, inte rummets lokala kommandon.
- `Web.Debug` finns inte. Ping/pong på protokollnivå sköts av Kestrel (25 s, 60 s).
- CSP sätts som header med hash av startskriptet i `index.html`.

**Klart när:** ett litet testskript kan registrera sig, logga in, öppna WS, skicka `look`
och få `output` + `state`; `dotnet test` är grönt; telnet/SSH fungerar oförändrat;
`RoomView`-tester bekräftar att dolda utgångar inte läcker.

### Fas 2 — Player-MVP och designsystem (10 dagar)

**Mål:** en ny spelare kan spela JitRealm på mobil och desktop med den snygga klienten.

**Status 2026-12-22 (inte committat; ännu inte granskat av en människa i webbläsare):**
byggt är tokens och tre teman, landning med inloggning och registrering, anslutning med
återanslutning, transcript med ANSI, kommandorad med förslag och historik, sidopaneler med
åtgärder på personer och föremål, flykt i strid, karta över besökta rum, kommandopalett
(Ctrl+K), välkomstkort, inställningar (tema, textstorlek, tidsstämplar), mobilanpassning
(synlig vyhöjd, safe areas), `/design`-galleri (bara i utvecklingsläge), `npm run design:lint`
(i CI) och `web/docs/design-review.md`. De tre typsnitten är installerade och självhostade. PWA är
byggd (service worker, manifest, ikoner, offlinesida, installationsknapp). Playwright E2E och axe finns (`npm run e2e` i `web/`; egen testserver med egna mappar;
17 tester gröna 2026-12-22; skärmbilder för granskning sparas i `web/test-results/screens`) men
körs ännu inte i CI. Lighthouse (mobil) körs med `npm run lighthouse` och håller budgeten
(2026-12-22: landning 100/100/100/100, spel 94/100/100/100 för prestanda, tillgänglighet, bästa
metoder och SEO). Kvar: OG-bild, visuella snapshots (jämförelse), E2E och Lighthouse i CI och att
projektägaren signerar designgranskningen.

- [x] `app.css`: tokens, tre teman (Daylight/Dusk/High contrast), typografi, fokus,
      reduced motion; `/design`-galleri (dev).
      *Byggt. Temana är numera fem: Dark Blue (förvalt), System, Daylight, Dusk och High contrast.*
- [ ] Landing (enbart formuläret för inloggning och konto, sedan 2027-01-02), login, register, copy och OG-bild.
      *Byggt utom OG-bilden, som saknas.*
- [x] `connection.ts` (WS, reconnect/backoff, ping, close-hantering), `gameStore` (state,
      revision, transcript-ringbuffer), `session`-store.
      *Byggt; anslutningen och tillståndet ligger i `game.svelte.ts` i stället för i två filer.*
- [x] `ansi.ts` med temamappning + tester; `Transcript`/`TranscriptLine`/`RoomPostmark`
      (live-region, auto-scroll-pin, "new messages", radgräns).
      *Byggt; rummets märke ritas i `Transcript.svelte`.*
- [x] `GameShell` med responsiva layouter: desktop 3 kolumner, tablet 2, mobil 1 +
      bottom sheets; `TopBar`, `ExitChips`, `Composer`, `CompletionList`,
      `CommandPalette`.
      *Byggt i `routes/play/+page.svelte`. På mobil är panelerna lådor från sidan, inte bottom sheets.*
- [x] `CharacterSheet`, `InventorySheet`, `PeoplePanel`/`PersonCard`, enkel `MapSheet`
      (nuvarande rum + grannar/utgångar), `CombatBanner` (grund), `ReconnectBanner`,
      `SettingsSheet` (tema, textstorlek, tidsstämpel, utloggning).
      *Byggt, under andra namn (`CharacterPanel`, `Inventory`, `RoomPanel`).*
- [x] Första-run-välkomstkort (från `Newcomer`/välkomsttext) och tom-state.
      *Byggt (`WelcomeCard`).*
- [x] PWA: manifest, ikoner, service worker (app-skal), offline-sida, installationsknapp.
      Byggd 2026-12-22 efter beslut att webbklienten är huvudklienten (PWA struks kort samma dag
      och återinfördes). Knappen "Install app" finns på startsidan och i Settings. `/api` och `/ws`
      cachas aldrig. E2E-test i `web/e2e/pwa.spec.ts`.
- [ ] Mobil-polish: visualViewport, safe areas, 44 px, tangentbordsbeteende, iOS/Android-
      test; tillgänglighetspass (fokus, ARIA, kontrast).
      *Byggt och provat på en telefon 2027-01-02. Kvar: prov på både iOS och Android.*
- [x] Playwright E2E för registrering → spela → utgång → utloggning + återanslutning;
      axe; visuella snapshots; Lighthouse-budget.
      *Byggt: 60 tester gröna och Lighthouse inom gränserna 2027-01-02. De körs lokalt, inte i CI.*
- [x] `npm run design:lint` (2.12) och signerad `web/docs/design-review.md` för desktop,
      mobil och båda temana.
      *Klart; granskningen signerad 2027-01-02.*

**Klart när:** MVP-flödet fungerar på mobil och desktop; alla E2E-, a11y- och
enhetstester gröna; Lighthouse-budget uppfylld; en ny spelare kan utan instruktioner
registrera sig, röra sig och prata med en NPC.

### Fas 3 — Berättelse, socialt, karta och polish (6 dagar)

**Mål:** klienten lyfter fram spelets sociala och berättelsemässiga styrkor.

- [ ] Full `MapSheet`: SVG-karta från `RoomMap` + besökta rum (persistens i player state
      eller lokal cache; besluta), klickbara grannrum, textuell fallback.
      *Kartan över besökta rum och textlistan är byggda. Besökta rum sparas på spelarens konto sedan 2027-01-02. Kvar: rummen går inte att klicka på.*
- [ ] `SocialSheet`: who/vänner/grupp/brev/rykte via state + kommandon; olästa brev-notis.
      *Vänner, grupp, who och rykte finns i `RoomPanel`. Kvar: brev och notis om olästa.*
- [ ] `JournalSheet`-skal (feature-flagga; visar quests när `quest`-data finns; annars
      dold) — förbered protokollfält `journal` i state.
      *Inte byggt.*
- [ ] `CombatBanner`-polish: HP-barer, "Consider", "Flee", tillgänglighetsannonsering.
      *HP-bar, Consider och Flee är byggda. Kvar: bannern annonseras inte för skärmläsare (stridens text läses upp i textflödet).*
- [x] Personkort: pose/AFK/rykte (om state har det), "Talk"/"Give"/"Look"-genvägar.
      *Byggt: servern skickar en notering per person, och knapparna Look, Talk och Give finns.*
- [ ] Inställningar kompletta (språk en/sv när översättning finns, textstorlek, teman,
      animering, tidsstämplar, transcript-sparning).
      *Tema, textstorlek och tidsstämplar är byggda. Kvar: språkval, animering och att spara texten.*
- [x] Copy-pass enligt 2.12: alla strängar, tomma lägen och felmeddelanden; `npm run
      design:lint` grön; svensk översättning av UI (valfritt i Fas 3, annars Fas 4).
      *`design:lint` är grön, texterna är godkända i designgranskningen och `sv.ts` finns.*
- [ ] Tillgänglighetsrevision med NVDA/VoiceOver; tangentbordsgenomgång; 200 % zoom.
      *axe är grönt och scenen testad med tangentbord. Kvar: NVDA/VoiceOver och 200 % zoom.*
- [x] Prestanda-pass: transcript-virtualisering, bundle-analys, bilder/typsnitt.
      *Löst utan virtualisering: sidan visar de senaste 400 raderna. Storlekar mätta, Lighthouse inom gränserna.*

**Klart när:** karta, personer, sociala ytor och inställningar fungerar; inga allvarliga
a11y-brott; prestandabudget hålls; manuell testmatris för webbläsare/mobil är ifylld.

### Fas 4 — Wizard, delning och tillväxt (6 dagar)

**Mål:** wizards kan arbeta i webbläsaren och klienten hjälper nya spelare att stanna.

- [ ] `WebWizardEndpoints` + `WizardWorkspace` (filträd, CodeMirror 6 lazy, spara med
      konfliktkontroll, kompileringsfel, reload); säkerhetstester för traversal.
      *Inte byggt.*
- [ ] `SharePostcard` (canvas, PNG, opt-in, dölj namn) + OG-bild.
      *Inte byggt.*
- [ ] Första-run-guiden: 3 steg (prata, gå, plocka upp), "What can I do now?"-panel
      (hjälptext), mini-karta; koppla till befintlig `Newcomer`/`HelpTopics`.
      *Välkomstkort, minikarta och `guide` i menyn finns. Kvar: de tre stegen och panelen.*
- [ ] (Valfritt) Web Push för brev/återkomsthooks: service worker, VAPID-nycklar i
      konfiguration, prenumerationer i kontofilen (opt-in, kan stängas av); endast om
      beslutet är ja — annars skjuts det till en senare fas.
      *Inte byggt.*
- [ ] (Valfritt) Svensk UI-översättning (`sv.ts`) och språkväxlare.
      *`sv.ts` finns. Kvar: språkväxlaren.*
- [ ] Dokumentation: README-avsnitt, `SECURITY.md`, `docs/`-uppdateringar, driftguide.
      *README och `SECURITY.md` är uppdaterade. Kvar: driftguide.*

**Klart när:** wizardflödet fungerar end-to-end med tester; postkort och första-run-guide
är klara; dokumentationen är uppdaterad.

### Fas 5 — Härdning och release (4 dagar)

**Mål:** säkert, stabilt och dokumenterat att köra mot internet.

- [ ] Säkerhetsgenomgång enligt 6.2–6.3 (headers, TLS, cookies, CSP, rate limits,
      traversal, XSS, loggar); åtgärda fynd.
      *Inte avgjord i genomgången 2027-01-02, som bara gällde funktioner.*
- [ ] Last-/soaktest (100–200 WS-klienter, långsam klient, 10 min/24 h); justera limits.
      *Inget sådant test finns.*
- [ ] Manuell QA-matris: Chrome/Firefox/Safari/Edge, iOS Safari, Android Chrome,
      tangentbord, skärmläsare, offline/återanslutning, proxy/TLS.
      *Inte gjord.*
- [ ] Driftsättningsguide (Caddy/nginx-exempel, certifikat, backups, `Web.Enabled`,
      brandvägg, loggrotation).
      *Ingen guide finns i repot. Driftsättningen själv sköts av `deploy.yml`.*
- [ ] Slutlig dokumentations- och versionsuppdatering (`0.30` eller nästa version),
      `ROADMAP.md`, `CHANGELOG` om sådan finns.
      *`ROADMAP.md` är uppdaterad. Kvar: versionen.*
- [ ] Demo för världsbyggare: registrera en ny spelare live på mobil.
      *Inte gjord.*

**Klart när:** releasechecklistan är signerad; inga kända höga/medelhöga säkerhetsfynd;
webbklienten är tillgänglig via HTTPS och telnet/SSH är oförändrade.

### Fas 6 — Konton med e-postadress

Tillagd 2027-01-02. **Krav från Mats:** det ska finnas ett fungerande flöde för nya spelare. Man loggar
in med sin e-postadress, inte med spelarnamnet. Den som skapar ett konto får ett bekräftelsemail med
en länk som man måste klicka på.

**Status 2027-01-02:** flödet är byggt och testat lokalt, med mail skrivna till fil. Inget mail har skickats
på riktigt än. Kvar är det som kräver nyckeln från mailtjänsten: DKIM, prov hos Gmail, Outlook och iCloud,
och inställningarna på testservern.

**Läget före fasen:** man registrerar sig och loggar in med spelarnamn och lösenord, och kontot kan användas
direkt. Kontofilen (`players/<bokstav>/<namn>.json`) har ingen adress, servern kan inte skicka mail och
det går inte att återställa ett glömt lösenord.

**Flödet:**

1. Den nya spelaren fyller i e-postadress, lösenord och spelarnamn. Namnet är det som syns i spelet.
2. Sidan säger "Check your email". Svaret är detsamma även om adressen redan har ett konto, så att ingen
   kan ta reda på vilka som spelar. Ägaren till adressen får då i stället ett mail om att kontot finns.
3. Länken i mailet öppnar en sida med en bekräftelseknapp. Det är knappen som bekräftar, eftersom en del
   mailprogram öppnar länkar på egen hand.
4. Kontot är klart och spelaren loggas in. Innan dess går det inte att spela.

**Att bygga:**

- [x] E-postadress på kontot: unik, jämförs utan skillnad på stora och små bokstäver, och kan slås upp
      utan att alla kontofiler läses.
- [x] Mailutskick från servern bakom ett gränssnitt, med inställningar och hemlig nyckel i miljövariabel.
      Lokalt och i tester skickas inget på riktigt.
- [x] Väntande registreringar: engångslänk som gäller i 24 timmar, där bara länkens hash sparas. Namnet är
      reserverat så länge, och det som inte bekräftas städas bort.
- [x] Registrering, bekräftelsesida och "skicka mailet igen" i webbklienten, med texter i `en.ts` och `sv.ts`.
- [x] Inloggning med e-postadress och lösenord i webbklienten. Spärren mot upprepade försök gäller adressen.
- [x] Samma inloggning över telnet och SSH, även med SSH-nyckel. Att skapa konto där tas bort.
- [x] Verktyg och tester som loggar in med namn, bland annat `tools/llmbot`, ses över.
- [x] Glömt lösenord: mail med engångslänk. Ett nytt lösenord avslutar gamla inloggningar.
- [x] Byta e-postadress: den nya adressen måste bekräftas, och den gamla får besked.
- [x] Befintliga konton får en adress (se beslut 2).
- [x] Gränser för antal mail per adress, per IP och per dygn, så att servern inte kan användas för skräppost.
      Tjänsten delas med GothiaAI, så missbruk här skulle drabba även deras mail.
- [x] E-postadressen visas aldrig för andra spelare, NPC:er eller språkmodellen, och skrivs inte i loggar.
- [ ] Domänen inställd för utskick: `gothiaai.se` har redan SPF för tjänsten och DMARC; DKIM kontrolleras. Mailet provat hos Gmail, Outlook och iCloud.
- [ ] Integritetstext som nämner adressen, och ett sätt att få sitt konto raderat.
      *Byggt (sidorna `/privacy` och `/account`). Öppen tills Mats har läst texten; den behöver också säga vem
      som ansvarar för uppgifterna och hur man når den personen.*
- [x] Tester för hela flödet, utgången och återanvänd länk, upptagen adress och upptaget namn. README och
      `SECURITY.md` uppdaterade.

**Beslut (Mats, 2027-01-02):**

| Nr | Fråga | Beslut |
|---|---|---|
| 1 | Hur loggar man in över telnet och SSH? | Med e-postadressen, precis som i webbklienten |
| 2 | Vad händer med konton som redan finns? | De loggar in med namnet en sista gång och får då ange och bekräfta en adress |
| 3 | Får man skapa konto över telnet och SSH? | Nej, bara i webbklienten, där adressen kan bekräftas |
| 4 | Vilken tjänst skickar mailen, och från vilken adress? | Samma som GothiaAI: Scaleway Transactional Email, över SMTP med STARTTLS. Spelet får en egen nyckel. Avsändare: `jitrealm@gothiaai.se` |
| 5 | Hur många spelare per adress? | En |

**Följder av besluten:**

- SSH: adressen är användarnamnet, `ssh namn@example.com@server` eller `ssh -l namn@example.com server`.
  Det gäller även inloggning med SSH-nyckel.
- Telnet är avstängt sedan 2027-01-02 (Mats beslut), eftersom det är okrypterat. För spelare gäller alltså
  SSH och webbklienten. Den som slår på telnet för lokala verktyg får samma fråga om e-postadress.
- `ssh new@server` och valet att skapa konto i telnet tas bort och ersätts av en hänvisning till webbklienten.

**Val under bygget (2027-01-02):**

- En server som andra når men som inte kan skicka mail tar inga nya spelare, och spelare utan adress
  fortsätter att logga in med namnet. En push till testservern låser alltså inte ut någon.
- Ny adress för en spelare som redan finns bekräftas med länken **och** lösenordet, så att en felskriven
  adress inte ger spelaren till en främling.
- Gränser per dygn: 5 mail till en adress, 20 begärda från en nätverksadress, 200 totalt.
- `--set-email <spelare> <adress>` ger en spelare en adress utan mail, för den som driver servern.
- Trollkarlars konton raderas för hand. Mailen är på engelska.

**Klart när:** en ny person kan skapa ett konto på testservern, bekräfta det från mailet på sin telefon,
logga in med e-postadressen (även över SSH) och återställa sitt lösenord, utan hjälp.

**Ordning:** fasen behövs innan registreringen öppnas för alla. Provveckan med inbjudna spelare kan gå före.

### 8.1 Tidslinje och beroenden

| Fas | Arbetdagar | Beroende av | Kan parallelliseras med |
|---|---|---|---|
| 0 Beslut/skelett | 2 | — | designskisser |
| 1 Backend | 6 | Fas 0 | designkomponenter i `/design` |
| 2 Player-MVP | 10 | Fas 1 | copy, ikoner, tester |
| 3 Story/socialt/karta | 6 | Fas 2 | svensk översättning |
| 4 Wizard/delning/tillväxt | 6 | Fas 2 (Fas 1 för API) | dokumentation |
| 5 Härdning/release | 4 | Fas 2–4 | — |
| 6 Konton med e-post | inte uppskattad | Fas 1–2 och besluten i fasen | Fas 3–5 |

**MVP (Fas 0–2):** 16–20 arbetdagar (~3–4 veckor för en utvecklare).
**Hela planen:** 30–40 arbetdagar (~6–8 veckor), förutsatt att inget oförutsett inträffar.

### 8.2 Kritiska vägval under arbetet

- `SetupPlayerInWorldAsync`-refaktoreringen måste göras först; den påverkar alla
  transports och kräver regressionstester för telnet/SSH innan webben kopplas in.
- `WebStateBuilder` ska byggas mot `RoomView` direkt — inte genom att tolka `look`-text.
- Protokollet fryses i version 1 efter Fas 1; tillägg ska vara bakåtkompatibla (nya
  fält/typer, aldrig ändra betydelsen av befintliga).

---

## 9. Risker och öppna beslut

### 9.1 Risker

| Risk | Sannolikhet | Påverkan | Motåtgärd |
|---|---|---|---|
| Refaktoreringen av inloggning/`SetupPlayerInWorldAsync` bryter telnet/SSH | Medel | Hög | Gör refaktoreringen i Fas 1 med befintliga + nya regressionstester innan webbsessionen kopplas på; små commits. |
| ANSI-/textrendering blir fel eller långsam | Medel | Medel | Egen liten parser med god testtäckning; batchning per frame; DOM-radgräns; visuella snapshots. |
| Trådlåsning/datakapplöpning mellan Kestrel-trådar och spelloopen | Medel | Hög | All världsåtkomst i spelloopen; endast trådsäkra köer/register i HTTP-lagret; integrationstester med samtidiga anslutningar; kodgranskning av varje anrop in i `WorldState`. |
| Säkerhetsincident via auth/XSS/DoS | Låg–medel | Hög | Kontroller i 6.2, tester i 6.3, manuell pentest, CSP utan unsafe, rate limits/hash-gate, granskning före release. |
| Långsam klient/resursutmattning | Medel | Medel | Bounded köer, ping-timeout, max anslutningar, close 1013; lasttest. |
| Mobil tangentbord/scroll buggar (iOS Safari) | Hög | Medel | Test på riktiga enheter tidigt i Fas 2; `dvh`/`visualViewport`/safe-area; enkel layout. |
| Omfångsväxt (wizard, push, journal, svensk UI) | Hög | Medel | Fasindelning med tydliga "Klart när"; valfria punkter markerade; MVP är Fas 0–2. |
| Designen känns generisk eller får AI-tells | Medel | Medel | Fast designriktning (Postmark), förbudslista och lint i 2.12, `/design`-galleri, visuella snapshots, mänsklig sign-off per fas. |
| Byggstorlek/prestanda (CodeMirror, typsnitt) | Låg–medel | Låg–medel | Lazy chunks, subsetting, budget i CI; CodeMirror endast för wizards. |
| Beroendekedja/npm-säkerhet | Medel | Medel | Låst lockfile, `npm ci`, minimala beroenden, `npm audit`, inga CDN:er. |
| Wizard-API:et blir en väg runt sandboxen | Låg | Hög | Endast betrodda wizardkonton; `WizardFilesystem`-kontroll + realpath + filtyper/storlek; tester för traversal; dokumentera i `SECURITY.md`. |
| Postgres saknas i CI/dev | Hög | Låg | Webbtester kräver inte minne/Postgres; befintliga DB-tester förblir skippade utan databas. |

### 9.2 Öppna beslut (rekommenderade förslag)

| Fråga | Rekommendation | Alternativ |
|---|---|---|
| Produktnamn/klientnamn | **Millbrook** som arbetsnamn tills ett bättre finns; webbplatsen heter JitRealm | Annat namn, t.ex. "JitRealm Companion" |
| Frontendstack | SvelteKit 3 + Svelte 5 + TS (som äldre plan) | React/Next, Blazor |
| Hosting | Samma process, Kestrel + statisk SPA | Separat gateway |
| Standardtema | Följer systemets `prefers-color-scheme`; Daylight om systemet inte anger något | Alltid mörkt (Dusk) |
| `Web.Enabled` default | `false` (opt-in) | `true` när `--web` ges (samma) |
| Webbregistrering (ersätts av fas 6, 2027-01-02) | Tillåten med 3/h/IP (samma som SSH) | Stängd; endast admin skapar konton |
| Sessioner vid omstart | Töms (in-memory) | Persistent i fil/DB (senare) |
| Push-notiser | Utanför MVP; beslut i Fas 4 | Redan i MVP |
| Svensk UI i MVP | Nej (engelska först, `sv.ts` förbereds) | Ja, Fas 3 |
| Publik koppling till sociala system | Fas 3 (who/grupp/brev), journal när quest-data finns | Allt i MVP |
| Wizard-editor på mobil | Läsbar, redigering rekommenderas på desktop | Full redigering överallt |

---

## 10. Acceptanskriterier och definition of done

**MVP (Fas 0–2) är klar när:**

- [ ] En ny spelare kan på mobil (390×844) öppna landningssidan, skapa konto, bli
      inloggad och utföra `look`, gå genom en utgång och säga något — utan att läsa
      README och utan att installera något.
      *Registrering och gång är testade i mobilstorlek (360 × 800). Kvar: hela vägen med en ny spelare på en riktig telefon.*
- [ ] Alla kommandon som fungerar i telnet fungerar via webben (samma `CommandRegistry`),
      utom wizard-`edit` som ger en tydlig hint; `ledit` fungerar.
      *Samma register, och hänvisningen från `edit` är testad. Kvar: prova `ledit` i webbklienten.*
- [x] Webbklienten visar rum, utgångar, personer, HP/XP, inventory/utrustning, strid
      (grund) och karta (grund) från serverns state; dolda utgångar förekommer aldrig i
      state eller DOM.
      *Testat, även att dolda utgångar inte skickas.*
- [x] Inloggning/registrering använder `PlayerAuthenticator`/`PlayerAccountService`;
      inga parallella auth-regler; cookies är HttpOnly/SameSite/Secure (i prod);
      `Origin` och rate limits testade.
      *Testat i `WebServerTests`.*
- [x] `dotnet test JitRealm.Tests` (befintliga + nya tester) och `npm test` + Playwright-
      E2E är gröna; axe ger inga allvarliga brott; Lighthouse-budget enligt 5.8.
      *Grönt 2027-01-02.*
- [x] Telnet och SSH fungerar oförändrat (regressionstester).
      *Deras tester är gröna.*
- [ ] Inga kända höga säkerhetsfynd; `SECURITY.md` uppdaterad med webbavsnittet.
      *Inte avgjord i genomgången 2027-01-02. Webbavsnittet i `SECURITY.md` finns.*
- [x] `dotnet run -- --server --web` startar allt utan manuella steg; `dotnet publish`
      innehåller `web/build` och fungerar på en ren maskin.
      *`npm run build` i `web/` körs en gång först. Publiceringen används av testservern.*
- [x] Klientsidan innehåller ingen spelogik och inga hårdkodade hemligheter; hela appen
      laddar utan externa nätverksanrop (förutom samma-origin API/WS).
      *CSP tillåter bara den egna servern.*
- [x] Inga AI-tells: `npm run design:lint` ger noll träffar; inga förbjudna typsnitt,
      token-namn, gradienter eller glasmorfism; UI-copy innehåller inga em-streck,
      ellipser, utropstecken eller buzzwords (2.12); `web/docs/design-review.md` är
      signerad för desktop och mobil i Daylight och Dusk.
      *Lint grön, granskningen signerad 2027-01-02.*
- [x] Landningssidan visar ett riktigt utdrag ur spelet och auth-formuläret, utan
      marketing-hero, funktionskort, badges eller påhittade siffror.
      *Byggt.*

**Hela planen är klar när** även Fas 3–6-kriterierna är uppfyllda: karta, sociala ytor,
inställningar, wizard-arbetsyta, delning, första-run-guide, lasttest, manuell
tillgänglighets- och webbläsarmatris samt driftsättningsguide.

---

## 11. Bilagor

### Bilaga A — Exempel: start och proxy

```bash
# Utveckling (webb på http://localhost:8080, Vite på 5173 med proxy)
dotnet run -- --server --web
cd web && npm run dev

# Produktion (efter npm run build i web/)
dotnet run -- --server --web --web-port 8080
```

```caddyfile
# Caddy: automatisk TLS och proxy till JitRealm (Kestrel på loopback)
millbrook.example.com {
    encode zstd gzip
    reverse_proxy 127.0.0.1:8080
}
```

Vid proxy: `Web.BehindProxy=true`, `Web.TrustedProxies=["127.0.0.1", "::1"]`,
`Web.BindAddress="127.0.0.1"`. Kontrollera att `X-Forwarded-Proto` blir `https` så att
cookien får `Secure`.

### Bilaga B — Vad som ändras jämfört med `WEB_FRONTEND_PLAN.md`

| Gammal skiss | Denna plan |
|---|---|
| `IsWizard` lästes från `IPlayer`/spelarstate | Läses från kontot via `PlayerAccountData.IsWizard` → `session.IsWizard`; aldrig från klienten. |
| Auth accepterade bara `{name}` | Riktig auth med lösenord via `PlayerAuthenticator`, cookies, throttling, bans, registreringsgräns. |
| `HttpListener` på port 8080 | Kestrel in-process (`Microsoft.AspNetCore.App`), samma process som `GameServer`. |
| Egen `MessageHandler`/`FileOperations` som skriver filer | Återanvänder `CommandRegistry`, `RoomView`, `WizardFilesystem.ResolvePath`, `AtomicFile`. |
| Routing via `MudContext`/`MessageQueue` | `WebSession : ISession` i samma `SessionManager` och spelloop; ingen egen världsaccess. |
| xterm.js + Monaco + svelte-splitpanes | DOM-baserad ANSI-transcript, egen design, CodeMirror 6 (lazy) endast för wizard. |
| `WebGameServer` poll-loop | Befintlig `GameServer.RunAsync`-loop; tömmer login-kö och publicerar state. |
| Sprintar 1–5, 6 veckor | Faser 0–5 med MVP i Fas 0–2 (~3–4 veckor), helhet ~6–8 veckor. |
| Ingen tydlig hotmodell/limits | Hotmodell, CSP, cookies, rate limits, hash-gate, bounded köer, lasttest. |

### Bilaga C — Dokumentation att uppdatera

- `README.md`: webbklientens snabbstart, skärmdumpar, `--web`, länk till denna plan och
  till `player_growth_ideas_2026-12-17.md`.
- `SECURITY.md`: webbavsnitt enligt 6.4.
- `CLAUDE.md`: ny sektion om webbklienten (arkitektur, config, testkommandon) när Fas 1–2
  är klara.
- `docs/ROADMAP.md`: markera webbklienten som pågående/klar.
- `docs/WEB_FRONTEND_PLAN.md`: lägg en notis överst om att denna plan ersätter den.
- `web/README.md`: utveckling, bygge, test, designsystem, tillgänglighetschecklista.

### Bilaga D — Referenser

- `docs/player_growth_ideas_2026-12-17.md` — varför webb-/mobilklienten är prioritet 1.
- `docs/WEB_FRONTEND_PLAN.md` — äldre skiss (ersatt där den krockar).
- `SECURITY.md` — hotmodell och rapportväg.
- `CLAUDE.md` — arkitektur, kommandon, konfiguration.
- `Mud/Network/ISession.cs`, `Mud/Network/GameServer*.cs`, `Mud/Network/SessionManager.cs`,
  `Mud/Network/TelnetSession.cs`, `Mud/Network/Ssh/SshListener.cs`,
  `Mud/Network/Ssh/SshTransport.cs`, `Mud/RoomView.cs`, `Mud/Players/PlayerAuthenticator.cs`,
  `Mud/Players/PlayerAccountService.cs`, `Mud/WorldState.cs` (`MapFor`),
  `Mud/Commands/Wizard/WizardFilesystem.cs`, `Mud/Persistence/AtomicFile.cs`.
- `docs/plan_commands_alias_follow_brief_afk_2026-12-18.md`,
  `docs/plan_npc_attention_2026-12-20.md`, `docs/plan_npc_awareness_2026-12-17.md` —
  kommande sociala/upplevelsemässiga funktioner som klienten ska kunna visa.
- WCAG 2.2 AA, OWASP ASVS (relevanta kapitel för auth/session/input), OWASP WebSocket
  Security Cheat Sheet.

---

*Planen är ett underlag för beslut och implementation. Inga kodändringar har gjorts i
samband med att den skrevs.*

