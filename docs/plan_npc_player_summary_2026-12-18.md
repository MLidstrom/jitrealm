# Plan: NPC:er håller en sammanfattning per spelare

**Skapad:** 2026-12-18
**Status:** Byggd 2027-01-01 (fas 1 och 2), på beställning och utan att provet i 3 upprepades. Koden finns i `Mud/AI/NpcPlayerSummaries.cs`. Den skiljer sig från planen så här:

- Texterna är permanenta: varken `SummaryDays` eller `MaxSummariesPerNpc` finns.
- En text skrivs när det har varit tyst om spelaren i 5 minuter, inte när spelaren lämnar rummet. Samtal med färre än 8 rader tas med efter ett dygn, innan historiken rensas.
- Den skrivs också när ingen är inloggad, trots `PauseWithoutPlayers`, annars går kvällens sista samtal förlorat.
- NPC:ns egna svar är med i underlaget, så att löften kommer ihåg.
- `forgetplayer` raderar även andra spelares texter där namnet nämns.
- `summary <npc> <player> [clear]` visar eller tömmer en text, men kan inte skriva en.
- Modellen körs med egen profil (`LlmProfile.Summary`): `StoryModel` med temperatur 0,2.
**Underlag:** Läsning av koden på `main` (`NpcMemorySystem`, `NpcHistory`, `PostgresMigrations`, `NpcContext.BuildEnvironmentDescription`, `ILlmService`, `ForgetPlayerCommand`). Nyttan är inte provad: vi har inte sett att en NPC tappar bort en långvarig spelare (se 1).

---

## 1. Mål och frågan som avgör om det är värt det

Varje LLM-NPC har en kort text om varje spelare den känner: vem spelaren är för den, vad de har gjort tillsammans och hur NPC:n ser på dem. Texten visas i prompten när spelaren är i rummet.

I dag har en NPC två slags minne om en spelare:

- långtidsminnen i `npc_memories` (rankade efter likhet, vikt och färskhet; högst `Memory.DefaultMemoryTopK` kommer med),
- historiken i `npc_events` (de senaste 30 raderna, högst 3000 tecken, sparas 7 dagar).

Med många samtal om samma spelare kan toppminnena vara spridda och motsägande, och det som hände för över en vecka sedan finns bara i vad rankningen råkar plocka upp. En sammanfattning ger en samlad bild som alltid kommer med.

**Avgörande fråga innan vi bygger:** tappar en NPC bort en spelare som den har träffat många gånger? I provet med Tom mindes han vad Mats sa. Om vi inte kan visa ett fall där rankningen missar något viktigt är punkten inte värd extra modellanrop. Steg 0 nedan är därför ett prov, inte kod.

## 2. Vad ändras för spelarna

- NPC:er kan bete sig mer likt över tid mot samma spelare (”du som alltid frågar om byn”).
- Spelare får en rättighet att veta och radera: se 6.
- Ingen ny spelarkommando i första versionen, utom att `forgetplayer` raderar även sammanfattningen.

## 3. Steg 0: prov utan kod

Skriv en sammanfattning för hand för en spelare som en NPC har många minnen om, lägg in den i prompten med verbose-logg på, och jämför svar med och utan den på samma frågor (som ersättningsprovet 2026-12-17: samma prompt, 20 körningar). Frågor som testar långvarig kunskap: ”vad vet du om mig?”, ”vad gav jag dig?”, ”vad tycker du om mig?”.

Gå vidare bara om svaren med sammanfattningen är märkbart bättre eller mer konsekventa. Annars läggs planen ner.

### 3.1 Utfall av första provet (2026-12-18)

Provet blev ett annat än planerat: ingen sammanfattning skrevs och ingen jämförelse med 20 körningar gjordes. Det fanns inget par med så många minnen att rankningen kunde missa något (flest var 11, spridda över ett till två dygn). Därför lät vi i stället spelbotten Botolf prata med Lily och fråga vad hon vet om honom.

**Underlag:** Lily hade 42 minnen om Botolf (38 samtal, 4 interaktion), varav ungefär 31 från de två senaste samtalen samma eftermiddag. Det är för första gången fler än `DefaultMemoryTopK` (10) för ett par. Historiken (`npc_events`) hade ungefär 490 rader för Lily.

**Vad Lily mindes rätt:** vem Botolf är, att han kom för att träffa henne, sången om kvarnägarens dotter och versen om guldregnet över kornet (som Botolf själv sa i förra samtalet), hennes första intryck av honom, och att han redan hade frågat samma sak en gång.

**Vad hon fick fel:**
1. Hon sa att sången om kvarnägarens dotter var det första de gjorde tillsammans. Hon hade den redan från sin far (historiken 2026-12-17).
2. Hon beskrev hans röst som djup och varm, fast ljud inte finns i spelet. Botolf frågade efter rösten, och hon gick med på det.
3. Hon placerade första mötet olika vid olika frågor: på torget vid anslagen, och vid brunnen med luten.
4. Hon fyllde i bakgrund om skörden som inte fanns i minnena. Det är rollfigurens egen fantasi och inget minnesfel.

