using System.Text.RegularExpressions;

namespace JitRealm.Mud.Commands.Wizard;

/// <summary>
/// Shared utility for editing room source files.
/// Used by dig, link, and unlink commands to modify exits.
/// </summary>
public static class RoomFileEditor
{
    /// <summary>
    /// Result of a room file edit operation.
    /// </summary>
    public record EditResult(bool Success, string? ErrorMessage = null);

    /// <summary>
    /// Add an exit to a room's Exits property.
    /// </summary>
    public static async Task<EditResult> AddExitAsync(string roomFilePath, string direction, string targetRoom)
    {
        if (!File.Exists(roomFilePath))
        {
            return new EditResult(false, $"Room file not found: {roomFilePath}");
        }

        var content = await File.ReadAllTextAsync(roomFilePath);

        // Check if exit already exists
        var existingExits = ParseExits(content);
        var normalizedDir = DirectionHelper.NormalizeDirection(direction);

        if (existingExits.ContainsKey(normalizedDir))
        {
            return new EditResult(false, $"Exit '{normalizedDir}' already exists in this room.");
        }

        // Find and modify the Exits property
        var modifiedContent = AddExitToContent(content, normalizedDir, targetRoom);

        if (modifiedContent is null)
        {
            return new EditResult(false, "Could not find Exits property in room file. Is it using the standard pattern?");
        }

        await File.WriteAllTextAsync(roomFilePath, FloorPlanEditor.AddDoor(modifiedContent, normalizedDir));
        return new EditResult(true);
    }

    /// <summary>
    /// Remove an exit from a room's Exits property.
    /// </summary>
    public static async Task<EditResult> RemoveExitAsync(string roomFilePath, string direction)
    {
        if (!File.Exists(roomFilePath))
        {
            return new EditResult(false, $"Room file not found: {roomFilePath}");
        }

        var content = await File.ReadAllTextAsync(roomFilePath);

        // Check if exit exists
        var existingExits = ParseExits(content);
        var normalizedDir = DirectionHelper.NormalizeDirection(direction);

        if (!existingExits.ContainsKey(normalizedDir))
        {
            return new EditResult(false, $"No exit '{normalizedDir}' in this room.");
        }

        // Find and modify the Exits property
        var modifiedContent = RemoveExitFromContent(content, normalizedDir);

        if (modifiedContent is null)
        {
            return new EditResult(false, "Could not modify Exits property in room file.");
        }

        modifiedContent = RemoveHiddenExit(modifiedContent, normalizedDir);
        modifiedContent = FloorPlanEditor.RemoveDoor(modifiedContent, normalizedDir);

        await File.WriteAllTextAsync(roomFilePath, modifiedContent);
        return new EditResult(true);
    }

    /// <summary>
    /// Hide an existing exit by adding it to the room's HiddenExits property, creating it if needed.
    /// </summary>
    public static async Task<EditResult> HideExitAsync(string roomFilePath, string direction)
    {
        if (!File.Exists(roomFilePath))
        {
            return new EditResult(false, $"Room file not found: {roomFilePath}");
        }

        var content = await File.ReadAllTextAsync(roomFilePath);
        var entry = $"\"{DirectionHelper.NormalizeDirection(direction)}\"";
        string modifiedContent;

        var hidden = HiddenExitsPattern.Match(content);
        if (hidden.Success)
        {
            var entries = SplitEntries(hidden.Groups[2].Value);
            if (!entries.Contains(entry, StringComparer.OrdinalIgnoreCase))
                entries.Add(entry);

            modifiedContent = ReplaceEntries(content, hidden, entries);
        }
        else if (Regex.IsMatch(content, @"\bHiddenExits\b"))
        {
            return new EditResult(false, "HiddenExits is not using the standard pattern. Add the exit by hand.");
        }
        else
        {
            // Insert the property after the statement that declares the exit dictionary
            var exits = Regex.Match(content, @"\bExits\s*(?:=>|=)\s*new[^{;]*\{[^}]*\}[ \t]*;");
            if (!exits.Success)
                return new EditResult(false, "Could not find Exits property in room file.");

            var newLine = content.Contains("\r\n") ? "\r\n" : "\n";
            var property = $"{newLine}{newLine}    public override IReadOnlySet<string> HiddenExits => " +
                           $"new HashSet<string> {{ {entry} }};";
            modifiedContent = content.Insert(exits.Index + exits.Length, property);
        }

        await File.WriteAllTextAsync(roomFilePath, modifiedContent);
        return new EditResult(true);
    }

