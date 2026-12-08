# NPC Port Implementation Guide

This document describes how to implement a dedicated NPC control port in JitRealm to support externally-controlled NPCs via TelnetProxyLLM.

## Overview

TelnetProxyLLM can spawn AI-controlled NPCs that connect to JitRealm via telnet. These NPCs need a separate port that:
1. Does not require login/authentication
2. Automatically creates or attaches to an NPC object
3. Routes commands through the NPC rather than a player

## Architecture

```
TelnetProxyLLM                         JitRealm
+------------------+                   +------------------+
| spawn Guard ...  |                   |                  |
|        |         |                   |  Port 4000       |
|        v         |                   |  (Players)       |
| NpcSession       |----telnet-------->|  - Login required|
|  - Name: Guard   |                   |  - Creates Player|
|  - Personality   |                   |                  |
|  - LLM control   |----telnet-------->|  Port 4001       |
+------------------+   (NPC port)      |  (NPCs)          |
                                       |  - No login      |
                                       |  - Auto-attach   |
                                       +------------------+
```

## Implementation Steps

### 1. Add NPC Port Configuration

In `appsettings.json` or environment variables:
```json
{
  "Network": {
    "PlayerPort": 4000,
    "NpcPort": 4001
  }
}
```

### 2. Create NPC Connection Handler

Create a new file `Mud/Network/NpcServer.cs`:

```csharp
using System.Net;
using System.Net.Sockets;

namespace JitRealm.Mud.Network;

public sealed class NpcServer
{
    private readonly TcpListener _listener;
    private readonly WorldState _world;
    private readonly int _port;

    public NpcServer(int port, WorldState world)
    {
        _port = port;
        _world = world;
        _listener = new TcpListener(IPAddress.Any, port);
    }

    public async Task StartAsync(CancellationToken ct)
    {
        _listener.Start();
        Console.WriteLine($"NPC port listening on {_port}");

        while (!ct.IsCancellationRequested)
        {
            var client = await _listener.AcceptTcpClientAsync(ct);
            _ = HandleNpcConnectionAsync(client, ct);
        }
    }

    private async Task HandleNpcConnectionAsync(TcpClient client, CancellationToken ct)
    {
        var stream = client.GetStream();
        var reader = new StreamReader(stream);
        var writer = new StreamWriter(stream) { AutoFlush = true };

        try
        {
            // Send greeting and request NPC name
            await writer.WriteLineAsync("NPC Control Port. Enter NPC name:");

            var npcName = await reader.ReadLineAsync(ct);
            if (string.IsNullOrWhiteSpace(npcName))
            {
                await writer.WriteLineAsync("Invalid name. Disconnecting.");
                return;
            }

            // Find or create NPC
            var npc = await FindOrCreateNpcAsync(npcName.Trim());
            if (npc == null)
            {
                await writer.WriteLineAsync($"Failed to create NPC '{npcName}'. Disconnecting.");
                return;
            }

            await writer.WriteLineAsync($"Connected as {npc.Name}. You are in {npc.Location}.");

            // Create NPC session and run command loop
            var session = new NpcSession(npc, client, _world);
            await session.RunAsync(ct);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"NPC connection error: {ex.Message}");
        }
        finally
        {
            client.Dispose();
        }
    }

    private async Task<INpc?> FindOrCreateNpcAsync(string name)
    {
        // First, try to find an existing NPC with this name that isn't already controlled
        var existing = _world.FindNpcByName(name);
        if (existing != null && !existing.IsExternallyControlled)
        {
            existing.IsExternallyControlled = true;
            return existing;
        }

        // Create a new NPC from a generic template
        var npc = await _world.Objects.LoadAsync<INpc>("npcs/generic_npc.cs", _world);
        if (npc != null)
        {
            npc.SetName(name);
            npc.IsExternallyControlled = true;

            // Place in default location (village square or similar)
            var startRoom = await _world.Objects.LoadAsync<IRoom>("Rooms/village_square.cs", _world);
            startRoom?.AddObject(npc);
        }

        return npc;
    }
}
```

### 3. Create NPC Session Handler

Create `Mud/Network/NpcSession.cs`:

