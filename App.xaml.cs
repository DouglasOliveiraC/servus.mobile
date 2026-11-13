using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;
using Servus.Mobile.Services.Auth;
using Servus.Mobile.Services.Navigation;
using Servus.Mobile.Services.Realtime;

namespace Servus.Mobile;

public partial class App : Application
{
	private readonly IServiceProvider _services;

	public App(IServiceProvider services)
	{
		InitializeComponent();
		_services = services;
		services.GetRequiredService<ISessionManager>().SessionExpired += OnSessionExpired;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var shell = new AppShell(_services.GetRequiredService<Features.Menu.AppMenuViewModel>());
		var window = new Window(shell);
		// Android destroys the activity on Back from the Home but keeps the process, so the next
		// launch builds a second shell next to this one. The menu view model is a singleton: left
		// bound, this dead shell's labels were updated on the next dashboard load, threw
		// ObjectDisposedException from their disposed handlers, and the Home showed "could not
		// load" over an empty menu even though every request had succeeded.
		window.Destroying += (_, _) => shell.ReleaseMenu();
		return window;
	}

	protected override void OnSleep()
	{
		// ForceFlush is best effort — nothing guarantees it finishes before the OS suspends the
		// process, but it is the mitigation OpenTelemetry .NET documents for this case.
		// TracerProvider is only registered when the connection string is configured (see
		// MauiProgram.ConfigureTelemetry), hence GetService instead of GetRequiredService.
		_services.GetService<TracerProvider>()?.ForceFlush(2000);
	}

	// ConnectAsync is a no-op while the hub is live and without a session, so this only acts
	// when the connection was lost while the app was in the background.
	protected override void OnResume()
	{
		_ = _services.GetRequiredService<IRealtimeClient>().ConnectAsync();
	}

	// Raised from whatever background request found the refresh token rejected; the tokens are
	// already cleared, so all that is left is leaving the authenticated screens.
	private void OnSessionExpired(object? sender, EventArgs e)
	{
		MainThread.BeginInvokeOnMainThread(async () =>
		{
			if (Shell.Current is null || Shell.Current.CurrentState.Location.OriginalString.Contains(Routes.Login))
			{
				return;
			}

			await _services.GetRequiredService<IRealtimeClient>().DisconnectAsync();
			await _services.GetRequiredService<INavigationService>().GoToRootAsync(Routes.Login);
			await Shell.Current.DisplayAlertAsync("Sessão expirada", "Entre novamente para continuar.", "OK");
		});
	}
}
