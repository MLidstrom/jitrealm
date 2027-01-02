# Plan: fredligt spel ("talker"), med äventyrslagret avstängt

**Skapad:** 2026-12-27
**Status (2026-12-27):** byggd enligt förslagen i B1 till B5. Committad, och sedan dess pushad till GitHub. Inte provspelad av en människa när detta skrevs. Kunskapsbasens rader i databasen (P14) är inte borttagna.
**Målgrupp:** Mats (beslut) och den som bygger.
**Bakgrund:** [plan_social_mystery_2026-12-13.md](plan_social_mystery_2026-12-13.md), avsnitt 4 (princip 7: lagren går att slå av och på) och 8 (äventyrslagret). Beslut 2026-12-27: vi börjar med ett fredligt spel och väntar med äventyret.

## 1. Mål

Med äventyrslagret avstängt kan ingen strida, inget monster finns och inget i spelet uppmanar till strid. Allt socialt fungerar som i dag. Koden för strid ligger kvar, så att lagret går att slå på igen.

Mysterier och byggande berörs inte (de är inte byggda).

## 2. Inställningen

```json
"Game": { "AdventureLayer": false }
```

- Förvalt i koden: `true`, så att befintliga tester och servrar beter sig som förut.
- I repots `appsettings.json`: `false` (beslut B1).
- Ändras bara vid start av servern.
- Världskoden läser den genom `ISandboxedWorldAccess` (ny egenskap `AdventureEnabled`).
- Planen från 12-13 skissar en lista `Game.Layers`. Ett av/på räcker nu; listan kan införas när ett andra lager byggs.

## 3. Ändringar

### 3.1 Strid

- [x] P1 `Mud/CombatRules.cs`: `RefusalReason` nekar alla anfall, även en wizards. Alla sätt att börja en strid frågar redan där (`kill`, `ctx.Attack`, NPC-kommandot `attack`), och den grafiska klientens "Attack" försvinner av samma skäl.
- [x] P2 `kill`, `flee` och `consider` registreras inte (`Mud/Commands/CommandFactory.cs`), så de syns inte i `help`.
- [x] P3 `ctx.DealDamage` gör ingenting. Wizardkommandona `zap` och `heal` är kvar.

### 3.2 Monster och vapen

- [x] P4 Ny markering `IAdventureOnly`. Den sätts på goblinen, vargen, gravvarelsen, hollow gnawer, `WeaponBase`, `ArmorBase` och mallarna för monster. **Inte** på katten, som är byggd på `MonsterBase` men är en del av byn.
- [x] P5 `ProcessSpawnsAsync` skapar inte det som har markeringen. Det stoppar monstren, svärdet i startrummet och lagret hos smeden och butiken. Vid bygget: kontrollera att typen kan läsas innan instansen skapas.
- [x] P6 Vid start tas markerade monster och föremål bort ur rummen, eftersom sparfilen redan innehåller dem. Vad spelare bär på rörs inte (beslut B2).
- [x] P7 `clone` för en wizard fungerar som vanligt.

### 3.3 Uppdrag, magi och siffror

- [x] P8 `quest`, `spells` och `cast` finns inte (`World/std/player.adventure.cs`).
- [x] P9 Nivå visas inte i `who`, `profile` och `score`. Hall of Fame visar bara speltid och kontots ålder. `score` visar inga stridsvärden.
- [x] P10 Webbklienten: servern skickar att lagret är av. Panelen visar då inte nivå, HP, XP eller "Unhurt/Hurt" (`CharacterPanel`, `StatusPanel`).

### 3.4 Texter och NPC:er

- [x] P11 Torgets anslagstavla nämner inte uppdrag eller `quest`.
- [x] P12 Spår och dofter som hotar (vargspåren i Whisperwood) får vara kvar som stämning (beslut B3).
- [x] P13 NPC:ernas prompt nämner inte `attack` eller `flee` (`Mud/AI/ILlmService.cs`, `World/std/living.prompt.cs`).
- [x] P14 Kunskapsbasen: posterna om goblinen och farorna på ängen i `World/data/kb_seed.txt` tas bort eller skrivs om. Raderna som redan finns i databasen måste tas bort för sig (`kb delete`).
- [x] P15 Ryktena: strider och uppdrag som redan hänt återberättas inte.
- [x] P16 Smeden Greta är kvar som person. Hennes butik har inget att sälja (beslut B4).

### 3.5 Tester och dokument

- [x] P17 Nya tester med lagret av: anfall nekas från alla tre hållen, monster och vapen skapas inte, katten skapas, kommandona saknas, nivå syns inte.
- [x] P18 Ett test i webbläsaren: karaktärspanelen utan nivå och HP. Att "Attack" försvinner ur scenens meny följer av P1, som har ett servertest; inget eget webbläsartest.
- [x] P19 `README.md`, `CLAUDE.md` och `docs/ROADMAP.md` beskriver inställningen.

## 4. Beslut som behövs

| # | Fråga | Förslag |
|---|---|---|
| B1 | Ska repots `appsettings.json` ha lagret avstängt? | Ja. |
| B2 | Vapen och rustningar som spelare redan bär på? | Låt dem vara. Utan strid gör de ingen skada. |
| B3 | Stämningstexter med vargspår och gravhög? | Kvar. |
| B4 | Vad säljer smeden? | Inget nu. Vardagssmide (lyktor, hinkar) kan komma som ett eget arbete. |
| B5 | Hälsodrycken i butiken? | Kvar. Den är ofarlig. |

## 5. Klart när

1. En ny spelare kan gå igenom alla rum utan att möta ett monster eller bli anfallen.
2. `help` visar inga strids- eller uppdragskommandon.
3. Ingen sida i webbklienten visar nivå, HP eller XP.
4. Alla befintliga tester går igenom med lagret på, och de nya med lagret av.

## 6. Risker

| Risk | Följd | Åtgärd |
|---|---|---|
| NPC:erna minns strider och pratar om dem | Stämningen bryts en tid | Minnen om strider försvinner med tiden (7 till 180 dagar). Rensa vid behov. |
| Något går förbi spärren, till exempel ett rum som gör skada | Spelare skadas | P1 och P3 spärrar i drivrutinen, inte i världskoden. |
| Texter som fortfarande nämner faror | Förvirrande | Gå igenom rummen en gång vid bygget. |

## 7. Efteråt: det sociala lagret

Det här ingår inte i planen, men är nästa steg för en talker. Ur avsnitt 5 i planen från 12-13 saknas bland annat mötesplatser på värdshuset (spel, bjuda laget runt), återkommande evenemang, byteshandel (`trade`) och `map`.
