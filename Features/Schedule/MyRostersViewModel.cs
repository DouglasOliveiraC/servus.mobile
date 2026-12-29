using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Servus.Mobile.Common;
using Servus.Mobile.Services.Navigation;
using Servus.Mobile.Services.Organizations;
using Servus.Mobile.Services.Rosters;
using Servus.Mobile.Services.Telemetry;

namespace Servus.Mobile.Features.Schedule;

public record RosterEntry(Guid RosterId, string RosterName, string OrganizationName);

// The menu's way into each roster's table. Deliberately read-only: creating and configuring
// rosters is done on the web, so this lists what exists and nothing else.
public partial class MyRostersViewModel : BaseViewModel
{
    private readonly IOrganizationService _organizationService;
    private readonly IRosterService _rosterService;

    public MyRostersViewModel(
        IOrganizationService organizationService,
        IRosterService rosterService,
        INavigationService navigationService,
        ITelemetryService telemetry)
        : base(navigationService, telemetry)
    {
        _organizationService = organizationService;
        _rosterService = rosterService;
    }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    public ObservableCollection<RosterEntry> Rosters { get; } = [];

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        HasError = false;
        try
        {
            var entries = new List<RosterEntry>();
            foreach (var organization in await _organizationService.GetMyOrganizationsAsync())
            {
                foreach (var roster in await _rosterService.GetRostersAsync(organization.Id))
                {
                    entries.Add(new RosterEntry(roster.Id, roster.Name, organization.Name));
                }
            }

            Rosters.Clear();
            foreach (var entry in entries)
            {
                Rosters.Add(entry);
            }

            IsEmpty = entries.Count == 0;
        }
        catch (Exception ex)
        {
            TrackException(ex);
            HasError = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task OpenAsync(RosterEntry roster) =>
        NavigationService.GoToAsync(Routes.RosterSchedule, new Dictionary<string, object>
        {
            ["rosterId"] = roster.RosterId
        });
}
