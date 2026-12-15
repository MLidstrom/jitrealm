# Plan: språkregler och namn i spelets text (2026-12-15)

Status: plan, inget byggt. Ägare: Mats. Skriven 2026-12-15.

## 1. Problemet

Spelare ser rader som

```
a young woman says: Bert! A body was just humming that dragon's tune…
a farmer nods toward the newcomer
a shopkeeper counts some coins, muttering softly.
a young woman arrives from the south.
```

Det som är fel:

1. **Obestämd artikel som subjekt.** "a young woman says" läses som om en ny, okänd person talade varje gång. Samma person som har talat tre rader tidigare ska heta *The young woman*.
2. **Ingen versal i början av meningen.** Raderna börjar med liten bokstav ("a farmer nods…").
3. **Samma namn används överallt.** En NPC som en spelare har pratat med länge heter fortfarande "a farmer" i alla meddelanden, men "Tom" bara i det som LLM:n själv hittar på.
4. **Inga gemensamma regler.** Artiklar, versaler, uppräkningar och böjningar är gjorda på flera ställen på olika sätt (se avsnitt 3). Varje ny funktion hittar på sin egen variant, och felen kommer tillbaka.

Det är ett genomgående problem, inte ett enskilt fel: orsaken är att det saknas en enda plats där spelets text får sina namn och sin grammatik.

## 2. Mål

- Ett enda ställe (kod och dokument) som avgör hur en sak eller person nämns i löpande text.
- Rätt artikel och versal i alla meddelanden spelare ser, och i det LLM-NPC:erna får se.
- Ett språkdokument (`docs/LANGUAGE_GUIDE.md`) som både människor och LLM:er kan följa, och tester som fångar de vanligaste felen innan de når spelaren.
- Ingen ändring av spelets regler, bara av hur texten skrivs.

Utanför planen: översättning till andra språk (texten är engelska), nya NPC-personligheter, och dialekten hos LLM-NPC:er ("a body"). Dialekt är avgjord som ok.

## 3. Nuläge (kartläggning 2026-12-15)

### 3.1 Var texten byggs

| Plats | Vad |
|-------|-----|
| [GameServer.cs:85-98](../Mud/Network/GameServer.cs) | tell, say, emote till spelare: `GetObjectName(msg.FromId)` + `says:` |
| [GameServer.GameLoop.cs:92-104](../Mud/Network/GameServer.GameLoop.cs) | samma kod en gång till (kopia) |
| [CommandLoop.cs:74-76](../Mud/CommandLoop.cs) och `:711-713` | enspelarläget, två kopior |
| `GetObjectName` i `GameServer.cs:266` och `CommandLoop.cs:721` | två olika versioner: servern ger `ShortDescription` (med "a") för NPC:er, enspelarläget ger `Name` |
| [ILlmNpc.cs:143-155](../Mud/AI/ILlmNpc.cs) | `RoomEvent.Describe`: hur NPC:erna själva ser händelser ("X says", "X arrives from the south") |
| `NpcCommandExecutor.*.cs` | NPC:ers egna rörelser och handlingar ("leaves north.", "arrives from the south.") |
| [monster.cs](../World/std/monster.cs) | har en egen `Capitalised` och använder `ShortDescription` i meddelanden |
| [living.cs:159-164](../World/std/living.cs) | `ShortDescription => AddArticle(Name)` med en privat `AddArticle` |
| [item.cs](../World/std/item.cs) | `FormatShortDescription` för föremål, egen logik |
| [ItemFormatter.cs](../Mud/ItemFormatter.cs) | `WithArticle`, `Pluralize`, `FormatGrouped` för listor |
| Cirka 15 meddelanden i `Mud/` | `$"You equip {item.ShortDescription}"`, `You remove …`, `MailParcels`, `EquipmentRules` m.fl. |
| Totalt 51 filer | nämner `ShortDescription` |

Slutsats: tre implementationer av "lägg på artikel" (`AddArticle`, `ItemFormatter.WithArticle`, föremålens egen) och minst två av "versal i början" (`Capitalised` och ingenting alls i leveranskoden). Ingen av dem känner till "bestämd form".

