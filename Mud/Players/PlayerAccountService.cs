using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Mailing;
using JitRealm.Mud.Persistence;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Players;

/// <summary>A password as it is stored.</summary>
public sealed record PasswordSecret(string Hash, string Salt);

/// <summary>
/// Service for managing player accounts - creation, authentication, and persistence.
/// Player files are stored at players/{first_letter}/{name}.json.
/// </summary>
public sealed class PlayerAccountService
{
    // One per account file, shared by all instances: whoever changes an account must see
    // the changes made before, or they are lost when the file is written
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new(StringComparer.OrdinalIgnoreCase);

    private readonly string _playersDirectory;
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// Fully-qualified path to the players directory used by this instance.
    /// </summary>
    public string PlayersDirectory => _playersDirectory;

    /// <summary>
    /// Minimum player name length.
    /// </summary>
    public const int MinNameLength = 3;

    /// <summary>
    /// Maximum player name length.
    /// </summary>
    public const int MaxNameLength = 20;

    /// <summary>
    /// Shortest and longest new password. Logging in does not check, so older passwords keep working.
    /// </summary>
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    // Stored as "pbkdf2-sha256$<iterations>$<base64 hash>". Older accounts hold a bare
    // base64 SHA256 hash and are upgraded on their next successful login.
    private const string HashPrefix = "pbkdf2-sha256";
    private const int HashIterations = 600_000;
    private const int HashBytes = 32;

    public PlayerAccountService(DriverSettings settings)
    {
        // IMPORTANT:
        // Use the current working directory as the base for relative paths so running from the repo root
        // finds existing player files under ./players. AppContext.BaseDirectory points at bin/{config}/{framework}/,
        // which would create a separate players directory in the output folder and make logins "not found".
        _playersDirectory = DataPath.Resolve(settings.Paths.PlayersDirectory);
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        // Ensure players directory exists
        Directory.CreateDirectory(_playersDirectory);
    }

    /// <summary>
    /// Check if a player account exists.
    /// </summary>
    public Task<bool> PlayerExistsAsync(string name)
    {
        if (!IsStorableName(name))
            return Task.FromResult(false);

        var filePath = GetPlayerFilePath(name);
        return Task.FromResult(File.Exists(filePath));
    }

    /// <summary>
    /// Returns true if any player account files exist on disk.
    /// Useful for first-run UX (prompt users to create a player).
    /// </summary>
    public bool AnyPlayersExist()
    {
        try
        {
            return Directory.EnumerateFiles(_playersDirectory, "*.json", SearchOption.AllDirectories).Any();
        }
        catch (Exception ex)
        {
            Log.For("Players").LogDebug(ex, "Could not look for player files in {Directory}", _playersDirectory);
            return false;
        }
    }

    /// <summary>The names of all accounts, from the file names under the players directory.</summary>
    public IReadOnlyList<string> AllNames()
    {
        try
        {
            return Directory.EnumerateFiles(_playersDirectory, "*.json", SearchOption.AllDirectories)
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.IsNullOrEmpty(n))
                .Select(n => n!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            Log.For("Players").LogDebug(ex, "Could not list player files in {Directory}", _playersDirectory);
            return Array.Empty<string>();
        }
    }

    // \z and not $: $ also matches before a final line break
    private static readonly Regex NamePattern = new(@"^[a-zA-Z][a-zA-Z0-9]*\z", RegexOptions.CultureInvariant);