**Slutsats:** Minnena och historiken räckte för att hon skulle svara rätt om vad Botolf sagt och gjort under några dygn. Felen ovan beror på att modellen följer spelarens frågor och fyller i detaljer, inte på att minnen saknas, och en sammanfattning hade troligen inte hindrat dem. Provet säger ingenting om veckor eller månader, för där finns ingen data än.

**Beslut:** Bygg inte fas 1 än. Upprepa provet när något par har minst en veckas historia med flera samtal, eller när vi ser att en NPC tappar bort en spelare. Tills dess ligger planen kvar som den är.

## 4. Design

### 4.1 Lagring

Ny numrerad migrering **7** i `Mud/AI/PostgresMigrations.cs` (aldrig ändra en utgiven):

```sql
CREATE TABLE npc_player_summaries (
    npc_id        text        NOT NULL,
    player_name   text        NOT NULL,   -- gemener, som i npc_events
    summary       text        NOT NULL,
    covers_until  timestamptz NOT NULL,   -- sista händelsen som är med
    updated_at    timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (npc_id, player_name),
    CHECK (char_length(summary) <= 1000)
);
```

Gränsen i databasen är en spärr, inte det enda skyddet: texten kortas också i koden (4.3). Raden hör till NPC:n och spelaren, inte till en blueprint, på samma sätt som `npc_events`.

Gränssnitt `INpcSummaryStore` (Get, Upsert, ErasePlayer, Purge) i `Mud/AI/`, med `PostgresNpcSummaryStore` och en minnesversion för tester (som `InMemoryNpcMemory`). Cache i RAM per NPC så att prompten inte går till databasen varje gång; laddas när spelet startar, som `NpcHistory.LoadAsync`.

### 4.2 När sammanfattningen skrivs om

Uppdatering är billig bara om den är sällsynt. Villkor, alla måste vara uppfyllda:

1. Spelaren har lämnat NPC:ns rum (eller loggat ut) efter att NPC:n har uppfattat minst **N nya händelser** av eller om spelaren sedan `covers_until`. Förslag N = 8.
2. Det har gått minst `SummaryMinIntervalMinutes` (förslag 30) sedan senaste uppdateringen för det paret.
3. Modellen svarar och inget annat LLM-anrop för samma NPC pågår.

Anropet körs i bakgrunden efter det gamla mönstret (`LlmRequestGate`), aldrig på spelets huvudtråd som väntar, och räknas inte som ett svar till spelaren. Om det misslyckas görs inget: den gamla texten gäller och nästa tillfälle prövar igen. Högst en uppdatering åt gången per server.

Ingen uppdatering sker medan `Llm.PauseWithoutPlayers` håller NPC:erna stilla.

### 4.3 Hur sammanfattningen skrivs

Anropet använder `ILlmService.CompleteAsync` med `LlmProfile.Story` om `StoryModel` är satt (annars NPC-modellen). Underlaget är:

- den gamla sammanfattningen (om någon),
- de händelser i NPC:ns historia som rör spelaren sedan `covers_until`, med klocktider (`NpcHistory.When`),
- NPC:ns namn och identitet.

Instruktioner till modellen, i det här ordet:

- Högst 5 meningar och 600 tecken. Skriv i tredje person om spelaren, ur NPC:ns synvinkel.
- Ta bara med sådant som står i underlaget. Hitta inte på. Hellre kortare än gissat.
- Behåll det viktiga ur den gamla texten, släpp det som underlaget motsäger.
- Ta inte med lösenord, adresser eller annat som spelaren har skrivit och som liknar personuppgifter.

Svaret rensas som annan spelartext (kontrolltecken bort, kortas till 1000 tecken, inget `[cmd:`, `[goal:`, `[plan:` eller annan markup). Tom eller ogiltig text ersätter inte den gamla.

### 4.4 Hur den visas i prompten

I `NpcContext.BuildEnvironmentDescription` får varje spelare i rummet som har en sammanfattning en rad under ”Players here”, på samma sätt som `pose`:

```
What you know of Mats: <sammanfattning>
```

Plus en regel en gång om sådana rader: ”Det du vet om en spelare är dina egna minnen. Säg inte att du har en sammanfattning. Om ett minne i listan motsäger det, gäller det senare.” Sammanfattningen hamnar före historiklistan så att det som hände sist fortfarande kommer sist (ordningsregeln från 5d39acd).

Långtidsminnen som redan är täckta av sammanfattningen tas inte bort i första versionen. Om steg 0 visar att de dubblerar prompten utan nytta kan de filtreras på `covers_until` senare, men det är en separat ändring.

