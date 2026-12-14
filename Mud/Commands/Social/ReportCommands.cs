using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>Tell the wizards about a problem or a player.</summary>
public sealed class ReportCommand : CommandBase
{
    public override string Name => "report";
    public override string Usage => "report [<player>] <what happened>";
    public override string Description => "Report a problem or a player to the wizards";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return Task.CompletedTask;

        // A first word that names a player online is who it is about
        var about = context.State.Sessions.GetByPlayerName(args[0]);
        var aboutName = args.Length > 1 ? about?.PlayerName : null;
        var text = PlayerProfile.Clean(JoinArgs(args, aboutName is null ? 0 : 1), ReportLog.MaxLength);
        if (text is null)
        {
            context.Output($"Usage: {Usage}");
            return Task.CompletedTask;
        }

        var reporter = context.Session.PlayerName ?? "Someone";
        var report = new PlayerReport(DateTime.UtcNow, reporter, aboutName, text);

        if (context.State.Reports is { } log && !log.TryAdd(report))
        {
            context.Output($"You have just sent a report. Wait {ReportLog.MinSecondsBetween} seconds before the next.");
            return Task.CompletedTask;
        }

        // Wizards who are online see it at once
        var line = $"[Report] {reporter}{(aboutName is null ? "" : $" about {aboutName}")}: {text}";
        foreach (var wizard in context.State.Sessions.GetAll().Where(s => s.IsWizard && s.IsConnected))
            _ = wizard.WriteLineAsync(line);

        context.Output("Your report is sent to the wizards.");
        return Task.CompletedTask;
    }
}

/// <summary>Read the reports players have sent.</summary>
public sealed class ReportsCommand : CommandBase
{
    public override string Name => "reports";
    public override string Usage => "reports [<count>]";
    public override string Description => "Show the latest player reports (default 10)";
    public override string Category => "Wizard";
    public override bool IsWizardOnly => true;

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (context.State.Reports is not { } log)
        {
            context.Output("Reports are not set up.");
            return Task.CompletedTask;
        }

        var count = args.Length > 0 && int.TryParse(args[0], out var n) ? Math.Clamp(n, 1, 100) : 10;
        var reports = log.Recent(count);
        if (reports.Count == 0)
        {
            context.Output("No reports.");
            return Task.CompletedTask;
        }

        foreach (var r in reports)
            context.Output($"{r.Time:yyyy-MM-dd HH:mm} {r.Reporter}{(r.About is null ? "" : $" about {r.About}")}: {r.Text}");
        return Task.CompletedTask;
    }
}
