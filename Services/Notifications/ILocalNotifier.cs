namespace Servus.Mobile.Services.Notifications;

/// <summary>Draws every push notification: the API sends data-only messages, so Android never
/// shows one by itself, in the foreground or in the background.</summary>
public interface ILocalNotifier
{
    /// <summary>Also creates the notification channel, which has to exist before the first push
    /// arrives with the app closed.</summary>
    Task EnsurePermissionAsync();

    /// <summary><paramref name="eventName"/> rides along in the tap intent, which is what decides
    /// the screen the app opens on.</summary>
    void Show(string title, string message, string? eventName = null);

    /// <summary>On logout: whatever is still in the shade belongs to the account that left.</summary>
    void ClearAll();
}
