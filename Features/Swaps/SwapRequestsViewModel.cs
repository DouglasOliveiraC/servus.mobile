using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Servus.Mobile.Common;
using Servus.Mobile.Services.Navigation;
using Servus.Mobile.Services.Realtime;
using Servus.Mobile.Services.Rosters;
using Servus.Mobile.Services.SwapRequests;
using Servus.Mobile.Services.Telemetry;

namespace Servus.Mobile.Features.Swaps;

public partial class SwapRequestsViewModel : BaseViewModel, IRecipient<SwapUpdatedMessage>
{
    private readonly ISwapRequestService _swapRequestService;
    private readonly IRosterService _rosterService;

    private Guid _myMemberId;

    public SwapRequestsViewModel(
        ISwapRequestService swapRequestService,
        IRosterService rosterService,
        INavigationService navigationService,
        ITelemetryService telemetry)
        : base(navigationService, telemetry)
    {
        _swapRequestService = swapRequestService;
        _rosterService = rosterService;
        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    // Any swap event (requested/responded/approved/cancelled/expired) invalidates both lists
    // alike — simpler and safer than deciding, from the received Status alone, whether the
    // change affects "awaiting my response" or "requested by me".
    public void Receive(SwapUpdatedMessage message) => MainThread.BeginInvokeOnMainThread(() => _ = LoadAsync());

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool HasError { get; set; }

    public ObservableCollection<SwapRequestDto> AwaitingMyApproval { get; } = [];

    public ObservableCollection<SwapRequestDto> AwaitingMyResponse { get; } = [];

    public ObservableCollection<SwapRequestDto> RequestedByMe { get; } = [];

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        HasError = false;
        try
        {
            // Approving is an admin right and the swaps it covers are usually between two other
            // people, so the member being absent (null) must not hide this list.
            var awaitingApproval = await _swapRequestService.GetAwaitingMyApprovalAsync();
            var approvalIds = awaitingApproval.Select(r => r.Id).ToHashSet();
            var myMemberId = await _rosterService.GetMyMemberIdAsync();

            AwaitingMyApproval.Clear();
            foreach (var request in awaitingApproval)
            {
                AwaitingMyApproval.Add(request with { CanApprove = true, IsMine = request.RequestingMemberId == myMemberId });
            }

            AwaitingMyResponse.Clear();
            RequestedByMe.Clear();
            if (myMemberId is null)
            {
                return;
            }

            _myMemberId = myMemberId.Value;
            var pending = await _swapRequestService.GetPendingAsync(_myMemberId);

            // A swap the user is a party to and can also approve is shown once, under approval.
            foreach (var request in pending.Where(r => !approvalIds.Contains(r.Id)))
            {
                if (request.TargetMemberId == _myMemberId && request.Status == SwapRequestStatusDto.Pending)
                {
                    AwaitingMyResponse.Add(request);
                }
                else if (request.RequestingMemberId == _myMemberId)
                {
                    RequestedByMe.Add(request);
                }
            }
        }
        catch (Exception)
        {
            HasError = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AcceptAsync(SwapRequestDto request)
    {
        try
        {
            var result = await _swapRequestService.RespondAsync(request.Id, _myMemberId, accept: true);
            await LoadAsync();
            await ShowWarningsAsync("Troca aceita", result?.Warnings, request);
        }
        catch (Exception ex)
        {
            await FailAsync(ex, "Não foi possível aceitar a troca.");
        }
    }

    [RelayCommand]
    private async Task RejectAsync(SwapRequestDto request)
    {
        try
        {
            await _swapRequestService.RespondAsync(request.Id, _myMemberId, accept: false);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await FailAsync(ex, "Não foi possível recusar a troca.");
        }
    }

    // The admin's refusal of a swap already accepted by the target; RejectAsync above is the target's own.
    [RelayCommand]
    private async Task AdminRejectAsync(SwapRequestDto request)
    {
        var confirmed = await Shell.Current.DisplayAlertAsync("Recusar troca", "Recusar esta troca de plantão?", "Recusar", "Voltar");
        if (!confirmed) return;

        try
        {
            await _swapRequestService.RejectAsync(request.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await FailAsync(ex, "Não foi possível recusar a troca.");
        }
    }

    [RelayCommand]
    private async Task CancelAsync(SwapRequestDto request)
    {
        var confirmed = await Shell.Current.DisplayAlertAsync("Cancelar troca", "Cancelar esta solicitação de troca?", "Cancelar troca", "Voltar");
        if (!confirmed) return;

        try
        {
            await _swapRequestService.CancelAsync(request.Id, _myMemberId);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await FailAsync(ex, "Não foi possível cancelar a troca.");
        }
    }

    [RelayCommand]
    private async Task ApproveAsync(SwapRequestDto request)
    {
        try
        {
            var result = await _swapRequestService.ApproveAsync(request.Id);
            await LoadAsync();
            await ShowWarningsAsync("Troca aprovada", result?.Warnings, request);
        }
        catch (Exception ex)
        {
            await FailAsync(ex, "Você não tem permissão para aprovar esta troca ou ela não pode mais ser aprovada.");
        }
    }

    private static async Task ShowWarningsAsync(string title, IReadOnlyList<DutyWarningDto>? warnings, SwapRequestDto request)
    {
        var message = SwapMessages.DescribeWarnings(warnings, request.MemberNames);
        if (message is not null)
        {
            await Shell.Current.DisplayAlertAsync(title, message, "OK");
        }
    }

    // A 409 usually means the card on screen is stale, so the lists are reloaded after any failure.
    private async Task FailAsync(Exception exception, string fallback)
    {
        TrackException(exception);
        await Shell.Current.DisplayAlertAsync("Erro", SwapMessages.Translate(exception, fallback), "OK");
        await LoadAsync();
    }
}
