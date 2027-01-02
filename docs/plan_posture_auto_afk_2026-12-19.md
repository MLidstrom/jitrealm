# Plan: `sit`, `sleep` och `stand`, och automatisk afk vid inaktivitet

**Skapad:** 2026-12-19
**Status:** Genomförd 2026-12-19: del A (sit/sleep/stand) i 5cacdf7 och del B (automatisk afk) i nästa commit. Besluten i avsnitt 7 togs med mina rekommendationer. Livetestat över telnet; inte provat: SSH-sessioner och enspelarkonsolen.
**Tillägg sedan dess:** man kan sitta på stolar och bänkar (2026-12-29) och på marken (2026-12-31).
**Underlag:** Läsning av `AwayStatus`, `PoseCommand`, `RoomView`, `WhoCommand`, `TelnetCommandDispatcher`, `GameServer.Commands.cs` (inmatningsslingan och `ProcessCommandAsync`), `GameServer.GameLoop.cs`, `GoCommand`, `ISession` och planen `plan_commands_alias_follow_brief_afk_2026-12-18.md` (2026-12-19). Jag har inte läst `CombatScheduler`, `CombatRewards`, `FollowMovement`, `LocalCommandDispatcher` eller `ICommand` i detalj; de ställen som rör dem står som "kontrolleras vid bygget".

---

## 1. Mål

1. **`sit`, `sleep`, `stand`:** en spelare kan sätta sig, somna och resa sig. Andra i rummet ser det, och det syns i rumslistan och för NPC:erna. Det är en kroppsställning som har en liten verkan på vad man kan göra.
2. **Automatisk afk:** en spelare som inte har skrivit något på en bestämd tid markeras som borta av sig själv, på samma sätt som med `afk`.

De byggs som två separata ändringar, i den ordningen.

## 2. Vad ändras för spelarna

- `sit` ("You sit down."), `sleep` ("You fall asleep.") och `stand` (alias `wake`) byter ställning. Andra i rummet ser "Mats sits down.", "Mats falls asleep.", "Mats stands up.", och i rumslistan står "Mats (sitting)" eller "Mats (asleep)".
- Den som sitter reser sig av sig själv för att gå (ändrat 2026-12-29, tidigare nekades man) och kan göra det mesta annat. `flee` fungerar alltid.
- Den som sover kan nästan inget: "You are asleep. Type 'stand' to wake up." De få kommandon som fungerar är `stand`/`wake`, `sit`, `quit`, `help`, `who`, `score` och `afk`.
- Den som blir slagen eller skadad vaknar och reser sig: "The goblin's attack wakes you!"
- Ställningen nollställs vid inloggning. Ingenting ändras för den som inte använder kommandona, och ingen nytta i strid eller i hälsa (se beslut 1).
- Efter 10 minuter utan en enda rad (inställning) blir man automatiskt "away", och ser det i `who` och i rumslistan. Man är tillbaka så fort man skriver något. Med inställningen 0 är funktionen av.

## 3. Del A: `sit`, `sleep`, `stand`

**Lagring:** i spelarens eget tillstånd, som `pose` och `afk`: `posture` ("sitting" eller "sleeping"; saknas = står) och `posture_room` (rummets id). Ställningen gäller bara i det rum den togs i, som `pose` (`PoseCommand.CurrentPose`). En ny klass `Mud/Social/Posture.cs` har läsning, skrivning och beskrivning.

**Kommandon** (`Mud/Commands/Social/PostureCommands.cs`, kategori *Social*, registrerade i `CommandFactory`):

| Kommando | Text för den som gör det | Text för de andra | Särskilt |
|---|---|---|---|
| `sit` | You sit down. | Mats sits down. | Från sömn: "You wake up and sit up." / "Mats wakes up and sits up." Redan sittande: "You are already sitting." |
| `sleep` | You fall asleep. | Mats falls asleep. | Inte i strid ("Not while you are fighting."). Redan sovande: "You are already asleep." |
| `stand` (alias `wake`) | You stand up. / från sömn: You wake up and stand up. | Mats stands up. / Mats wakes up and stands up. | Redan stående: "You are already standing." |