    private static readonly Regex HiddenExitsPattern = new(
        @"(\bHiddenExits\s*(?:=>|=)\s*new\s*(?:HashSet<string>)?\s*(?:\([^()]*\))?\s*\{)([^}]*)\}",
        RegexOptions.Singleline);

    private static List<string> SplitEntries(string content) =>
        content.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static string ReplaceEntries(string content, Match match, List<string> entries)
    {
        var joined = entries.Count > 0 ? $" {string.Join(", ", entries)} " : " ";
        var replacement = match.Groups[1].Value + joined + "}";
        return content[..match.Index] + replacement + content[(match.Index + match.Length)..];
    }

    // A removed exit must not stay hidden, or a later link in that direction would be hidden too
    private static string RemoveHiddenExit(string content, string direction)
    {
        var hidden = HiddenExitsPattern.Match(content);
        if (!hidden.Success)
            return content;

        var entries = SplitEntries(hidden.Groups[2].Value);
        var removed = entries.RemoveAll(e => e.Equals($"\"{direction}\"", StringComparison.OrdinalIgnoreCase));
        return removed > 0 ? ReplaceEntries(content, hidden, entries) : content;
    }

    /// <summary>
    /// Check if a room file has a specific exit.
    /// </summary>
    public static bool HasExit(string roomFilePath, string direction)
    {
        if (!File.Exists(roomFilePath))
            return false;

        var content = File.ReadAllText(roomFilePath);
        var exits = ParseExits(content);
        return exits.ContainsKey(DirectionHelper.NormalizeDirection(direction));
    }

    /// <summary>
    /// Get all exits from a room file.
    /// </summary>
    public static Dictionary<string, string> GetExits(string roomFilePath)
    {
        if (!File.Exists(roomFilePath))
            return new Dictionary<string, string>();

        var content = File.ReadAllText(roomFilePath);
        return ParseExits(content);
    }