```csharp
using System.Net.Sockets;

namespace JitRealm.Mud.Network;

public sealed class NpcSession
{
    private readonly INpc _npc;
    private readonly TcpClient _client;
    private readonly WorldState _world;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    public NpcSession(INpc npc, TcpClient client, WorldState world)
    {
        _npc = npc;
        _client = client;
        _world = world;
        var stream = client.GetStream();
        _reader = new StreamReader(stream);
        _writer = new StreamWriter(stream) { AutoFlush = true };
    }

    public async Task RunAsync(CancellationToken ct)
    {
        // Subscribe to room events so NPC sees what happens
        _npc.OnMessage += async (msg) => await _writer.WriteLineAsync(msg);

        try
        {
            while (!ct.IsCancellationRequested && _client.Connected)
            {
                var line = await _reader.ReadLineAsync(ct);
                if (line == null) break;

                if (string.IsNullOrWhiteSpace(line)) continue;

                // Execute command as the NPC
                await ExecuteNpcCommandAsync(line.Trim());
            }
        }
        finally
        {
            _npc.IsExternallyControlled = false;
            _npc.OnMessage -= async (msg) => await _writer.WriteLineAsync(msg);
        }
    }

    private async Task ExecuteNpcCommandAsync(string command)
    {
        // Parse and execute using existing command infrastructure
        // but with the NPC as the actor instead of a player

        var ctx = new NpcCommandContext(_npc, _world, _writer);
        await _world.CommandProcessor.ExecuteAsync(ctx, command);
    }
}
```

### 4. Add NPC Interface Extensions

Extend `INpc` or `ILiving` interface:

```csharp
public interface INpc : ILiving
{
    // ... existing members ...

    /// <summary>
    /// True if this NPC is being controlled externally (via NPC port).
    /// When true, the built-in AI should not make decisions.
    /// </summary>
    bool IsExternallyControlled { get; set; }

    /// <summary>
    /// Event fired when the NPC should receive output (room messages, etc.)
    /// </summary>
    event Func<string, Task>? OnMessage;
}
```

### 5. Modify AI to Respect External Control

In your NPC AI loop (e.g., `NpcBrain.cs` or `NpcCommandExecutor.cs`):

```csharp
public async Task ThinkAsync(INpc npc, IMudContext ctx)
{
    // Skip AI processing if externally controlled
    if (npc.IsExternallyControlled)
        return;

    // ... existing AI logic ...
}
```

### 6. Wire Up in GameServer

In `GameServer.cs` or your main startup:

```csharp
public async Task StartAsync()
{
    // Start player server
    var playerServer = new PlayerServer(_settings.PlayerPort, _world);
    _ = playerServer.StartAsync(_cts.Token);

    // Start NPC server
    var npcServer = new NpcServer(_settings.NpcPort, _world);
    _ = npcServer.StartAsync(_cts.Token);

    // ... rest of initialization ...
}
```

## Protocol

The NPC port uses a simple text protocol:

### Connection Flow
```
Server: NPC Control Port. Enter NPC name:
Client: Guard
Server: Connected as Guard. You are in Village Square.
Server: [Room description and any ongoing activity]
```

### Commands
NPCs use the same commands as players:
- `look` - Look around
- `say <message>` - Speak
- `emote <action>` - Perform an emote
- `north`, `south`, `east`, `west` - Move
- `examine <thing>` - Examine something
- `inventory` - Check inventory
- etc.

### Output
The NPC receives all room output:
- Other characters speaking
- Characters entering/leaving
- Combat messages
- Environmental descriptions

## TelnetProxyLLM Configuration

When running TelnetProxyLLM to control JitRealm NPCs:

```bash
# Environment variables
UPSTREAM_HOST=localhost
UPSTREAM_PORT=4000        # Player port (for player proxy sessions)
NPC_UPSTREAM_PORT=4001    # NPC port (for spawned NPCs)
OLLAMA_MODEL=llama3
OLLAMA_URL=http://localhost:11434/
```

Then in the TelnetProxyLLM console:
```
spawn Guard A vigilant town guard who patrols and greets travelers
spawn Merchant A friendly shopkeeper who haggles over prices
spawn Bard A traveling musician who sings songs and tells stories
```

## Security Considerations

1. **Bind NPC port to localhost only** if TelnetProxyLLM runs on the same machine
2. **Rate limit** NPC connections to prevent abuse
3. **Limit NPC count** per source IP
4. **Validate NPC names** (no special characters, reasonable length)
5. **Consider authentication** via shared secret if needed:
   ```
   Server: NPC Control Port. Enter secret:
   Client: <shared-secret>
   Server: Enter NPC name:
   ```

## Testing

1. Start JitRealm with both ports enabled
2. Test manually with telnet:
   ```
   telnet localhost 4001
   Guard
   look
   say Hello, traveler!
   ```
3. Start TelnetProxyLLM and spawn NPCs
4. Connect as a player and interact with the AI-controlled NPCs