All text går genom `ctx.Act` med mallarna (`$N $vsit down.` och så vidare), så att den ser rätt ut för den som gör det, för den det gäller och för de andra (`CommandTextTests`), och LLM-NPC:er får den som en `Emote`-händelse av sig själv. `RoomChannelLintTests` och `LanguageLintTests` ska vara gröna.

**Vad ställningen hindrar** (ett ställe för alla ingångar):
- `ICommand`/`CommandBase` får en egenskap, till exempel `Posture`, med värdena *Any* (standard), *Awake* och *Standing*. Ingen annan än `go` (och riktningsorden) och `join` sätts till *Standing*. Allt som inte uttryckligen släpps igenom blockeras för den som sover; en liten lista kommandon (`stand`, `wake`, `sit`, `quit`, `help`, `who`, `score`, `afk`) är markerade att fungera även då. Kontrolleras vid bygget: hur `ICommand` ser ut och om egenskapen kan läggas till utan att röra världskoden.
- Kontrollen görs där kommandot slås upp: `TelnetCommandDispatcher.TryExecuteAsync` för telnet och SSH, och motsvarande plats i `CommandLoop` för enspelarkonsolen. De delar ett hjälpmetod så att regeln står på ett ställe.
- Lokala kommandon (`buy`, `sell`, `mail` med flera): den som sover får "You are asleep.". Den som sitter får göra dem. Kontrolleras vid bygget i `LocalCommandDispatcher`.
- Trollkarlar (wizards) är undantagna från spärren, så att de inte stoppas av en ställning.
- `flee`: nollställer ställningen först och flyr sedan. Följare (`FollowMovement`) som sitter går inte med; de får "You stay behind, as you are sitting." och följer fortfarande.
- Strid: när en spelare tas av skada eller blir anfallen nollställs ställningen och spelaren får raden. Var det sker i `CombatScheduler`/`CombatRewards` kontrolleras vid bygget.

**Synlighet:**
- `RoomViewEntry` får ställningen. `Note` blir: pose om det finns en, annars "sitting" eller "asleep", plus "away" om man är borta. Det är samma kod som NPC:ernas prompt använder (`BuildNpcContextAsync`), så de ser det utan ändring.
- `who` visar `[sitting]` eller `[asleep]` bredvid `[away]`.
- Vid inloggning nollställs ställningen (som `pose`); den sparas med spelaren men gäller inte nästa session.

**Risker:**
- En sovande spelare kan inte reagera, och monstret som är aggressivt anfaller. Det är spelarens eget val, men det är nytt: en spelare som somnar på ängen med en goblin i närheten blir anfallen och vaknar. Raden ska säga det.
- Det som en sovande spelare ser är oförändrat i denna version (se beslut 3).
- Planen rör inte världskoden i `World/std/`.

**Tester:** ställningen sparas och nollställs vid inloggning; texterna för alla tre rollerna för vart och ett av de tre kommandona; redan i samma ställning; sov → sitt och sov → stå; `go` blockeras sittande och sovande men inte stående; `flee` fungerar sittande; kommandon blockeras sovande men inte `stand`, `quit`, `who`, `help`, `score`, `afk`; trollkarl är undantagen; skada vaknar spelaren med rätt rad; `sleep` i strid nekas; rumslistan och NPC-vyn visar ställningen; `who` visar den; följare som sitter går inte med.

## 4. Del B: automatisk afk

**Inställning:** `Player.AutoAfkMinutes` i `DriverSettings` (standard 10, 0 = av). Tiden är den som gäller utan någon rad alls.

