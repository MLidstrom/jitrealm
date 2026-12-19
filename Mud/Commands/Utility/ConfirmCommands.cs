namespace JitRealm.Mud.Commands.Utility;

/// <summary>yes: go ahead with what a wizard command just asked about.</summary>
public class YesCommand : CommandBase
{
    public override string Name => "yes";
    public override string Usage => "yes";
    public override string Description => "Answer yes to a question a command has just asked";
    public override string Category => "Utility";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        var pending = context.State.Confirmations.Take(context.PlayerId, DateTime.UtcNow);
        if (pending is null)
        {
            context.Output("There is nothing to confirm.");
            return;
        }

        if (context.GetPlayerLocation() != pending.Value.RoomId)
        {
            context.Output("You have left the room, so the question has lapsed. Run the command again.");
            return;
        }

        await pending.Value.Run(context);
    }
}

/// <summary>no: drop what a wizard command just asked about.</summary>
public class NoCommand : CommandBase
{
    public override string Name => "no";
    public override string Usage => "no";
    public override string Description => "Answer no to a question a command has just asked";
    public override string Category => "Utility";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        context.Output(context.State.Confirmations.Take(context.PlayerId, DateTime.UtcNow) is null
            ? "There is nothing to cancel."
            : "Cancelled.");
        return Task.CompletedTask;
    }
}
