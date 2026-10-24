namespace Servus.Mobile.Services.Push;

public interface IPushRegistrationService
{
    /// <summary>
    /// Tells the API this phone belongs to the signed-in user. Safe to call on every dashboard
    /// load: the API upserts by token. <paramref name="token"/> is passed when Firebase just
    /// handed out a new one; otherwise it is read from Firebase.
    /// </summary>
    Task RegisterAsync(string? token = null);

    /// <summary>
    /// The current FCM token, or null when push is unavailable. Logout sends it in the logout
    /// request so the API removes the device in the same commit that ends the session.
    /// </summary>
    Task<string?> GetDeviceTokenAsync();

    /// <summary>
    /// Invalidates the FCM token of this install; Firebase hands out a new one, which the next
    /// login registers. Never throws.
    /// </summary>
    Task ResetDeviceTokenAsync();
}
