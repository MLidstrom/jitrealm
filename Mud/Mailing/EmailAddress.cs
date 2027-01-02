using System.Globalization;
using System.Text.RegularExpressions;

namespace JitRealm.Mud.Mailing;

/// <summary>An email address as it is stored, compared and sent to.</summary>
public static class EmailAddress
{
    public const int MaxLength = 254;

    // Quoted names and comments are allowed by the standard but used by nobody; without them no
    // address can hold a line break, a comma or anything else that means something to a mail server
    private static readonly Regex Pattern = new(
        @"^(?!\.)(?!.*\.\.)[a-z0-9.!#$%&'*+/=?^_`{|}~-]{1,64}(?<!\.)@(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z][a-z0-9-]{0,61}[a-z0-9]\z",
        RegexOptions.CultureInvariant);

    /// <summary>The address in lower case and without spaces around it, or null when it is not one.</summary>
    public static string? Normalize(string? text)
    {
        var address = text?.Trim().ToLowerInvariant();
        if (address is not { Length: > 0 and <= MaxLength })
            return null;

        var at = address.LastIndexOf('@');
        if (at < 1)
            return null;

        try
        {
            // A domain such as räksmörgås.se is stored the way it is looked up
            address = address[..(at + 1)] + new IdnMapping().GetAscii(address[(at + 1)..]);
        }
        catch (ArgumentException)
        {
            return null;
        }

        return address.Length <= MaxLength && Pattern.IsMatch(address) ? address : null;
    }
}