**Mätning:** en ny klass `Mud/Social/PlayerActivity.cs` (i minnet, som `Follows`) som kommer ihåg tidpunkten för senaste raden per spelare. Den nås som `WorldState.Activity`, sätts i inmatningsslingan i `GameServer.Commands.cs` för **varje** rad, även en tom rad (Enter) och rader i lösenordsdialogen, och glöms vid utloggning (`GameServer.Players.cs`, där `Follows.Forget` redan finns).

**Kontroll:** en klass `IdleMonitor` med en ren metod som tar spelarna, klockan och gränsen, så att den kan testas med en falsk klocka. `GameServer` anropar den en gång var tionde sekund i speltickens slinga. En spelare markeras när alla stämmer:
- spelaren är ansluten och inte redan borta,
- spelaren har varit utan inmatning minst gränsen,
- spelaren är inte i strid.

**Markeringen:** `AwayStatus.Set` med tiden satt till *senaste raden* (inte nu), så att `who` visar den verkliga tiden, och med en ny nyckel `afk_auto` som skiljer den från ett eget `afk`. `Describe` skriver då "away 12 min (idle)". Ingen text. Spelaren får inte något meddelande medan hen är borta; vid återkomsten står redan "You are no longer away.". Andra som skriver `tell` eller `whisper` får samma rad som vid vanlig afk.

**Tillbaka:** någon rad som inte är `afk` eller `quit` tar bort markeringen (finns redan). Ny regel: en **tom** rad (Enter) tar bort den automatiska markeringen men inte ett eget `afk`, eftersom ett eget `afk` är ett val. Idag stoppas tomma rader före `ProcessCommandAsync`, så detta läggs i slingan.

**Inte med:** att koppla från den som är borta länge, och inaktivitet i enspelarkonsolen (där finns inga andra att se det). Kontrolleras vid bygget: att SSH-sessioner går genom samma inmatningsslinga som telnet.

**Tester:** markeras efter gränsen och inte före; tiden i `who` räknas från senaste raden; markeras inte om redan borta, i strid, eller med gränsen 0; en rad nollställer mätningen; Enter tar bort automatiskt men inte eget afk; `afk_auto` rensas när man är tillbaka; utloggning glömmer tidpunkten; `Describe` visar "(idle)"; en sovande spelare blir också borta.

## 5. Ordning och commits

1. Del A som en commit: `Posture`, kommandona, spärren, rumslistan och `who`, tester, hjälp (`help social`), CLAUDE.md-avsnitt.
2. Del B som en commit: inställningen, `PlayerActivity`, `IdleMonitor`, ändringen av tomma rader, tester.

Före varje commit: hela testsviten och ett livetest över telnet med två tillfälliga konton (som för `follow`), därefter att kontona tas bort.

## 6. Dokumentation

CLAUDE.md får ett avsnitt (filen är gitignorerad) och `help` får raderna. Planen sätts till "Genomförd" med commit-id när det är klart.

## 7. Beslut som behövs

| # | Fråga | Min rekommendation |
|---|---|---|
| 1 | Ska sömn eller sittande ge någon verkan på spelet, till exempel snabbare läkning? | Nej i första versionen: ingen balansändring, som i förra planen. Det är fem rader att lägga till senare (`RegenAmount` i `World/std/player.cs` läser ställningen). |
| 2 | Ska `go` blockeras för den som sitter, eller resa spelaren automatiskt? | Blockera med "You need to stand up first.", så att det aldrig blir en överraskning. **Ändrat av Mats 2026-12-29:** spelaren reser sig först och går sedan. |
| 3 | Ska den som sover se och höra rummet? | Ja i första versionen (inget filter): då ser man också varför man blev väckt. Ett filter ("You sleep through...") kan komma senare. |
| 4 | Gräns för automatisk afk | 10 minuter, och inte under strid. |
| 5 | Ska Enter ta bort automatisk afk? | Ja, men inte ett eget `afk`. |
| 6 | Ska trollkarlar undantas från spärren? | Ja. |
| 7 | Ska en inaktiv spelare kopplas från? | Nej, inte nu; det är en separat fråga. |
