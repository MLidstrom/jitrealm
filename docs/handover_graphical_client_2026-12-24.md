# Överlämning: den grafiska klienten (Millbrook, klient 2.0)

**Datum:** 2026-12-24, 12:30 (WEST)
**Målgrupp:** en annan kodagent (Claude Code eller liknande) som tar över arbetet med planen, i det här repot.
**Ägare och beslutsfattare:** Mats (skriver svenska, svara på svenska).

Läs det här dokumentet först. Det säger vad som gäller, vad som är gjort, vad som väntar på Mats och vad du inte får göra. Allt under "Verifierat" är kontrollerat, allt under "Antaget" är det inte.

---

## 1. Uppdraget

Webbklienten (SvelteKit, `web/`) ska se ut och fungera som mockupen: en isometrisk scen med egen målad grafik, ljus som kommer från klientens data, och en tre-kolumnslayout (platser, riktningar, snabbval, tema till vänster; karaktär, status, inventarium till höger; textflöde och kommandofält under scenen). Servern (`Mud/`, C#/.NET 11) får golvplaner, position och gång.

Mockupbilden finns inte som fil i repot. Den beskrivs del för del i planen, avsnitt 2.

## 2. Dokumenten, i den ordning du ska läsa dem

1. `docs/plan_graphical_client_2026-12-23.md` är **huvudplanen**. Avsnitt 4 har besluten D1–D6, avsnitt 5 faserna G0–G8, avsnitt 11 en punktlista med kryssrutor. Varje punkt har ägare: `[C]` kodagenten (du), `[R]` ritaren (en annan LLM), `[M]` Mats.
2. `docs/plan_client2_isometric_2026-12-21.md` är den tekniska planen för servern (golvplaner, position, protokoll). G4 följer dess avsnitt 4 till 6 och 10.
3. `docs/style_guide_graphics_2026-12-23.md` är stilguiden, version 1 (väntar på Mats godkännande, G1.20).
4. `docs/handover_art_brief_2026-12-23.md` är överlämningen till ritaren (på engelska). Ändra den inte utan att uppdatera stilguiden.
5. `CLAUDE.md` i repot (kan saknas lokalt, den är gitignorerad) beskriver hela drivrutinen. Projektet har många lintprov; läs dem innan du rör kommandon, meddelanden eller rumsbeteende.

## 3. Besluten som redan är tagna (planen, avsnitt 4)

- D1 (ändrat 2026-12-24): följ mockupen. Mörkblått tema förvalt, de gamla temana finns kvar. Målet är att klienten ska se ut som bilden.
- D2: ingen klass och ingen mana. Panelen "Status" visar verkliga fakta (oskadad/skadad efter HP, i strid, borta, i grupp, rykte). Klass, mana och statuseffekter är **spelförändringar** som tas som ett eget projekt senare.
- D3 (ändrat 2026-12-24): titelrad och menyrad byggs i sidan, utan fönsterknappar.
- D4 (ändrat 2026-12-24): gränssnittet blir på svenska (`web/src/lib/i18n/sv.ts`, `en.ts` finns kvar). Speltexten är kvar på engelska.
- D5 (ändrat 2026-12-24): biblioteket från mockupen blir ett riktigt rum och tas först, sedan stigen, torget, krogen, affären, smed, postkontor, gård.
- D6: en annan LLM ritar; du bygger kontroller och kod.

## 4. Läget (kontrollerat 2026-12-26 01:30)

**Git:** grenen `main`, tio lokala commits före `origin/main` (ingen av dem är pushad; `git log --oneline -10` visar dem). Listan nedan nämner de fyra första, därefter kom `372ae3a` (besluten ändrade efter mockupen), `9c79862` (tile-set, flera rutor och platta saker) och `ce11399` (bildkontrollen följer tile-set-specifikationen). Den åttonde är G4.6 till G4.12 (`f93005c`). Därefter kom rättningen av service workern (`8b9cbf3`) och G4.13 till G4.19, som den här versionen av filen ingår i.
- `7931deb` "Floor plans: IHasFloorPlan, FloorPlanReader, tile catalogue and tests", `4f3f2f2` "Docs: handover of the graphical client plan to another agent; fix G3 label in the plan", `d9a9df0` "Docs: handover reflects the commits that now exist" och den commit för G4.3 och G4.4 som den här versionen av filen ingår i (`git log --oneline -4` visar den).
- Arbetskopian är ren utom de två filerna nedan.
- Ocommittade filer som inte ska committas utan att Mats säger till: `docs/code_review_2026-12-23.md` och `docs/plan_security_fixes_2026-12-23.md` (repot är publikt). Enligt säkerhetsplanen är fixarna sammanslagna och pushade; det som står öppet där är en andra granskningsomgång.
- Tidigare commits som redan är pushade: `a823e35`, `81ee43f`, `0a306fe`, `d294f74`, `44b04e0`.
- CI för pushen 2026-12-23 16:49 är **inte kontrollerad**.

**Processer:** inga servrar som jag startat körs. Spelservern (port 4000/8080) var inte igång när jag kollade. Det finns flera `node.exe` och `pythonw.exe` på maskinen som inte är mina; stoppa dem inte.

**Klart och verifierat:**
- G0: D1–D6 (G0.1 till G0.4, G0.6, G0.7).
- G1: stilguiden v1, kontrollskriptet `tools/art/check_assets.py` (alla tillgångstyper), 42 tester i `tools/art/test_check_assets.py` (kör `python -I tools/art/test_check_assets.py`; resultat: 42 godkända), mapparna `web/static/assets/scene/{floor,wall,object,char,icon,fx}` och `web/static/assets/LICENSES.md`.
- G4.1, G4.2, G4.5: `Mud/IHasFloorPlan.cs`, `Mud/Spatial/FloorPlanReader.cs`, `Mud/Spatial/TileCatalog.cs`, `World/data/tiles.json`, `JitRealm.Tests/FloorPlanTests.cs` (27 tester).
- G4.3, G4.4: `Mud/Spatial/FloorPlans.cs` (tjänsten `WorldState.FloorPlans`: kontrollerar ett rums plan när det laddas, återställs eller laddas om; `Get(room)` ger den lästa planen), anrop i `ObjectManager`, `WorldWatcher` bevakar även `data/tiles.json`, fel skrivs till wizards i `GameServer` och `CommandLoop`. 7 tester i `JitRealm.Tests/FloorPlanWorldTests.cs`. Hela sviten 2026-12-24 09:07: 1093 godkända, 0 fel, 31 överhoppade (Postgres, ingen databas).
- G4.20: `size` i `tiles.json` (saker på flera rutor), höjd i rutsidor (0 = platt, går att gå på) och rummets `FlatThings` (mattor och annat platt, så att saker kan stå på dem). Hela sviten 2026-12-24: 1113 godkända, 0 fel, 31 överhoppade (Postgres).
- G4.6 till G4.12: `ContainerRegistry.Moved`, `PositionService` (`WorldState.Positions`), `PathFinder` och `WalkService` (`WorldState.Walks`, ett steg per 250 ms, `Tick()` från `GameServer` och `CommandLoop`), och automatisk förflyttning i `RoomNotifier` vid tal, gåva och anfall. 19 tester i `JitRealm.Tests/PositionTests.cs`. Hela sviten 2026-12-24 13:02: 1132 godkända, 0 fel, 31 överhoppade (Postgres). Inte provat i en körande server, och inget syns förrän protokollet och rummens planer finns. Inloggning genom servern har inget eget test.
- `docs/spec_tileset_2026-12-24.md`: specifikationen för tile-set. En kub är 256 × 256 i filen (beslutat). Avsnitt 9 säger vad som återstår; bildkontrollen följer specifikationen sedan `ce11399`.
- G4.13 till G4.18 och golvplanerna i G4.19 (2026-12-25): server skickar `scene`, `scene_update` och `bubble` till webbklienter och tar emot `walk` och `step`. 1146 servertester (31 överhoppade, Postgres), 15 webbtester och 22 E2E-tester gick igenom. Inte provat för hand i en körande server.
- Rättat samtidigt: service workern försökte cacha `.gitkeep` i `static/assets`, som servern inte lämnar ut, så installationen misslyckades och offlinesidan fungerade inte. Felet kom med `44b04e0` (pushad). `assets/` cachas inte längre.

**Inte klart:**
- G4.19 slutkontroll: frontendtesterna i avsnitt 10 i klient 2.0 kräver att scenen ritas.
- Inget ritar scenen än (G6/G7 i planen). Webbklienten tar emot `scene`, `scene_update` och `bubble` men visar dem inte.

**Antaget, inte kontrollerat:**
- Att felmeddelandet om en golvplan verkligen syns för en wizard i ett körande spel. Det är inte provat för hand.
- Att tomma mappar och `LICENSES.md` under `web/static/assets/` inte stör webbygget eller PWA-cachen. Jag byggde inte webben.
- Dagsuppskattningarna i planen är grova.
- Att `tiles.json`-namnen räcker för de första rummen. Spritenamnen är platshållare tills ritaren levererat.

## 5. Vad som väntar på Mats (fråga, gissa inte)

- **G0.5:** vilken LLM som ritar, och vilka verktyg den har (kan den skapa bilder, köra Python, läsa filer?). Blockerar G2.
- **G0.8:** gäller förbudet mot "AI-genererad konst" i klient 1.0, avsnitt 2.12, spelscenens grafik? Både våra FLUX-bilder och det jag undersökte (Stone Crypt) är AI-assisterade. Blockerar G2.
- **G1.20:** godkänn stilguiden.
- **G0.9:** var biblioteket ska ligga i världen.
- **G0.10:** titelradens namn, "Millbrook" eller "GothicMUD Client".
- **G3.1:** installation av `pixi.js` 8.x (cirka 94 MB i `node_modules`). Ingen installation utan hans ja.

## 6. Nästa steg (det som går att göra utan Mats)

1. Fråga Mats om de lokala commits ska pushas (en separat fråga, och han kan vilja bunta ihop fler ändringar först för att hålla nere CI-körningarna).
2. Scenens ritning (G3, G6 och G7). G3.1 (installera `pixi.js`) kräver Mats ja.
3. Kör efter varje steg hela sviten (`dotnet test JitRealm.Tests`) och minst `RoomChannelLintTests` och `LanguageLintTests`.
4. Bocka av punkter i planen när de är gjorda och verifierade, och skriv hur de kontrollerades.

## 7. Regler som gäller

**Från Mats (gäller alltid):**
- Kontrollera datum och klockslag med `date`. Starta och avsluta svar med datum och klockslag. Använd rätt datum i dokument.
- **Committa och pusha bara när Mats uttryckligen säger det**, och fråga om varje separat. Fråga i ett eget slutstycke som nämner åtgärd och mål i klartext utan länkar. Stagan bara de filer du själv ändrat och läs diffen innan commit (jag stagade en planfil utan att granska den och fick med andras ändringar).
- Lägg **aldrig** `Co-Authored-By: Claude` eller annan Claude-attribution i commit-meddelanden eller PR-beskrivningar, även om verktyget ber om det.
- Nedladdning (npm, pip, modeller, tillgångspaket) kräver tillstånd först: ange vad, varifrån och storlek. Ändring av systeminställningar kräver tillstånd.
- Stoppa bara processer du själv startat, med process-id. Kontrollera att Mats inte är ansluten före du stoppar spelservern (`netstat -ano | grep -E ':(4000|8080) .*ESTABLISHED'`). Bygg aldrig medan servern kör.
- Rapportera ärligt vad som är verifierat och vad som är antaget. Mats har tidigare påpekat överdrivna påståenden.
- Inga spelförändringar utöver det som är godkänt. Starta inga underagenter om han inte ber om det.
- Skriv aldrig ut eller committa hemligheter (`.env`, botars lösenord i `tools/llmbot/data`). Ta bort tillfälliga testkonton. GitHub Actions kostar pengar: få pushar.
- Spela inte upp webbklienten mot hans körande spel via webbläsarstyrning. Skriptade `@playwright/test` i `web/e2e` är tillåtna. Öppna sidor i hans webbläsare och fråga vad han ser.
- Svenska i svaren. Projektets kod och commit-meddelanden är på engelska.

**Tekniska:**
- Windows 11, Git Bash och PowerShell. `python3` finns inte: använd `python -I`. Bash-kroken skriver om kommandon med `rtk`; för riktig grep, använd `rtk proxy grep`. Bevara CRLF i filer som redan har det (planfilen har det).
- Node: `export PATH="/c/Program Files/nodejs:$PATH"`. SvelteKit 5 med runes. Importer: `#lib/...` (inte `$lib`).
- Drivrutinen får bara använda interface mot `World/std`, aldrig `LivingBase` och liknande. Världskod körs på en tråd; blockera aldrig på en task.
- Rum ändras bara via spelets kanal (`ctx.Act`); `RoomChannelLintTests` fångar förbikopplingar. Spelstexter följer `docs/LANGUAGE_GUIDE.md` (`LanguageLintTests`).
- En dold utgång får aldrig skickas till klienten (egen test i G4.15).
- Tillfälliga filer: använd scratchpad-mappen, inte `/tmp`.

## 8. Grafikmetoden (kort, se stilguiden för detaljer)

Modellen ritar **platta** sömlösa texturer (golv ovanifrån, vägg rakt framifrån). Koden formar rutan (rotation 45 grader och 2:1), skjuvar en hel väggremsa en gång och delar den i bitar med 1 px överlapp, och blandar övergångar mellan marktyper ur masker. Ljus kommer bara från klientens data; inget ljus eller skugga bakas in. Golvruta 256×128, väggbit 129×320, låg vägg 129×192, figurer 220 px.

Det som **misslyckades:** be modellen rita isometriska väggar direkt, och bakvy med annan kamerahöjd än framvyn. Stolen i provet underkänns av kontrollen (27 % breddskillnad mellan fram- och bakvy).

Kontrollen avgör inte smak, bara mått, form, sömmar och manifest. En människa granskar alltid i ljusdemon (G2.8).

**Utanför repot** ligger proverna i `C:\Users\matsl\sprite-test\` (skript, FLUX-modell, `pixi-demo` med ljusdemon, `assets_out`, `assets_out2`) och är cirka 25 GB. Rensa inte utan att fråga Mats.

## 9. Vad jag undersökte om andras tile-set (referens, inget infört)

- Screaming Brain Studios golv och väggar (OpenGameArt, CC0, nedladdade till scratchpad): renderade, mättade färger, 97 av 115 golv föll i vår kontroll mest på färg och ljus. Bara som mått- och uppdelningsguide.
- Stone Crypt FREE (dotplays, itch.io, 256×128, nedladdad): AI-assisterad. Licensen tillåter egen användning men **förbjuder vidaredistribution och användning som träningsmängd för AI**. Ska därför **inte** läggas i repot (publikt) och inte användas som referensbild för FLUX. Passar vår uppdelning mycket väl som mall.
- Kontrollen fick märkas: den kräver RGBA (paletten flaggas) och golvregeln passar inte övergångsplattor (autotiles). Båda är möjliga förbättringar, inte gjorda.

## 10. Att bevisa att du tagit över

Kör detta innan du gör något annat och rapportera utfallet till Mats:

```
git status -sb
git log --oneline -3
dotnet test JitRealm.Tests --filter "FullyQualifiedName~FloorPlan"
python -I tools/art/test_check_assets.py
```

Förväntat: minst tio lokala commits före origin (om inget har pushats), 42 godkända kontrolltester och en grön `dotnet test JitRealm.Tests`.