    /// <summary>
    /// Parse exits from room file content.
    /// Handles both dictionary initializer styles.
    /// </summary>
    private static Dictionary<string, string> ParseExits(string content)
    {
        var exits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Pattern 1: new Dictionary<string, string> { ["dir"] = "target", ... }
        // Pattern 2: new Dictionary<string, string>() { ... } (with parentheses)
        // Pattern 3: new() { ["dir"] = "target", ... }
        // All can span multiple lines, parentheses are optional
        var dictPattern = @"\bExits\s*(?:=>|=)\s*new\s*(?:Dictionary<string,\s*string>)?\s*(?:\(\s*\))?\s*\{([^}]*)\}";
        var match = Regex.Match(content, dictPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (match.Success)
        {
            // An exit that is commented out, as in the templates, is not one
            var dictContent = Regex.Replace(match.Groups[1].Value, @"//[^\n]*", "");

            // Match individual entries: ["key"] = "value"
            var entryPattern = @"\[\s*""([^""]+)""\s*\]\s*=\s*""([^""]+)""";
            var entries = Regex.Matches(dictContent, entryPattern);

            foreach (Match entry in entries)
            {
                var dir = entry.Groups[1].Value;
                var target = entry.Groups[2].Value;
                exits[dir] = target;
            }
        }

        return exits;
    }

    /// <summary>
    /// Add an exit entry to the Exits property content.
    /// </summary>
    private static string? AddExitToContent(string content, string direction, string targetRoom)
    {
        // Find the Exits property with dictionary initializer (parentheses optional)
        var dictPattern = @"(\bExits\s*(?:=>|=)\s*new\s*(?:Dictionary<string,\s*string>)?\s*(?:\(\s*\))?\s*\{)([^}]*)(\})";
        var match = Regex.Match(content, dictPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (!match.Success)
            return null;

        var prefix = match.Groups[1].Value;
        var existingContent = match.Groups[2].Value;
        var suffix = match.Groups[3].Value;

        // Determine formatting based on existing content
        var newEntry = $"[\"{direction}\"] = \"{targetRoom}\"";

        string newContent;
        if (string.IsNullOrWhiteSpace(existingContent))
        {
            // Empty dictionary - add with newline formatting
            newContent = $"{prefix}\n        {newEntry}\n    {suffix}";
        }
        else
        {
            // Has existing entries - match indentation and add comma
            var trimmed = existingContent.TrimEnd();
            if (!trimmed.EndsWith(","))
            {
                trimmed += ",";
            }

            // Detect indentation from existing content
            var indentMatch = Regex.Match(existingContent, @"\n(\s+)\[");
            var indent = indentMatch.Success ? indentMatch.Groups[1].Value : "        ";

            newContent = $"{prefix}{trimmed}\n{indent}{newEntry}\n    {suffix}";
        }

        return content.Substring(0, match.Index) + newContent + content.Substring(match.Index + match.Length);
    }

    /// <summary>
    /// Remove an exit entry from the Exits property content.
    /// </summary>
    private static string? RemoveExitFromContent(string content, string direction)
    {
        // The entry and its own comma, but not one that is commented out
        var entryPattern = $@"(?<!//[^\n]*)\[\s*""{Regex.Escape(direction)}""\s*\]\s*=\s*""[^""]*""[ \t]*,?[ \t]*";

        // First try to find the Exits dictionary (parentheses optional)
        var dictPattern = @"(\bExits\s*(?:=>|=)\s*new\s*(?:Dictionary<string,\s*string>)?\s*(?:\(\s*\))?\s*\{)([^}]*)(\})";
        var dictMatch = Regex.Match(content, dictPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (!dictMatch.Success)
            return null;

        var prefix = dictMatch.Groups[1].Value;
        var dictContent = dictMatch.Groups[2].Value;
        var suffix = dictMatch.Groups[3].Value;

        // Remove the entry and the line it leaves empty. Nothing else is moved, so that no line can
        // end up inside a comment; a comma after the last entry is allowed
        var modifiedDictContent = Regex.Replace(dictContent, entryPattern, "", RegexOptions.IgnoreCase);
        modifiedDictContent = Regex.Replace(modifiedDictContent, @"\r?\n[ \t]*(?=\r?\n)", "");

        var newContent = prefix + modifiedDictContent + suffix;
        return content.Substring(0, dictMatch.Index) + newContent + content.Substring(dictMatch.Index + dictMatch.Length);
    }

    /// <summary>
    /// Get the blueprint ID from a room file path.
    /// E.g., "C:\...\World\Rooms\tavern.cs" -> "Rooms/tavern"
    /// </summary>
    public static string? GetBlueprintIdFromPath(string filePath, string worldRoot)
    {
        try
        {
            var relativePath = Path.GetRelativePath(worldRoot, filePath);
            // Normalize to forward slashes and remove .cs extension
            var blueprintId = relativePath.Replace('\\', '/');
            if (blueprintId.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                blueprintId = blueprintId[..^3];
            }
            return blueprintId;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Get the file path from a blueprint ID.
    /// E.g., "Rooms/tavern" -> "C:\...\World\Rooms\tavern.cs"
    /// </summary>
    public static string GetFilePathFromBlueprintId(string blueprintId, string worldRoot)
    {
        var path = blueprintId.Replace('/', Path.DirectorySeparatorChar);
        if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            path += ".cs";
        }
        return Path.Combine(worldRoot, path);
    }
}
