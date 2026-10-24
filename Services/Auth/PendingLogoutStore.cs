using System.Text.Json;

namespace Servus.Mobile.Services.Auth;

public record PendingLogout(string RefreshToken, string? PushToken);

/// <summary>
/// Logouts the API never received (offline, 429, 5xx). The local session is already gone by then,
/// but server side the refresh token and the push device would stay alive until they expire, so
/// they are kept here and sent again on the next launch or visit to the login screen.
/// </summary>
/// <remarks>
/// SecureStorage because each entry holds a live refresh token. A list, not a single slot: logging
/// out offline, signing in as someone else and logging out offline again leaves two sessions to end.
/// </remarks>
public class PendingLogoutStore
{
    private const string Key = "pending_logouts";

    // Caps what an app that never gets back online keeps around; past it the oldest sessions are
    // left to expire on the server by themselves.
    private const int MaxEntries = 10;

    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task AddAsync(PendingLogout logout)
    {
        await _lock.WaitAsync();
        try
        {
            var entries = await ReadAsync();
            entries.Add(logout);
            await WriteAsync(entries.TakeLast(MaxEntries).ToList());
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Sends every pending logout and keeps the ones <paramref name="send"/> reports as not
    /// delivered. A flush already running makes this return at once instead of sending twice.
    /// </summary>
    public async Task FlushAsync(Func<PendingLogout, Task<bool>> send)
    {
        if (!await _lock.WaitAsync(0))
        {
            return;
        }

        try
        {
            var entries = await ReadAsync();
            if (entries.Count == 0)
            {
                return;
            }

            var remaining = new List<PendingLogout>();
            foreach (var entry in entries)
            {
                if (!await send(entry))
                {
                    remaining.Add(entry);
                }
            }

            await WriteAsync(remaining);
        }
        finally
        {
            _lock.Release();
        }
    }

    private static async Task<List<PendingLogout>> ReadAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(Key);
            return string.IsNullOrWhiteSpace(json)
                ? new List<PendingLogout>()
                : JsonSerializer.Deserialize<List<PendingLogout>>(json) ?? new List<PendingLogout>();
        }
        catch (JsonException)
        {
            return new List<PendingLogout>();
        }
    }

    private static async Task WriteAsync(List<PendingLogout> entries)
    {
        if (entries.Count == 0)
        {
            SecureStorage.Default.Remove(Key);
            return;
        }

        await SecureStorage.Default.SetAsync(Key, JsonSerializer.Serialize(entries));
    }
}