    // Windows treats these as devices, not as files or directories
    private static readonly HashSet<string> DeviceNames = new(
        new[] { "con", "prn", "aux", "nul" }.Concat(Enumerable.Range(0, 10).SelectMany(i => new[] { $"com{i}", $"lpt{i}" })),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// True when a name may be used in a file path. Names come from whoever is connected, so
    /// every path is built through this: letters and digits only, never a separator or a root.
    /// </summary>
    public static bool IsStorableName(string? name) =>
        name is { Length: >= MinNameLength and <= MaxNameLength }
        && NamePattern.IsMatch(name)
        && !DeviceNames.Contains(name);

    /// <summary>
    /// Validate a player name.
    /// </summary>
    /// <returns>Error message or null if valid.</returns>
    public static string? ValidatePlayerName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Name cannot be empty.";

        if (name.Length < MinNameLength)
            return $"Name must be at least {MinNameLength} characters.";

        if (name.Length > MaxNameLength)
            return $"Name cannot be longer than {MaxNameLength} characters.";

        if (!NamePattern.IsMatch(name))
            return "Name must start with a letter and contain only letters and numbers.";

        if (string.Equals(name, ReservedRegistrationName, StringComparison.OrdinalIgnoreCase) || DeviceNames.Contains(name))
            return "That name is reserved.";

        return null;
    }

    /// <summary>
    /// Validate the name of a player about to be created. Reserved names are only refused here,
    /// so that an account that already has one can still log in.
    /// </summary>
    public static string? ValidateNewPlayerName(string name, IEnumerable<string> reserved) =>
        ValidatePlayerName(name)
        ?? (reserved.Contains(name, StringComparer.OrdinalIgnoreCase) ? "That name is reserved." : null);

    /// <summary>
    /// Validate a password.
    /// </summary>
    /// <returns>Error message or null if valid.</returns>
    public static string? ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
            return "Password cannot be empty.";

        if (password.Length < MinPasswordLength)
            return $"Password must be at least {MinPasswordLength} characters.";

        if (password.Length > MaxPasswordLength)
            return $"Password cannot be longer than {MaxPasswordLength} characters.";

