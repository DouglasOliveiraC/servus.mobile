using Servus.Mobile.Features.Admin;
using Servus.Mobile.Features.CalendarOverrides;
using Servus.Mobile.Features.Home;
using Servus.Mobile.Features.JoinOrganization;
using Servus.Mobile.Features.Menu;
using Servus.Mobile.Features.Members;
using Servus.Mobile.Features.Profile;
using Servus.Mobile.Features.Register;
using Servus.Mobile.Features.Schedule;
using Servus.Mobile.Features.Swaps;
using Servus.Mobile.Features.Unavailability;

namespace Servus.Mobile;

public partial class AppShell : Shell
{
	public AppShell(AppMenuViewModel menu)
	{
		InitializeComponent();

		// Set per flyout part, not on the Shell: a Shell BindingContext would flow down to any
		// page that doesn't set its own.
		MenuContent.BindingContext = menu;
		MenuFooter.BindingContext = menu;
		Navigated += (_, _) => menu.SyncActiveRoute(CurrentState.Location.OriginalString);
#if ANDROID
		// Dispatched: the pushed page's app bar is only attached after the navigation event.
		Navigated += (_, _) => Dispatcher.Dispatch(MatchAppBarsToNavBar);
		Loaded += (_, _) => MatchAppBarsToNavBar();
#endif

		Routing.RegisterRoute(nameof(RegisterPage), typeof(RegisterPage));

		Routing.RegisterRoute(nameof(DayDetailPage), typeof(DayDetailPage));
		Routing.RegisterRoute(nameof(DayScheduleEditPage), typeof(DayScheduleEditPage));

		Routing.RegisterRoute(nameof(SwapRequestsPage), typeof(SwapRequestsPage));
		Routing.RegisterRoute(nameof(SwapHistoryPage), typeof(SwapHistoryPage));
		Routing.RegisterRoute(nameof(UnavailabilityPage), typeof(UnavailabilityPage));
		Routing.RegisterRoute(nameof(RosterSchedulePage), typeof(RosterSchedulePage));
		Routing.RegisterRoute(nameof(MyRostersPage), typeof(MyRostersPage));
		Routing.RegisterRoute(nameof(JoinOrganizationPage), typeof(JoinOrganizationPage));
		Routing.RegisterRoute(nameof(CalendarOverridesPage), typeof(CalendarOverridesPage));
		Routing.RegisterRoute(nameof(ProfilePage), typeof(ProfilePage));

		Routing.RegisterRoute(nameof(OrganizationListPage), typeof(OrganizationListPage));
		Routing.RegisterRoute(nameof(RosterListPage), typeof(RosterListPage));
		Routing.RegisterRoute(nameof(RosterDetailPage), typeof(RosterDetailPage));
		Routing.RegisterRoute(nameof(RosterSettingsPage), typeof(RosterSettingsPage));
		Routing.RegisterRoute(nameof(RosterMemberProfilePage), typeof(RosterMemberProfilePage));
		Routing.RegisterRoute(nameof(MembersPage), typeof(MembersPage));
		Routing.RegisterRoute(nameof(MemberDetailPage), typeof(MemberDetailPage));
	}

	public void ReleaseMenu()
	{
		MenuContent.BindingContext = null;
		MenuFooter.BindingContext = null;
	}

#if ANDROID
	// Material paints every AppBarLayout with colorPrimary and, edge to edge, that layout reaches
	// up behind the status bar: Shell only recolours the Toolbar inside it, which left a navy
	// strip with dark (unreadable) status icons above a white bar. Shell exposes no hook for it.
	private void MatchAppBarsToNavBar()
	{
		if (Platform.CurrentActivity?.Window?.DecorView is not Android.Views.ViewGroup root) return;
		Paint(root);

		static void Paint(Android.Views.ViewGroup group)
		{
			for (var i = 0; i < group.ChildCount; i++)
			{
				var child = group.GetChildAt(i);
				if (child is Google.Android.Material.AppBar.AppBarLayout appBar)
				{
					appBar.SetBackgroundColor(Android.Graphics.Color.White);
				}

				if (child is Android.Views.ViewGroup nested)
				{
					Paint(nested);
				}
			}
		}
	}
#endif

	// Android back closes an open menu first, as on any native app, instead of popping the page.
	protected override bool OnBackButtonPressed()
	{
		if (FlyoutIsPresented)
		{
			FlyoutIsPresented = false;
			return true;
		}

		return base.OnBackButtonPressed();
	}
}
