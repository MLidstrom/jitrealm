# Plan: `async void` och trådsäkerhet i världskoden (S3)

Datum: 2026-12-12
Status: alternativ B genomfört, committat och pushat 2026-12-12: `Mud/GameLoopContext.cs`, inställningen `GameLoop.ForceLoopThread` (på som standard), `Program.cs` kör båda looparna i den, sex nya tester, CLAUDE.md uppdaterad. 443 tester gröna; provat live (login, Lily, Tom, `perf`). Nätverkshanterarna (`OnSshLogin`, `OnClientConnected`) startas från loopen och fortsätter därför i samma kontext; ingen särskild ändring behövdes.
Bakgrund: punkt S3 i [plan_npc_review_2026-12-12.md](plan_npc_review_2026-12-12.md).
Metod: enbart kodläsning och sökning i `World/` och `Mud/`. Inget av detta är provkört.

## 1. Problemet

Spelloopen anropar `Heartbeat` synkront (`CommandLoop.ProcessHeartbeats`, via `SafeInvoker`). NPC-koden startar sedan `async void`-metoder (LLM-anrop, kommandon, databas). Det finns ingen `SynchronizationContext` i projektet (sökning efter `SynchronizationContext` och `ConfigureAwait` gav inga träffar). Efter första `await` som verkligen väntar fortsätter metoden därför på en trådpoolstråd, **samtidigt med spelloopen**.

Det som då körs vid sidan av loopen:
- NPC:ns egna fält (`_pendingLlmEvent`, `_engagedWith`, `_isProcessingLlm`, `_lastLlmResponseTime`, …), som loopen också läser och skriver.
- `ExecuteCommandAsync` / `ExecuteLlmResponseAsync` (`go`, `give`, `get`, `drop`), som ändrar `ContainerRegistry`.
- `AddCoinsAsync`, `SpawnAsync`, mål- och behovslager.

Delade strukturer som **inte** är trådsäkra (vanliga `Dictionary`/`HashSet`):
- `ContainerRegistry` (`_contents`, `_location`)
- `ObjectManager` (`_blueprints`, `_instances`; bara kompileringen har en grind, `_compileGate`)
- `HeartbeatScheduler`

Det som redan är skyddat: `DictionaryStateStore` (`ConcurrentDictionary`), `MessageQueue` (`ConcurrentQueue`), `SessionManager`, `BanManager`, trace- och loggklasser (lås).

Följd: sällsynta men svårfelsökta fel, till exempel `InvalidOperationException: Collection was modified` i loopen, en NPC som syns på två ställen eller en flytt som försvinner. Fel i en `async void` utan `try/catch` avslutar hela serverprocessen.

## 2. Förekomster av `async void`

| Plats | Metod | Fångar fel? |
|-------|-------|-------------|
| `World/std/living.events.cs` | `ProcessPendingLlmEvent` | ja |
| `World/std/living.goals.cs` | `ProcessAutonomousGoalThink` | ja |
| `World/std/living.wander.cs` | `TryWander` | ja |
| `World/std/living.cs` | `ApplyDefaultNeedsIfNeeded`, `ApplyDefaultGoalsIfNeeded` | ja |
| `World/npcs/lily.cs` | `TryAmbientEmote`, `TryWhisperToPlayer` | ja |
| `World/npcs/villager_tom.cs` | `TryAmbientEmote` | ja |
| `World/std/monster.cs` | `Fall` | ja |
| `World/std/player.adventure.cs` | `Pay` | ja |
| `Mud/Network/GameServer.Login.cs` | `OnSshLogin`, `OnClientConnected` | **kontrolleras i steg 1** |

Det finns inga blockerande väntningar (`.Result`, `.Wait()`, `GetResult()`) i `Mud/` eller `World/`, vilket gör steg 3 nedan säkrare.

## 3. Alternativ

| Alternativ | Fördel | Nackdel |
|-----------|--------|---------|
| A. Lås i varje delad struktur | Enkelt att förstå | Många ställen, lätt att missa ett, risk för dödläge, påverkar prestanda i varje anrop |
| B. Låt fortsättningar köras på spelloopens tråd (egen `SynchronizationContext`) | Ingen kodändring i `World/`; alla `async void` blir säkra på en gång; samma modell som UI-trådar | Spelloopen måste köra på en egen tråd och tömma en kö varje varv; fel i modellen blockerar allt |
| C. Ta bort `async void`: spara `Task` per NPC och kör bara ett åt gången | Tydligt ägarskap | `IHeartbeat` är synkront; ändrar många filer och fortfarande trådpool i fortsättningen |

**Rekommendation: B**, plus en liten del av C (en vakt mot överlappande arbete per NPC, som redan delvis finns i `_isProcessingLlm`).

## 4. Föreslagen lösning (alternativ B)