        return null;
    }

    /// <summary>Hash a password the way it is stored.</summary>
    public static async Task<PasswordSecret> HashPasswordAsync(string password)
    {
        var salt = GenerateSalt();
        return new PasswordSecret(await HashingAsync(() => HashPassword(password, salt)), salt);
    }

    /// <summary>
    /// Create a new player account. Without an address the player logs in with the name.
    /// </summary>
    public async Task<PlayerAccountData> CreateAccountAsync(string name, string password, string? email = null) =>
        await TryCreateAccountAsync(name, await HashPasswordAsync(password), email)
        ?? throw new InvalidOperationException("That name or address is taken.");

    /// <summary>Create a player whose password is already hashed. Null when the name or the address is taken.</summary>
    public async Task<PlayerAccountData?> TryCreateAccountAsync(string name, PasswordSecret password, string? email)
    {
        await EmailLock.WaitAsync();
        try
        {
            if (await PlayerExistsAsync(name) || email is not null && await FindByEmailAsync(email) is not null)
                return null;

            var account = new PlayerAccountData
            {
                Name = name,
                Email = email,
                PasswordHash = password.Hash,
                PasswordSalt = password.Salt,
                CreatedAt = DateTimeOffset.UtcNow,
                LastLogin = DateTimeOffset.UtcNow,
                IsWizard = false
            };

            // First the index: an entry without an account means nothing, an account without one cannot log in
            if (email is not null)
                await AtomicFile.WriteTextAsync(EmailIndexPath(email), name);
            await SavePlayerDataAsync(name, account);
            return account;
        }
        finally
        {
            EmailLock.Release();
        }
    }

    // One for all instances: an address belongs to one player, also when two ask for it at once
    private static readonly SemaphoreSlim EmailLock = new(1, 1);

    // One small file per address, named by its hash, holding the player's name. Not .json, which is what
    // the accounts are found by. The account decides: an entry that does not agree with it counts for nothing.
    private string EmailIndexPath(string email) =>
        Path.Combine(_playersDirectory, "emails", SecretToken.HashOf(email) + ".txt");

    /// <summary>The account that logs in with an address, or null.</summary>
    public async Task<PlayerAccountData?> FindByEmailAsync(string email)
    {
        if (EmailAddress.Normalize(email) is not { } address)
            return null;

        var path = EmailIndexPath(address);
        if (!File.Exists(path))
            return null;

        var account = await LoadPlayerDataAsync((await File.ReadAllTextAsync(path)).Trim());
        return account?.Email == address ? account : null;
    }

    /// <summary>
    /// Give an account a confirmed address in place of the one it had. False when it belongs to
    /// another player or there is no such account.
    /// </summary>
    public async Task<bool> SetEmailAsync(string name, string email)
    {
        var address = EmailAddress.Normalize(email) ?? throw new ArgumentException("Not an email address.", nameof(email));
        await EmailLock.WaitAsync();
        try
        {
            if (await LoadPlayerDataAsync(name) is not { } account)
                return false;
            if (await FindByEmailAsync(address) is { } owner)
                return owner.Name.Equals(account.Name, StringComparison.OrdinalIgnoreCase);

            await AtomicFile.WriteTextAsync(EmailIndexPath(address), account.Name);
            var old = account.Email;
            if (!await UpdateAsync(name, a => a.Email = address))
                return false;
            if (old is not null)
                File.Delete(EmailIndexPath(old));
            return true;
        }
        finally
        {
            EmailLock.Release();
        }
    }

    /// <summary>
    /// Delete an account and everything in the player's folder. The player must be out of the world.
    /// </summary>
    public async Task<bool> DeleteAccountAsync(string name)
    {
        await EmailLock.WaitAsync();
        try
        {
            return await LockedAsync(name, async () =>
            {
                if (await ReadAsync(name) is { Email: { } email })
                    File.Delete(EmailIndexPath(email));

                Directory.Delete(GetPlayerDirectory(name), recursive: true);
                return true;
            }, missing: false);
        }
        finally
        {
            EmailLock.Release();
        }
    }

    /// <summary>
    /// Replace an account's password. The caller has checked who is asking.
    /// </summary>
    public async Task SetPasswordAsync(string name, string password)
    {
        var secret = await HashPasswordAsync(password);
        var found = await UpdateAsync(name, account =>
        {
            account.PasswordSalt = secret.Salt;
            account.PasswordHash = secret.Hash;
        });

        if (!found)
            throw new InvalidOperationException($"No player named '{name}'.");
    }

    /// <summary>
    /// The SSH user name that once started account creation and now points to the web client, so no player may have it.
    /// </summary>
    public const string ReservedRegistrationName = "new";

    public const int MaxSshKeys = 10;

    /// <summary>
    /// The player's authorized SSH keys. Lines that no longer parse are skipped.
    /// </summary>
    public async Task<IReadOnlyList<SshPublicKey>> GetSshKeysAsync(string name) =>
        KeysOf(await LoadPlayerDataAsync(name));

    internal static List<SshPublicKey> KeysOf(PlayerAccountData? account)
    {
        var keys = new List<SshPublicKey>();
        foreach (var line in account?.SshPublicKeys ?? new List<string>())
            if (SshPublicKey.TryParse(line, out var key) is null)
                keys.Add(key);
        return keys;
    }

    /// <summary>
    /// Authorizes a key. Returns an error text, or null on success. Adding a key that is already there succeeds.
    /// </summary>
    public async Task<string?> AddSshKeyAsync(string name, string line)
    {
        if (SshPublicKey.TryParse(line, out var key) is { } error)
            return error;

        return await LockedAsync(name, async () =>
        {
            var account = await ReadAsync(name);
            if (account is null)
                return "No such player.";

            var keys = KeysOf(account);
            if (keys.Any(k => k.Matches(key.Blob)))
                return null;
            if (keys.Count >= MaxSshKeys)
                return $"At most {MaxSshKeys} keys; remove one first.";

            account.SshPublicKeys.Add(key.ToLine());
            await WriteAsync(name, account);
            return null;
        }, missing: "No such player.");
    }

    /// <summary>
    /// Removes the key at the 1-based position shown by the key list. Returns false if there is none.
    /// </summary>
    public Task<bool> RemoveSshKeyAsync(string name, int number) =>
        LockedAsync(name, async () =>
        {
            var account = await ReadAsync(name);
            if (account is null || number < 1 || number > account.SshPublicKeys.Count)
                return false;

            account.SshPublicKeys.RemoveAt(number - 1);
            await WriteAsync(name, account);
            return true;
        }, missing: false);

    /// <summary>
    /// Validate player credentials.
    /// </summary>
    /// <returns>True if credentials are valid.</returns>
    public async Task<bool> ValidateCredentialsAsync(string name, string password) =>
        await VerifyAsync(await LoadPlayerDataAsync(name), password);

    /// <summary>
    /// Whether it is the account's password. Takes as long when there is no account.
    /// </summary>
    public async Task<bool> VerifyAsync(PlayerAccountData? account, string password)
    {
        if (account is null)
        {
            // As slow as for a wrong password, so the time does not tell which names exist
            await HashingAsync(() => Derive(password, new byte[16], HashIterations));
            return false;
        }

        if (!VerifyPassword(password, account, out var needsUpgrade))
            return false;

        if (needsUpgrade)
        {
            var name = account.Name;
            try
            {
                var checkedHash = account.PasswordHash;
                var upgraded = await HashPasswordAsync(password);
                await UpdateAsync(name, current =>
                {
                    // Not if the password was changed since it was checked
                    if (current.PasswordHash != checkedHash)
                        return;

                    current.PasswordSalt = upgraded.Salt;
                    current.PasswordHash = upgraded.Hash;
                });
            }
            catch (Exception ex)
            {
                // The password was correct, so a failed upgrade must not block the login
                Log.For("Accounts").LogWarning(ex, "Could not upgrade password hash for {Name}", name);
            }
        }

        return true;
    }

    /// <summary>
    /// Load player data from file.
    /// </summary>
    public Task<PlayerAccountData?> LoadPlayerDataAsync(string name) =>
        LockedAsync(name, () => ReadAsync(name), missing: null);

    private async Task<PlayerAccountData?> ReadAsync(string name)
    {
        var filePath = GetPlayerFilePath(name);
        if (!File.Exists(filePath))
            return null;

        try
        {
            var json = await File.ReadAllTextAsync(filePath);
            var account = JsonSerializer.Deserialize<PlayerAccountData>(json, _jsonOptions);

            // Changes are written to the file of account.Name, so it has to be the one that was read
            if (account is not null && !string.Equals(account.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                Log.For("Accounts").LogError("The account file of {Name} holds another name; it is not used", name);
                return null;
            }

            return account;
        }
        catch (Exception ex)
        {
            Log.For("Accounts").LogError(ex, "Error loading player {Name}", name);
            return null;
        }
    }

    /// <summary>
    /// Save player data to file.
    /// </summary>
    public Task SavePlayerDataAsync(string name, PlayerAccountData data) =>
        IsStorableName(name)
            ? LockedAsync(name, async () =>
            {
                await WriteAsync(name, data);
                return true;
            }, missing: false, creates: true)
            : throw new ArgumentException("Not a player name.", nameof(name));

    /// <summary>
    /// Change an account. Use this rather than loading and saving, so that two changes made
    /// at the same time are both kept. Returns false if there is no such account.
    /// </summary>
    public Task<bool> UpdateAsync(string name, Action<PlayerAccountData> change) =>
        LockedAsync(name, async () =>
        {
            var account = await ReadAsync(name);
            if (account is null)
                return false;

            change(account);
            await WriteAsync(name, account);
            return true;
        }, missing: false);

    private Task WriteAsync(string name, PlayerAccountData data) =>
        AtomicFile.WriteTextAsync(GetPlayerFilePath(name), JsonSerializer.Serialize(data, _jsonOptions));

    private async Task<T> LockedAsync<T>(string name, Func<Task<T>> work, T missing, bool creates = false)
    {
        // There is no account, and nothing to lock, behind a name that cannot be a file name
        // Nor for a name nobody has: the locks are kept, so asking must not add them
        if (!IsStorableName(name) || !creates && !File.Exists(GetPlayerFilePath(name)))
            return missing;

        var gate = Locks.GetOrAdd(GetPlayerFilePath(name), _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            return await work();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Update last login timestamp.
    /// </summary>
    public Task UpdateLastLoginAsync(string name) =>
        UpdateAsync(name, account => account.LastLogin = DateTimeOffset.UtcNow);

    /// <summary>
    /// Get the directory path for a player's data.
    /// Format: players/{first_letter}/{name}/
    /// This directory contains the player's save file and any wizard files (home.cs, etc).
    /// </summary>
    public string GetPlayerDirectory(string name)
    {
        if (!IsStorableName(name))
            throw new ArgumentException("Not a player name.", nameof(name));

        var normalizedName = name.ToLowerInvariant();
        var firstLetter = normalizedName[0].ToString();
        return Path.Combine(_playersDirectory, firstLetter, normalizedName);
    }

    /// <summary>
    /// Get the file path for a player's save file.
    /// Format: players/{first_letter}/{name}/{name}.json
    /// </summary>
    public string GetPlayerFilePath(string name)
    {
        var normalizedName = name.ToLowerInvariant();
        return Path.Combine(GetPlayerDirectory(name), $"{normalizedName}.json");
    }

    /// <summary>
    /// Generate a random 16-byte salt as base64.
    /// </summary>
    private static string GenerateSalt()
    {
        var salt = new byte[16];
        RandomNumberGenerator.Fill(salt);
        return Convert.ToBase64String(salt);
    }

    /// <summary>
    /// Hash a password with salt using PBKDF2-SHA256.
    /// </summary>
    private static string HashPassword(string password, string salt)
    {
        var hash = Derive(password, Convert.FromBase64String(salt), HashIterations);
        return $"{HashPrefix}${HashIterations}${Convert.ToBase64String(hash)}";
    }

    // Hashing is slow on purpose. It runs on the thread pool so that the game loop is free
    // meanwhile, and only a few at a time so that a burst of logins cannot take every core.
    private static readonly SemaphoreSlim HashSlots = new(Math.Max(2, Environment.ProcessorCount / 2));

    private static async Task<T> HashingAsync<T>(Func<T> work)
    {
        await HashSlots.WaitAsync();
        try
        {
            return await Task.Run(work);
        }
        finally
        {
            HashSlots.Release();
        }
    }

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);

    private static bool VerifyPassword(string password, PlayerAccountData account, out bool needsUpgrade)
    {
        needsUpgrade = false;
        try
        {
            var salt = Convert.FromBase64String(account.PasswordSalt);
            var parts = account.PasswordHash.Split('$');

            if (parts.Length == 1)
            {
                needsUpgrade = true;
                return CryptographicOperations.FixedTimeEquals(
                    LegacyHash(password, salt), Convert.FromBase64String(parts[0]));
            }

            if (parts.Length != 3 || parts[0] != HashPrefix ||
                !int.TryParse(parts[1], out var iterations) || iterations <= 0)
                return false;

            needsUpgrade = iterations < HashIterations;
            return CryptographicOperations.FixedTimeEquals(
                Derive(password, salt, iterations), Convert.FromBase64String(parts[2]));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] LegacyHash(string password, byte[] saltBytes)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);

        var combined = new byte[saltBytes.Length + passwordBytes.Length];
        Buffer.BlockCopy(saltBytes, 0, combined, 0, saltBytes.Length);
        Buffer.BlockCopy(passwordBytes, 0, combined, saltBytes.Length, passwordBytes.Length);

        return SHA256.HashData(combined);
    }
}