### 3.2 Varför just "a young woman says:"

`say` från en NPC blir ett `MudMessage(Say)`. `GameServer` bygger raden med `GetObjectName(FromId)`, som för en NPC returnerar `ShortDescription`, alltså "a young woman". Texten sätts ihop utan versal och utan att veta om personen redan har nämnts.

## 3.5 Hur andra LPMud-bibliotek gör (research 2026-12-15)

Jag läste dokumentationen för Lima, Discworld och FluffOS (LPMud-drivern som många bibliotek körs på). Det jag kunde läsa direkt är markerat som **läst**; det jag bara känner till men inte kunde verifiera är markerat **ej verifierat**. Dead Souls och Nightmare gick inte att nå på ett användbart sätt, så de ingår inte här.

### Lima: meddelanden som mallar med tecken (läst)

Lima har en modul `M_MESSAGES` som tar *en* mall och bygger rätt text åt alla som ser händelsen. Mallen `"$N $vsay: $O"` ger:

```
You say: This is a test.          (till den som talar)
Tsath says: This is a test.       (till alla andra)
```

Tecknen: `$N`/`$n` namnet på den som gör något ("You" eller "Tsath"), `$T`/`$t` en annan person (målet), `$P`/`$p` possessiv (Your, His, Her, Its), `$O`/`$o` föremål eller text, `$R`/`$r` reflexiv (Yourself, Himself) och `$v` ett verb som böjs efter subjektet (`$vsay` blir "say" eller "says"). Funktionerna är `simple_action()` (gör något) och `targetted_action()` (gör något mot någon; tre versioner: "You give Gesslar a hug." / "Tsath gives you a hug." / "Tsath gives Gesslar a hug.").

Två saker att ta med:

- **Versal styrs av tecknet.** Stor bokstav i tecknet (`$N`, `$O`) ger versal i texten, liten (`$n`, `$o`) ger gemen. Den som skriver mallen bestämmer inte versalen genom att skriva för hand, och den som anropar kan inte glömma den.
- **En mall, flera läsare.** Samma text avgör "You say" mot "Tsath says" och "your" mot "his". Då behövs inga separata strängar för förstaperson och tredjeperson, och de kan inte komma ur synk.

### Discworld: flera namnformer och verbböjning (läst)

- Varje objekt har flera "kortformer" som kan frågas efter: `short`, `a_short` ("a frog"), `the_short` ("the frog"), `poss_short` (possessiv) och `one_short`. De används i NPC:ers egna chat-rader som tecken, till exempel `$ooneshort$` (föremålets form) och `$lcname$` (ett slumpat levandes namn med versal), och är det som gör att NPC-text ser rätt ut utan handskrivna artiklar. (Hur exakt `one_short` skiljer sig från `the_short` kunde jag inte läsa, eftersom hjälpsidan inte gick att nå.)
- **Verbböjning efter antal:** utgångsmeddelandet skrivs som `"$N stagger$s off to the $T."`. `$s` blir "s" för en person och inget för flera, så det blir "Drakkos Wyrmstalker staggers off to the east." men "Drakkos Wyrmstalker and Draktest stagger off to the east." Samma mall, rätt böjning. `$N` ersätts av den som tar utgången, `$F` och `$T` av riktningen från och till.
- **`query_multiple_short()`** slår ihop en lista föremål till en mening och räknar likadana: "two swords, a shield and some coins". Det är samma jobb som vår `ItemFormatter.FormatGrouped` gör, vilket visar att det är rätt att ha uppräkning på ett ställe.

### FluffOS: grammatikfunktioner i drivern (läst)

- **`add_a(str)`** sätter rätt obestämd artikel framför en sträng, och väljer efter *ljudet*, inte bara första bokstaven ("a user", "an hour"). Det bekräftar att vår `Grammar.Indefinite` behöver en undantagslista (steg 1).
- `query_num` skriver tal som ord, och `vowel` kollar om ordet börjar med vokalljud.

### Vad det betyder för vår plan

