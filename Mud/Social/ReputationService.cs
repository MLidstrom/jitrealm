using System.Collections.Concurrent;
using JitRealm.Mud.Players;

namespace JitRealm.Mud.Social;

public enum MarkResult { Done, NoSuchPlayer, Yourself, TooNew, AlreadyToday }

/// <summary>What the village thinks of a player.</summary>
public sealed record Standing(int Score, int Praise, int Warnings, string Title, string? Note);

/// <summary>
/// Reputation with the village. It is built from presence (time spent here) and from what other players say
/// (<c>praise</c>, <c>warn</c>). It takes nothing from anyone: it only colours how the village talks to a player.
/// Marks are kept in the account file, so they reach players who are away. The standing of those who are
/// logged in is cached, since the NPC prompts are built without waiting for a file.
/// </summary>
public sealed class ReputationService
{
    public const int PresenceCap = 20;
    public const int PointsPerMark = 3;
    public const int MarkDays = 90;
    public const int WizardScore = 20;
    public const int MaxMarks = 50;
    public const int MinHoursToMark = 1;

    private readonly PlayerAccountService _accounts;
    private readonly ConcurrentDictionary<string, Standing> _cache = new(StringComparer.OrdinalIgnoreCase);

    public ReputationService(PlayerAccountService accounts)
    {
        _accounts = accounts;
    }

    /// <summary>Score for "well known" and "one of the village": the shops give a discount from these.</summary>
    public const int WellKnownScore = 10, VillagerScore = 20;
    public const int WellKnownDiscount = 5, VillagerDiscount = 10;

    /// <summary>
    /// What a shop takes off a purchase, in percent. Only ever a discount: strangers and the
    /// distrusted pay the ordinary price.
    /// </summary>
    public static int DiscountPercent(Standing? standing) => standing switch
    {
        null => 0,
        { Score: >= VillagerScore } => VillagerDiscount,
        { Score: >= WellKnownScore } => WellKnownDiscount,
        _ => 0
    };

    /// <summary>The cached standing of a player who is logged in, or null.</summary>
    public Standing? Cached(string name) => _cache.GetValueOrDefault(name);

    /// <summary>What an NPC is told about the player, or null for someone the village does not know yet.</summary>
    public string? NoteFor(string name) => Cached(name)?.Note;

    public void Forget(string name) => _cache.TryRemove(name, out _);

    public async Task<Standing?> RefreshAsync(string name)
    {
        var data = await _accounts.LoadPlayerDataAsync(name);
        if (data is null) return null;

        var standing = Compute(data, DateTimeOffset.UtcNow);
        _cache[data.Name] = standing;
        return standing;
    }

    public async Task<Standing?> GetAsync(string name)
    {
        var data = await _accounts.LoadPlayerDataAsync(name);
        return data is null ? null : Compute(data, DateTimeOffset.UtcNow);
    }

    public static Standing Compute(PlayerAccountData data, DateTimeOffset now)
    {
        var hours = Hours(data);
        var presence = Math.Min(PresenceCap, (int)(hours / 2));

        var recent = data.Marks.Where(m => now - m.At <= TimeSpan.FromDays(MarkDays)).ToList();
        var praise = recent.Count(m => m.Praise);
        var warnings = recent.Count(m => !m.Praise);
        // A wizard is always one of the village; what others say does not change that
        var score = data.IsWizard ? WizardScore : presence + PointsPerMark * (praise - warnings);

        // One warning proves nothing: it takes two different players, and a lead over the praise
        var title = score switch
        {
            _ when !data.IsWizard && warnings >= 2 && score <= -PointsPerMark => "distrusted",
            >= 20 => "one of the village",
            >= 10 => "well known",
            >= 3 => "a familiar face",
            _ => "a stranger"
        };

        var note = title switch
        {
            "distrusted" => "has a poor name in the village: several people have warned of them",
            "one of the village" => "is trusted and well liked in the village",
            "well known" => "is well known and liked in the village",
            "a familiar face" => "is a familiar face in the village",
            _ => null
        };

        return new Standing(score, praise, warnings, title, note);
    }

    /// <summary>Say something good or bad of a player. Once a day for the same player, and only after an hour of play.</summary>
    public async Task<MarkResult> MarkAsync(string from, string to, bool praise)
    {
        var giver = await _accounts.LoadPlayerDataAsync(from);
        var target = await _accounts.LoadPlayerDataAsync(to);
        if (giver is null || target is null) return MarkResult.NoSuchPlayer;
        if (string.Equals(giver.Name, target.Name, StringComparison.OrdinalIgnoreCase)) return MarkResult.Yourself;
        if (Hours(giver) < MinHoursToMark && !giver.IsWizard) return MarkResult.TooNew;

        var result = MarkResult.Done;
        var now = DateTimeOffset.UtcNow;
        await _accounts.UpdateAsync(target.Name, account =>
        {
            if (account.Marks.Any(m => string.Equals(m.From, giver.Name, StringComparison.OrdinalIgnoreCase) &&
                                       now - m.At < TimeSpan.FromDays(1)))
            {
                result = MarkResult.AlreadyToday;
                return;
            }

            account.Marks.RemoveAll(m => string.Equals(m.From, giver.Name, StringComparison.OrdinalIgnoreCase) && now - m.At > TimeSpan.FromDays(MarkDays));
            account.Marks.Add(new ReputationMark { From = giver.Name, At = now, Praise = praise });
            while (account.Marks.Count > MaxMarks) account.Marks.RemoveAt(0);
        });

        if (result == MarkResult.Done && _cache.ContainsKey(target.Name))
            await RefreshAsync(target.Name);
        return result;
    }

    private static double Hours(PlayerAccountData data) =>
        data.State.TryGetValue("total_playtime", out var t) && t.TryGetInt64(out var ticks)
            ? TimeSpan.FromTicks(Math.Max(0, ticks)).TotalHours : 0;
}
