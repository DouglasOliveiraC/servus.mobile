using Android.App;
using Firebase.Messaging;
using Servus.Mobile.Services.Auth;
using Servus.Mobile.Services.Notifications;
using Servus.Mobile.Services.Push;

namespace Servus.Mobile;

[Service(Exported = false)]
[IntentFilter(["com.google.firebase.MESSAGING_EVENT"])]
public class ServusFirebaseMessagingService : FirebaseMessagingService
{
    public override void OnNewToken(string token)
    {
        base.OnNewToken(token);
        _ = IPlatformApplication.Current?.Services.GetService<IPushRegistrationService>()?.RegisterAsync(token);
    }

    // The API sends data-only messages (FirebasePushSender), so this runs with the app in the
    // foreground and in the background alike, and is the only place a notification gets drawn.
    // A message for anyone but the account signed in now is dropped: a phone that logged out
    // offline may still be registered under the previous user until the API hears about it.
    public override void OnMessageReceived(RemoteMessage message)
    {
        base.OnMessageReceived(message);

        var data = message.Data;
        if (!data.TryGetValue("title", out var title)
            || !data.TryGetValue("userId", out var userIdValue)
            || !Guid.TryParse(userIdValue, out var userId))
        {
            return;
        }

        var services = IPlatformApplication.Current?.Services;
        if (services is null)
        {
            return;
        }

        // Blocking is fine here: FCM calls this on a worker thread and waits for it to return.
        var currentUser = services.GetService<IAuthService>()?.GetCurrentUserAsync().GetAwaiter().GetResult();
        if (currentUser is null || currentUser.Id != userId)
        {
            return;
        }

        data.TryGetValue("body", out var body);
        data.TryGetValue("event", out var eventName);
        services.GetService<ILocalNotifier>()?.Show(title, body ?? string.Empty, eventName);
    }
}