| Lärdom | Tillämpning hos oss |
|--------|---------------------|
| Namnformen väljs av *användningen*, inte av den som skriver meddelandet | `Names.For(obj, style)` som i avsnitt 5.1, med `Short`, `Indefinite`, `Definite` och `Possessive` som fasta former. Bekräftar upplägget. |
| Versal styrs av formen, inte för hand | `Names.For(..., sentenceStart: true)` och, om vi väljer mallar (D6), versal tecken. |
| Verbet böjs efter subjektet ("You say" / "Bert says" / "Bert and Anna say") | Ny hjälpare `Grammar.Verb(subject, "say")`. Vi har det problemet nu också: gruppmeddelanden och "arrives" när flera kommer. |
| En mall ger rätt text åt alla läsare | Frivilligt steg 9 (se D6): mallar med tecken i `ctx.Say`/`ctx.Emote` och i NPC-kommandona. |
| Uppräkning på ett ställe | Redan fallet i `ItemFormatter`; flyttas under `Grammar` (steg 1). |
| Artikelval efter ljud | Undantagslista för "hour", "user", "unicorn", "honest" m.fl. (steg 1). |

Källor: [Lima, Messaging](https://www.limamudlib.dev/documentation/Messaging.html), [Discworld, handledningssvar (NPC-chat, modify_exit)](http://discworld.starturtle.net/external/lpc_for_dummies/tutorial_answers.shtml), [FluffOS add_a](https://www.fluffos.info/efun/contrib/add_a/), [FluffOS query_multiple_short](https://www.fluffos.info/efun/contrib/query_multiple_short/).

## 4. Principer (regelverket)

Dessa regler hamnar i `docs/LANGUAGE_GUIDE.md` (avsnitt 6.1) och byggs in i koden.

### 4.1 Hur något nämns

| Läge | Form | Exempel |
|------|------|---------|
| **Spelare** (alltid) | namnet, ingen artikel | "Bert says:", "Bert arrives from the north." |
| **NPC som subjekt** i löpande text (säger, gör, kommer, går) | har den ett `ProperName`: namnet. Annars bestämd form, versal i meningsstart | "Lily says:", "Tom nods." men "The goblin attacks you!" |
| **NPC som objekt** i en mening | bestämd form, gemener | "You give the coin to the shopkeeper." |
| **Första gången i en lista eller beskrivning** (`look`, "You see:") | obestämd form | "You see: a cat, a farmer, a young woman." |
| **Föremål du redan äger, bär eller just nämnde** | bestämd form | "You equip the rusty sword.", "You remove the helm." |
| **Föremål som finns i rummet eller i en butik**, första omnämnande | obestämd form | "There is a rusty sword here." |
| **Mängder** | tal + plural, ingen artikel | "3 gold coins", "2 red potions" |
| **Egennamn** (platser, spelare, och NPC:er som har ett `ProperName`) | ingen artikel | "Millbrook", "Bert", "Tom", "Zerg" (se 5.3 och beslut D1) |

Versal i meningsstart gäller *alla* rader som börjar med ett namn eller en artikel, oavsett hur raden byggdes.

### 4.2 Övriga regler

1. **a / an** väljs efter ljudet (`an hour`, `a unicorn`), inte bara efter första bokstaven, med en liten undantagslista.
2. **Uppräkning:** "a cat, a farmer and a young woman" (komma, och "and" före sista). Inget Oxford-komma i spelets egen text.
3. **Tid och person:** spelaren tilltalas alltid med "you" och presens. Andra personer i tredje person, presens ("The farmer nods.").
4. **Emotes** skrivs som verb i tredje person efter subjektet ("smiles warmly"), aldrig med eget jag.
5. **Tal** skrivs med citat vid LLM-NPC:er och efter "says:" i driverns egna rader; det ska vara *en* form för hela spelet (beslut D3).
6. **Siffror:** 1–9 skrivs med siffror i spelmeddelanden (3 coins), mynt alltid `GC/SC/CC` som i dag.
7. **Genitiv:** `Tom's`, `the farmer's`, `Bert's`; ord som slutar på s får `'s` ("Jess's").
8. **Inga dubbla artiklar** ("a the", "the a") och ingen artikel framför namn som redan har en ("the Tom").

### 4.3 LLM-NPC:ernas språk

- Samma regler gäller för det NPC:erna *ser* i sin prompt (så att de inte härmar fel), via samma hjälpare.
- Dialekt och ordval (som "a body") är **ok** och ska inte regleras. Reglerna rör bara hur spelet själv benämner dem.

## 5. Lösning: en gemensam språkmodul

### 5.1 Ny modul `Mud/Text/`

Ny statisk klass, `Grammar`, och ett litet gränssnitt för namn:

```csharp
public static class Grammar
{
    public static string Capitalize(string text);              // första bokstaven, behåller resten
    public static string Indefinite(string noun);               // "a young woman", "an hour"
    public static string Definite(string noun);                 // "the young woman"
    public static string StripArticle(string phrase);           // "a young woman" -> "young woman"
    public static string Possessive(string name);               // "Jess's", "Tom's"
    public static string JoinList(IReadOnlyList<string> parts);  // "a, b and c"
    public static string Plural(string noun, int count);         // flyttas hit från ItemFormatter
}

public interface IHasDisplayName   // implementeras av ILiving och IItem
{
    string BareName { get; }      // den generiska typen utan artikel: "young woman", "goblin" (= dagens Name)
    string? ProperName { get; }   // egennamnet: "Lily", "Tom", "Zerg"; null för vanliga monster och föremål
}
```

Och en namngivare som beslutar form efter läge:

```csharp
public enum NameStyle { Indefinite, Definite }   // läge: lista/första gången respektive löpande

public static class Names
{
    public static string For(IMudObject obj, NameStyle style, IMudObject? viewer = null, bool sentenceStart = false);
    // spelare -> spelarnamnet (ingen artikel)
    // NPC med ProperName som betraktaren känner -> ProperName (ingen artikel)
    // annars -> artikel (Indefinite/Definite) + BareName
    // versal om sentenceStart
}
```

`Names.For` är den enda vägen från objekt till text. Allt som i dag skriver `living.ShortDescription` i en mening byts mot `Names.For(...)`.

### 5.3 Namn och egennamn (efter läsning av Genesis och Discworld, 2026-12-15)

Genesis har samma tvåpartsmodell: varje levande har ett riktigt namn och en generisk beskrivning (`query_nonmet_name`), och funktionerna `query_art_name`, `query_the_name` och versalvarianterna väljer *efter betraktaren* om det blir "Zerg" eller "a goblin"/"the goblin". Discworld har `set_name`, `set_short` och en `determinate`-egenskap ("a " som standard, "the " för unika saker).

För oss:

| Egenskap | Betydelse | Exempel |
|----------|-----------|---------|
| `Name` (finns redan) | den generiska typen, utan artikel | "goblin", "young woman", "farmer" |
| `ProperName` (ny, valfri) | egennamnet; tomt för vanliga monster och föremål | "Zerg", "Lily", "Tom" |
| `Aliases` (finns redan) | hur spelare kan *rikta* sig mot varelsen i kommandon | "lily", "daughter", "girl" |
| `NpcIdentity` (finns redan) | hela karaktärsnamnet till LLM:ens prompt | "Lily Greenfield, Tom's daughter" |

`ProperName` är en ny, tydlig egenskap i stället för att ligga gömd i aliaslistan. `Aliases` fortsätter att styra *kommandon* (`look lily`); `ProperName` styr *vad spelet skriver*.

**Beslut (D1, 2026-12-15): alternativ B.** En NPC med `ProperName` heter det för alla ("Lily says:", "Tom arrives from the north."). Vanliga monster och bifigurer har inget `ProperName` och blir "a goblin" första gången och "the goblin" i löpande text. Betraktaren skickas med i `Names.For` redan nu, så att alternativ C (spelaren måste bli introducerad, som i Genesis `introduce`) kan läggas till senare utan att något anropas om. Genesis gör själv så för NPC:er: de räknas som kända av alla (`query_met` ger alltid sant).

Vilka NPC:er som får `ProperName` fylls i vid steg 2 genom att gå igenom `World/npcs/`: första kandidaterna är Tom, Lily, Barnaby (butiksägaren), Bertram (krögaren) och de andra namngivna byborna.

### 5.2 Världskoden

`World/std/*.cs` kompileras i sandlåda, men får redan anropa driverns statiska hjälpklasser (förstudien, avsnitt 8.1: `ItemFormatter.Pluralize` används i `item.cs`). `Grammar` och `Names` anropas därför direkt, utan nytt gränssnitt. `living.cs:AddArticle`, `monster.cs:Capitalised` och föremålens `FormatShortDescription` byts mot dem.

### 5.3 Ett enda ställe för meddelandeleverans

De fyra kopiorna av leveranskoden (GameServer ×2, CommandLoop ×2) delar en metod, `MessageText.Render(MudMessage, viewer)`, som:

1. avgör namnstil: spelare = namn; NPC som talar eller gör något = `Definite` med versal;
2. hanterar `Tell`, `Say`, `Emote`, `Notice` på ett ställe.

Det tar också bort skillnaden mellan serverläget (`ShortDescription`) och enspelarläget (`Name`).

### 5.4 Händelser till NPC:er

`RoomEvent.Describe` använder samma `Names`, så NPC:er läser "The young woman says" och inte "a young woman says", och spelaren Bert fortfarande som "Bert". Det minskar också risken att modellen börjar tala om andra som "a young woman" i sina egna svar.

## 6. Genomförande i steg

Varje steg lämnar spelet fungerande, har egna tester och committas för sig, efter ditt ok.

| Steg | Innehåll | Storlek |
|------|----------|---------|
| **0. Förstudie (klar 2026-12-15, avsnitt 8)** | Kolla om världskoden får anropa driverns statiska klasser eller om `IMudContext.Text` behövs; lista alla ställen som bygger meningar av `ShortDescription`, `Name`, `GetObjectName` och `ActorName` (script som räknar träffar); avgör beslut D1–D5. Skriv resultatet i avsnitt 8. | liten |
| **1. `Grammar` och tester (klar 2026-12-15, `Mud/Text/Grammar.cs`, `GrammarTests`)** | Klassen enligt 5.1 med a/an, versaler, lista, genitiv, plural. Tester med ett par dussin tabellfall, bland annat "hour/unicorn/umbrella", "Jess", tomma strängar och namn som redan har artikel. Flytta `ItemFormatter.Pluralize/WithArticle` hit (ItemFormatter behåller sina anrop men delegerar). | liten |
| **2. `Names` och `IHasDisplayName` (klar 2026-12-15, `Mud/Text/Names.cs`, `NamesTests`)** | Namngivaren och gränssnittet, implementerat i `LivingBase` (`BareName` = `Name`, `ProperName` som valfri virtuell egenskap, tom som standard), `ItemBase` och `PlayerBase` (spelare ger sitt namn). Ingen beteendeändring än. Ange `ProperName` för de namngivna NPC:erna i `World/npcs/` i samma steg, men utan att texten ändras förrän steg 3. | liten–medel |
| **3. Meddelandeleverans (klar 2026-12-15, `Mud/Text/MessageText.cs`, `MessageTextTests`; D3 avgjord: tal visas utan citattecken)** | `MessageText.Render` och byt de fyra kopiorna. Det här fixar "a young woman says:" och versalen. Testa: NPC `Say` ger "The young woman says: …", spelare ger "Bert says: …", `Emote` ger "The farmer nods.", `Tell` oförändrat. | medel |
| **4. NPC-händelser (klar 2026-12-15, `RoomEvent.Description`, `RoomEvents.NameOf`, `NpcCommandExecutor`, `RoomEventTextTests`)** | `RoomEvent.Describe` och `NpcCommandExecutor` (ankomst, avfärd, handlingar) via `Names`. Testa att prompten visar "The young woman says" och att "arrives from the south" får rätt versal. | medel |
| **5. World/std (klar 2026-12-15: `AddArticle`, `Capitalised` och egen `StripArticle` borttagna; monsterrader säger "The wolf attacks you!")** | `living.cs`, `monster.cs`, `item.cs` använder gemensam grammatik (direkt eller via `ctx.Text`); ta bort `AddArticle`, `Capitalised` och egna varianter. | medel |
| **6. Resterande meddelanden (klar 2026-12-15: strid, "slain", kill/consider/score, wizardkommandon, Lilys viskning, trollformler, delade högar; föremålsrader med `ShortDescription` var redan rätt och lämnades; `CombatTextTests`, `StackTextTests`)** | **Strid först** (`CombatScheduler`, `KillCommand`, `ConsiderCommand`, `CombatRewards`, formatterarnas "has been slain"), sedan de cirka 15 ställena i `Mud/` (`EquipCommand`, `UnequipCommand`, `ConsumeCommand`, `MailParcels`, `EquipmentRules`, kommandon som säger "You see…") enligt reglerna i 4.1 (bestämd form för det man äger). Gå igenom `World/` efter hårdkodade meddelanden. | medel |
| **7. Språkdokument och lint-test (klar 2026-12-15, `docs/LANGUAGE_GUIDE.md`, `LanguageLintTests`)** | `docs/LANGUAGE_GUIDE.md` (kort: tabellen i 4.1 och reglerna i 4.2), en länk i CLAUDE.md, och ett test som söker källkoden efter de vanligaste felen (se 7.3). | liten–medel |
| **8. Genomgång i spelet (klar 2026-12-15: två spelare, byn, krog, post, smedja, grupp, strid; rättade rumsmeddelanden "The inn tells you", "You whisper"/"tells you" och vägrade attacker utan artikel)** | Live-test med två spelare och LLM-NPC:er: gå igenom byn, prata med Tom och Lily, köp, utrusta, slåss, och läs texten. Rätta det som blev kvar. | liten |
| **9. ~~Mallar med tecken~~ (avstått 2026-12-15, D6)** | `ctx.Action("$N $vsay: $O", ...)` och `ctx.TargetedAction(...)` enligt Limas modell, med verbböjning och rätt version för varje läsare. Världskod och NPC-kommandon flyttas över efter hand. Eget förslag och eget beslut. | stor |

Steg 3 är det som löser det du såg. Steg 1–2 kan göras utan att något ändras för spelarna.

## 7. Test och kvalitet

### 7.1 Enhetstester (steg 1–2)

Tabelldrivna tester för alla `Grammar`-funktioner, inklusive kantfall (versal i mitten av ord, tom sträng, redan bestämd form, namn med apostrof).

### 7.2 Beteendetester (steg 3–6)

Per meddelandetyp: ett test som köar ett `MudMessage` från en NPC, en spelare och en wizard och kontrollerar den exakta raden som en spelare i rummet får, i serverläge och i enspelarläge (de ska ge samma text).

### 7.3 Lint-test (steg 7)

Ett test som läser `Mud/**/*.cs` och `World/**/*.cs` och slår larm vid mönster som nästan alltid är fel:

- en interpolerad sträng som börjar med `{…ShortDescription}` eller `{…GetObjectName(…)}` i stället för `Names.For`;
- egna `AddArticle`/`Capitalised`/`"a "`+namn-konstruktioner utanför `Grammar`;
- ett `says:` byggt utanför `MessageText`.

Undantag listas med en kommentar (`// language-lint: ok`), så att det blir en medveten handling att bryta regeln. Lint-testet är det som gör att felen inte kommer tillbaka.

### 7.4 Manuell kontroll

Steg 8 plus en slutlig genomläsning av en hel session: byn, butik, post, strid, grupp, så att inget rad börjar med liten bokstav eller har "a" före en person som redan nämnts.

## 8. Förstudiens resultat (steg 0, gjort 2026-12-15)

### 8.1 Får världskoden använda driverns statiska klasser? Ja.

`World/std/item.cs:63` och `World/daemons/rumour_d.cs:69-70` anropar redan `ItemFormatter.Pluralize(...)`, en statisk klass i `JitRealm.Mud`. Säkerhetsreglerna (`SecurityPolicy`) blockerar vissa namnrymder och typer, men inte driverns egna hjälpklasser. En ny `Grammar` i `JitRealm.Mud` kan alltså anropas direkt från världskoden, **utan** att `IMudContext` utökas. Avsnitt 5.2 behövs därför inte som ändring i gränssnittet; punkten tas bort ur riskerna.

### 8.2 Kartläggning

Skriptet [tools/language_audit.py](../tools/language_audit.py) räknar ställen som bygger spelartext av namn och artiklar (`python tools/language_audit.py --sites` listar varje träff). Resultat över 317 .cs-filer i `Mud/` och `World/`:

| Mönster | Träffar | Mud | World | Filer |
|---------|---------|-----|-------|-------|
| `ShortDescription` inne i en text | 32 | 15 | 17 | 18 |
| `GetObjectName` / `NameOf` (talarens namn) | 18 | 18 | 0 | 6 |
| `ActorName` (händelsens aktör) | 34 | 33 | 1 | 16 |
| `says:` byggt för hand | 8 | 8 | 0 | 7 |
| Egen artikelhjälpare (`AddArticle`, `WithArticle`, `StripArticle`) | 6 | 2 | 4 | 3 |
| Egen versalhjälpare (`Capitalised`) | 5 | 0 | 5 | 1 |
| Hårdkodad "a "/"an " före ett värde | 2 | 2 | 0 | 2 |
| Text som börjar med ett inskjutet namn (risk för liten bokstav) | 86 | 80 | 6 | 33 |
| `ctx.Say`/`ctx.Emote`/`TellRoom` med ett namn | 6 | 0 | 6 | 5 |

Antalet filer att röra är runt 40, och cirka 130 enskilda rader. Det är mer än jag antog i avsnitt 3, men fördelat på några få mönster.

### 8.3 Fynd som ändrar planen

1. **Striden är den sämsta delen, inte bara tal.** [CombatScheduler.cs:224-241](../Mud/CombatScheduler.cs) använder `attacker.Name` och `defender.Name`, alltså den generiska typen utan artikel. En spelare ser alltså "You attack goblin for 5 damage!" och "goblin attacks you for 5 damage!", med liten bokstav och utan artikel. Samma gäller `KillCommand` ("goblin is already dead"), `ConsiderCommand` ("goblin looks like …") och `ZapCommand`, `HealCommand`, `SummonCommand` (wizards). Det här ska ligga i steg 3–6, inte väntas till slutet. Lägg till strid som en egen punkt i steg 6.
2. **Tre namnkällor, tre olika svar.** `GameServer.GetObjectName` ger `ShortDescription` ("a young woman"), `CommandLoop.GetObjectName` ger `Name` ("young woman"), `RoomEvents.NameOf` ger `ShortDescription`. Samma NPC heter alltså olika beroende på vilken väg texten tog. Steg 2–3 ska ersätta alla tre med `Names.For`.
3. **Händelselogg och prompt använder samma fel.** `NpcCommandExecutor` skriver `$"{npcName} said: …"` i `EventLog`, och den loggen visas för LLM-NPC:er. Där blir det "a young woman said", så NPC:erna får samma text som spelarna och kan härma den. Steg 4 rättar båda på en gång.
4. **Wizard-kommandon har samma fel** (`BanCommand`, `HealCommand`, `SummonCommand`, `GotoCommand`). De är mindre viktiga för spelare, men räknas med i steg 6 så att lint-testet kan vara strikt.
5. **Mallarna (`CreateCommand`, `DigCommand`)** bygger "A {namn}." för nya rum och föremål. Det är en beskrivning, inte ett meddelande, så de lämnas men tas upp i språkdokumentet.
6. **Spelare finns redan som egenskap.** `IPlayer.PlayerName` skiljer spelare från livings, så spelarnamn kräver ingen ny kod i `PlayerBase`. Namngivna NPC:er har i dag sitt namn bara som alias och inuti `NpcIdentity`; det blir den nya egenskapen `ProperName` (avsnitt 5.3).

### 8.4 Tester som påverkas

Före steg 3 listar jag de befintliga testerna som jämför färdiga rader ("X says: …", "X tells you: …"), så att de uppdateras tillsammans med beteendet. Det görs som första åtgärd i steg 3 och rör inga tester nu.

### 8.5 Rekommenderade beslut (D1–D5 med D6)

D1 är avgjord 2026-12-15 (alternativ B, avsnitt 5.3). D2–D6 är dina att ta; förstudien ger ingen anledning att ändra rekommendationerna i avsnitt 9. D6 (mallar) kan skjutas upp utan att något hindras.

## 9. Beslut som behövs

| Nr | Fråga | Rekommendation |
|----|-------|----------------|
| **D1** | Ska en NPC som har ett eget namn heta det i texten ("Tom", "Zerg") i stället för "the farmer"? | **Avgjort 2026-12-15: ja, alternativ B.** NPC:er med `ProperName` heter det för alla; vanliga monster förblir "a/the goblin". Introduktion per spelare (alternativ C, som Genesis) kan läggas till senare eftersom betraktaren redan skickas med i `Names.For`. Se 5.3. |
| **D2** | Ska samma NPC kunna ha en egen visningsform som inte är "a/the + Name"? ("the old farmer", "Barnaby the shopkeeper") | **Ja, via `Name`** som i dag: `Name` är den generiska typen ("young woman", "shopkeeper") och artikeln läggs på av `Names`. Ingen ny egenskap. |
| **D3** | Hur ska tal visas? | **Avgjort 2026-12-15: utan citattecken**, som driverns rader redan gör (`Lily says: text`). LLM-händelserna till NPC:erna (`RoomEvent.Describe`, som har citattecken) ändras till samma form i steg 4. |
| **D4** | Engelsk grammatik bara, eller förbered för andra språk? | **Bara engelska.** Planen gör koden lättare att byta senare men bygger inget för det. |
| **D5** | Hur strikt ska lint-testet vara? | **Strikt men med undantag.** Det ska gå att kringgå med en kommentar, men aldrig av misstag. |
| **D6** | Ska vi, som Lima och Discworld, införa **mallar med tecken** (`"$N $vsay: $O"`) för handlingar, så att en mall ger rätt text åt den som gör det, målet och alla andra? | **Avgjort 2026-12-15: behövs inte, steg 9 utgår.** (Tidigare: inte nu, men förbered.) Stegen 1–8 löser det du såg utan mallar. Mallarna är det bästa långsiktiga svaret (rätt versal, böjning och "you"/namn från en enda sträng) men ändrar hur all världskod skriver meddelanden. Ta det som steg 9 när grunden står. |

## 10. Risker

- **Textändringar syns överallt.** Alla meddelanden ändras på en gång i steg 3 och 6. Motmedel: tester per meddelandetyp, och ett steg 8 med genomläsning.
- **Tester som kollar exakta texter.** Några befintliga tester jämför färdiga rader ("X says: …"). De uppdateras i samma steg som beteendet, och jag listar dem innan jag ändrar.
- **LLM-NPC:er härmar texten.** När prompten ändras från "a young woman says" till "The young woman says" kan svaren ändras något. Följ det i steg 8 (samma sorts test som ryktesnoten).
- **Omfång.** Det är lätt att dra in saker som inte hör hit (dialekt, nya NPC-system). Hålls borta enligt avsnitt 2.

## 11. Ordning och tid

Förslag: steg 0–3 först (grunden och själva felet), sedan 4–6, till sist 7–8. Det första synliga resultatet, att NPC:ernas tal får "The … says:", kommer efter steg 3. Ungefärlig omfattning: några arbetspass, varav steg 3 och 6 är de största.

## 12. Definition av klart

- Ingen rad en spelare ser börjar med liten bokstav eller med obestämd artikel för en person som redan har nämnts.
- Alla meddelandekopior är ersatta av en gemensam renderare, och serverläget och enspelarläget ger samma text.
- `Grammar` och `Names` är den enda platsen med artikel- och versallogik; lint-testet bevakar det.
- `docs/LANGUAGE_GUIDE.md` finns och är länkad från CLAUDE.md.
- Hela testsviten och ett live-test med två spelare är godkända.
