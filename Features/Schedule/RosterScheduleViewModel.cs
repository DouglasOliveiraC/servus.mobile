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

namespace Servus.Mobile.Features.Schedule;

[QueryProperty(nameof(RosterId), "rosterId")]
public partial class RosterScheduleViewModel : BaseViewModel, IRecipient<SwapUpdatedMessage>, IRecipient<ScheduleUpdatedMessage>
{
    private readonly IRosterService _rosterService;
    private readonly ISwapRequestService _swapRequestService;

    private Guid? _myMemberId;
    private ScheduleAssignmentDto? _selectedMine;
    private ScheduleAssignmentDto? _selectedFirst;

    public RosterScheduleViewModel(
        IRosterService rosterService,
        ISwapRequestService swapRequestService,
        INavigationService navigationService,
        ITelemetryService telemetry)
        : base(navigationService, telemetry)
    {
        _rosterService = rosterService;
        _swapRequestService = swapRequestService;
        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    public void Receive(SwapUpdatedMessage message)
    {
        if (message.Update.RosterId == RosterId)
        {
            MainThread.BeginInvokeOnMainThread(() => _ = LoadAsync());
        }
    }

    public void Receive(ScheduleUpdatedMessage message)
    {
        if (message.Update.RosterId == RosterId)
        {
            MainThread.BeginInvokeOnMainThread(() => _ = LoadAsync());
        }
    }

    [ObservableProperty]
    public partial Guid RosterId { get; set; }

    [ObservableProperty]
    public partial string RosterName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    public partial bool CanManage { get; set; }

    [ObservableProperty]
    public partial DateTime FromDate { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial DateTime ToDate { get; set; } = DateTime.Today.AddDays(30);

    [ObservableProperty]
    public partial string? SummaryText { get; set; }

    [ObservableProperty]
    public partial string? PublishResultMessage { get; set; }

    [ObservableProperty]
    public partial string? SelectionHint { get; set; }

    [ObservableProperty]
    public partial Guid SelectedAssignmentId { get; set; }

    public ObservableCollection<ScheduleDayDto> Days { get; } = [];

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy || RosterId == Guid.Empty) return;

        IsBusy = true;
        HasError = false;
        try
        {
            _myMemberId = await _rosterService.GetMyMemberIdAsync();

            var roster = await _rosterService.GetRosterByIdAsync(RosterId);
            CanManage = roster.CanManage;

            var from = DateOnly.FromDateTime(FromDate);
            var to = DateOnly.FromDateTime(ToDate);
            var schedule = await _rosterService.GetScheduleAsync(RosterId, from, to);

            RosterName = schedule.RosterName;

            Days.Clear();
            foreach (var day in schedule.Days.OrderBy(d => d.Date))
            {
                Days.Add(day);
            }

            var counts = await _rosterService.GetDutyCountsAsync(RosterId);
            var totalAssignments = counts.Sum(c => c.AssignmentCount);
            SummaryText = counts.Count > 0
                ? $"{(totalAssignments == 1 ? "1 plantão distribuído" : $"{totalAssignments} plantões distribuídos")} entre {(counts.Count == 1 ? "1 membro" : $"{counts.Count} membros")}"
                : null;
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
    private async Task PublishScheduleAsync()
    {
        try
        {
            var from = DateOnly.FromDateTime(FromDate);
            var to = DateOnly.FromDateTime(ToDate);
            var result = await _rosterService.PublishScheduleAsync(RosterId, from, to);
            PublishResultMessage = (result.AssignmentsPublished == 1 ? "1 plantão publicado." : $"{result.AssignmentsPublished} plantões publicados.");
            await LoadAsync();
        }
        catch (Exception)
        {
            PublishResultMessage = null;
            await Shell.Current.DisplayAlertAsync("Erro", "Não foi possível publicar a escala.", "OK");
        }
    }

    // Someone who manages the roster moves people directly; everyone else can only propose a
    // swap of one of their own shifts, which the other member (and then an admin) answers.
    [RelayCommand]
    private Task SelectAssignmentAsync(ScheduleAssignmentDto assignment) =>
        CanManage ? SelectForExchangeAsync(assignment) : SelectForSwapRequestAsync(assignment);

    private async Task SelectForExchangeAsync(ScheduleAssignmentDto assignment)
    {
        if (_selectedFirst is null)
        {
            _selectedFirst = assignment;
            SelectedAssignmentId = assignment.DutyAssignmentId;
            SelectionHint = $"{assignment.MemberName} selecionado. Toque em “Trocar” no outro plantão para trocar os dois de lugar.";
            return;
        }

        var first = _selectedFirst;
        if (first.DutyAssignmentId == assignment.DutyAssignmentId)
        {
            ClearExchangeSelection();
            SelectionHint = null;
            return;
        }

        if (first.MemberId == assignment.MemberId)
        {
            SelectionHint = "Os dois plantões são da mesma pessoa. Escolha o plantão de outro membro.";
            return;
        }

        var firstDate = DateOf(first);
        var secondDate = DateOf(assignment);
        if (firstDate is null || secondDate is null)
        {
            ClearExchangeSelection();
            SelectionHint = null;
            return;
        }

        // Same day means changing shifts, not people: the day editor on the Home does that.
        if (firstDate == secondDate)
        {
            SelectionHint = "Os dois plantões são do mesmo dia. Para mudar alguém de turno, edite o dia pela tela inicial.";
            return;
        }

        var confirmed = await Shell.Current.DisplayAlertAsync(
            "Trocar plantões",
            $"{first.MemberName} sai de {firstDate:dd/MM} e assume {secondDate:dd/MM}; {assignment.MemberName} sai de {secondDate:dd/MM} e assume {firstDate:dd/MM}.",
            "Trocar",
            "Cancelar");
        if (!confirmed) return;

        try
        {
            var result = await _rosterService.ExchangeDutyAssignmentsAsync(first.DutyAssignmentId, assignment.DutyAssignmentId);

            ClearExchangeSelection();
            var warning = SwapMessages.DescribeWarnings(
                result.Warnings,
                SwapMessages.Names((first.MemberId, first.MemberName), (assignment.MemberId, assignment.MemberName)));
            SelectionHint = warning is null ? "Plantões trocados." : $"Plantões trocados. Atenção:\n{warning}";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            TrackException(ex);
            ClearExchangeSelection();
            SelectionHint = null;
            await Shell.Current.DisplayAlertAsync(
                "Erro",
                SwapMessages.Translate(ex, "Não foi possível trocar os plantões. Dias já travados ou fechados não podem ser alterados."),
                "OK");
            await LoadAsync();
        }
    }

    private void ClearExchangeSelection()
    {
        _selectedFirst = null;
        SelectedAssignmentId = Guid.Empty;
    }

    private DateOnly? DateOf(ScheduleAssignmentDto assignment) =>
        Days.FirstOrDefault(d => d.Assignments.Any(a => a.DutyAssignmentId == assignment.DutyAssignmentId))?.Date;

    private async Task SelectForSwapRequestAsync(ScheduleAssignmentDto assignment)
    {
        if (assignment.Status != DutyAssignmentStatus.Published)
        {
            SelectionHint = "Só é possível trocar plantões já publicados. Este ainda é um rascunho.";
            return;
        }

        if (_myMemberId is not null && assignment.MemberId == _myMemberId)
        {
            _selectedMine = assignment;
            SelectedAssignmentId = assignment.DutyAssignmentId;
            SelectionHint = "Toque no plantão de outro membro para propor a troca.";
            return;
        }

        if (_selectedMine is null)
        {
            SelectionHint = "Selecione primeiro um dos seus plantões para propor uma troca.";
            return;
        }

        if (_myMemberId is null) return;

        try
        {
            await _swapRequestService.RequestSwapAsync(_selectedMine.DutyAssignmentId, assignment.DutyAssignmentId, _myMemberId.Value);
            SelectionHint = "Solicitação de troca enviada.";
            _selectedMine = null;
            SelectedAssignmentId = Guid.Empty;
        }
        catch (Exception ex)
        {
            TrackException(ex);
            await Shell.Current.DisplayAlertAsync("Erro", SwapMessages.Translate(ex, "Não foi possível solicitar a troca."), "OK");
            _selectedMine = null;
            SelectedAssignmentId = Guid.Empty;
            SelectionHint = null;
            await LoadAsync();
        }
    }
}