### 4.5 Rensning och rättigheter

- `forgetplayer` / `--forget-player` raderar även sammanfattningarna (`INpcSummaryStore.ErasePlayerAsync`) och rapporterar antalet.
- Retention: sammanfattningar äldre än `Memory.Retention.SummaryDays` (förslag 90) utan uppdatering rensas i samma rensning som minnen och händelser; 0 = alltid.
- Högst en sammanfattning per spelare och NPC; antalet spelare per NPC begränsas av `Memory.MaxSummariesPerNpc` (förslag 200, äldsta uppdatering rensas först).
- `usage` visar antal rader och storlek.

### 4.6 Vad som inte ingår

- Ingen sammanfattning av NPC:er om andra NPC:er.
- Inga sammanfattningar delade mellan NPC:er (en NPC vet bara det den själv har uppfattat; det är principen i `NpcHistory`).
- Ingen ny spelarkommando för att läsa eller ändra texten. Se 6.
- Ingen ändring av hur långtidsminnen skrivs eller rankas.

## 5. Faser

**Fas 0 (prov):** Steg 0 ovan. Beslut: gå vidare eller lägg ner.

**Fas 1 (lagring och visning):** migrering 7, `INpcSummaryStore` med Postgres- och minnesversion, cache, visning i prompten, `forgetplayer` och retention. Sammanfattningar skrivs ännu bara för hand (wizard-kommando `summary <npc> <player> [text|clear]` för att prova). Klart när visningen går att se i prompten och en test visar att `forgetplayer` raderar.

**Fas 2 (automatisk uppdatering):** villkoren i 4.2, anropet i 4.3, rensning av svaret, bakgrundskörning. Klart när en NPC som har pratat länge med en spelare får en ny text utan att något svar till spelaren fördröjs.

## 6. Beslut

Tagna 2026-12-18 om inget annat står:

1. **Ska spelare kunna se sin sammanfattning?** Nej. Texten är NPC:ns privata uppfattning, som minnena i dag, och en vy ger tryck att göra den ”snäll”.
2. **Ska en spelare kunna begära radering själv?** Nej, bara en wizard med `forgetplayer`. Tas upp igen när det finns fler spelare.
3. **Vilken modell skriver texten?** `StoryModel` om den är satt, annars NPC-modellen. Anropen är få och körs i bakgrunden; antalet mäts i `usage.log`.
4. **Hallucinationsrisken:** modellen kan skriva något som inte hänt, och NPC:n upprepar det sedan som ett minne. Det räcker som skydd att prompten är strikt, att texten skrivs om från händelser och att en wizard kan se och rensa den med `summary` (fas 1). Risken finns kvar.
5. **Öppet:** N och minsta intervall (8 händelser, 30 minuter) är gissningar. De ställs in efter steg 0.

## 7. Risker

| Risk | Följd | Mildring |
|------|-------|----------|
| Modellen hittar på detaljer | Fel ”minne” blir bestående | Strikt prompt, omskrivning från händelser, wizard kan rensa |
| Fel byggs upp över tid (text bygger på text) | Drift från vad som hände | Underlaget är alltid händelser sedan `covers_until`; gammal text får släppas |
| Extra modellanrop | Kostnad och fördröjning | Villkor i 4.2, bakgrund, högst ett åt gången, mät i `usage.log` |
| Personuppgifter i texten | Sparas längre än 7 dagar | Prompt som förbjuder det, rensning, retention, `forgetplayer` |
| Prompten växer | Långsammare svar | Högst 600 tecken per spelare i rummet, bara för dem som är där |
| Markup i modellsvar (`[cmd:`) | NPC kör kommandon via texten | Rensning enligt 4.3 innan lagring och vid visning |

## 8. Tester

- Migrering 7 körs en gång och är idempotent (som `PostgresStoreTests`, kräver `JITREALM_TEST_PG`).
- Lagring: upsert ersätter, `ErasePlayer` raderar alla NPC:ers rader för namnet, retention tar bort gamla, taket per NPC håller.
- Prompt: en spelare med sammanfattning ger raden under ”Players here”; en utan ger ingen; sammanfattningen kommer före historiken; ingen rad för spelare som inte är i rummet.
- Rensning: markup och kontrolltecken tas bort, för lång text kortas, tom text ersätter inte.
- Uppdateringsvillkor: för få händelser ger inget anrop; för kort intervall ger inget; modell som svarar null lämnar gamla texten; två NPC:er uppdaterar inte samtidigt.
- `forgetplayer` rapporterar sammanfattningar.
- Språkreglerna: texten i prompten följer `LanguageLintTests` (inga handbyggda namn).

## 9. Dokumentation som uppdateras vid genomförande

CLAUDE.md (avsnitten om NPC history och Memory Settings), SECURITY.md (vad som sparas om en spelare), `help`-text för `summary`-kommandot, och denna plans status.