1. **`GameLoopContext`** i `Mud/`: en `SynchronizationContext` med en kö (`Post` lägger i kön, `Send` kör direkt om vi redan är på loopens tråd). En metod `RunPending()` tömmer kön och körs en gång per varv i spelloopen.
2. **Loopen sätter kontexten** (`SetSynchronizationContext`) innan första `Heartbeat`, så att varje `async void` som startas i en heartbeat fångar den och fortsätter i `RunPending()`.
3. **Båda loopar** ska använda den: `GameServer.GameLoop` (telnet/SSH) och `CommandLoop` (konsol).
4. **Spelloopens egen `await`**: `RunGameLoopAsync` använder `Task.Delay`. Den ska i stället köras som en vanlig `while`-loop på en dedikerad tråd som väntar på nästa tick med `Thread.Sleep` eller en `ManualResetEventSlim`, och som tömmer kön mellan varven. (Annars kan loopens egna fortsättningar hamna på trådpoolen igen.)
5. **`async void` kvar** i världskoden, men nu kooperativt enkeltrådad: ingen ändring i `World/` behövs.
6. **Nätverkshanterarna** (`OnSshLogin`, `OnClientConnected`) hör hemma på nätverkstrådar. De ska skicka allt som rör spelstatus till loopen via `Post` och inte röra `ContainerRegistry` direkt.

Det som inte ändras: LLM-anropen (HTTP) körs fortfarande asynkront; det är bara fortsättningen efteråt som flyttas tillbaka till loopen.

## 5. Steg

1. **Kartläggning (läsning, ingen ändring).** Gå igenom `GameServer.Login.cs` och alla platser som anropas från trådpoolen mot `ContainerRegistry`, `ObjectManager` och `HeartbeatScheduler`. Lista varje anrop med tråd och fält. Resultat: en tabell i denna plan.
2. **Test som visar felet.** Skriv ett test som startar många NPC:er med en LLM som svarar efter en kort fördröjning och låter loopen och NPC:erna flytta objekt samtidigt, och som misslyckas med nuvarande kod (eller åtminstone visar fler undantag). Utan ett sådant test vet vi inte att lösningen hjälper.
3. **`GameLoopContext` med enhetstester** (`Post` från annan tråd körs på loopens tråd, ordningen bevaras, `RunPending` tömmer allt, ett undantag i en post stoppar inte nästa).
4. **Koppla in i båda loopar**, ett i taget. Börja med `GameServer`, kör alla tester, prova i en testserver (en spelare, Lily och Tom i gång) och jämför `perf`-utskriften före och efter.
5. **Nätverkshanterarna** (se punkt 6 ovan).
6. **Dokumentation** i CLAUDE.md: "Fortsättningar i världskoden körs på spelloopens tråd" och vad det betyder för den som skriver `async`-kod i `World/`.
7. **Uppföljning:** ta bort den extra vakten i `lily.cs`/`villager_tom.cs` bara om den visar sig överflödig. Gör inte detta i samma steg.

## 6. Risker och hur de hanteras

| Risk | Åtgärd |
|------|--------|
| En lång fortsättning (till exempel stor databasläsning) blockerar loopen | Mät med `perf`; fortsätt att köra nätverksanrop (HTTP/DB) utanför kontexten och byt tillbaka först efteråt |
| Dödläge om kod någonstans blockerar loopen och väntar på en `Task` | Sökningen gav inga blockerande väntningar; lägg till ett test eller en kompileringsregel mot `.Result`/`.Wait()` i `World/` |
| Fel i den nya kontexten fryser spelet | Ha en av/på-inställning (`GameLoop.ForceLoopThread`, standard av tills steg 4 är provat) så att ändringen går att rulla tillbaka utan ny build |
| Testerna kör utan kontext och beter sig annorlunda än spelet | Ge testvärlden samma `GameLoopContext` så att test och spel går lika |
| Hot reload byter ut en NPC medan en fortsättning väntar | Redan hanterat av `ObjectManager.Reload` (avregistrerar instansen); verifiera i steg 2 |

## 7. Beslut som behövs

1. **Alternativ:** B (rekommenderas) eller A eller C?
2. **Omfattning:** bara världskoden och loopen, eller även nätverkshanterarna (steg 5) i samma omgång?
3. **Av/på-inställning:** ska `GameLoop.ForceLoopThread` finnas, eller ska ändringen alltid gälla?

## 8. Genomförande

- Ändra bara det Mats godkänner, ett steg i taget.
- Stoppa servern före varje bygge och notera PID:erna.
- Efter varje steg: `dotnet test JitRealm.Tests`, kontrollera att `World/` kompilerar och prova i en isolerad testserver.
- Commit och push endast när Mats ber om det. Inga `Co-Authored-By`-rader.
