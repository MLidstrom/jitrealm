namespace JitRealm.Mud.Players;

/// <summary>
/// The steps of the in-game <c>password</c> command: the current password, the new one, and the
/// new one again. Each line the player types goes to <see cref="AdvanceAsync"/>, which says what to
/// show and whether to keep asking, so the same dialog serves telnet sessions and the console.
/// </summary>
public sealed class PasswordChange(PlayerAccountService accounts, string player)
{
    private enum Step { Current, New, Confirm }

    /// <summary>What to show after a line: an optional message, and the next prompt (null when done).</summary>
    public readonly record struct Reply(string? Message, string? Prompt);

    private Step _step = Step.Current;
    private string _newPassword = "";

    public const string FirstPrompt = "Current password: ";

    public async Task<Reply> AdvanceAsync(string? line)
    {
        if (string.IsNullOrEmpty(line))
            return new Reply("Cancelled. Nothing was changed.", null);

        switch (_step)
        {
            case Step.Current:
                if (!await accounts.ValidateCredentialsAsync(player, line))
                    return new Reply("That is not your password. Nothing was changed.", null);

                _step = Step.New;
                return new Reply(null, "New password: ");

            case Step.New:
                var error = PlayerAccountService.ValidatePassword(line);
                if (error is not null)
                    return new Reply(error, "New password: ");

                _newPassword = line;
                _step = Step.Confirm;
                return new Reply(null, "Repeat the new password: ");

            default:
                if (line != _newPassword)
                    return new Reply("The passwords differ. Nothing was changed.", null);

                await accounts.SetPasswordAsync(player, _newPassword);
                return new Reply("Password changed.", null);
        }
    }
}
