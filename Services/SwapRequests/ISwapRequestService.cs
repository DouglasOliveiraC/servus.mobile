namespace Servus.Mobile.Services.SwapRequests;

public interface ISwapRequestService
{
    Task<Guid> RequestSwapAsync(Guid requestingDutyAssignmentId, Guid targetDutyAssignmentId, Guid requestingMemberId, CancellationToken cancellationToken = default);

    Task<SwapRequestDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SwapRequestDto>> GetPendingAsync(Guid memberId, CancellationToken cancellationToken = default);

    /// <summary>Swaps between other members that the current user can approve as roster or organization admin.</summary>
    Task<IReadOnlyList<SwapRequestDto>> GetAwaitingMyApprovalAsync(CancellationToken cancellationToken = default);

    Task<SwapRequestActionResultDto?> RespondAsync(Guid id, Guid respondingMemberId, bool accept, CancellationToken cancellationToken = default);

    Task<SwapRequestActionResultDto?> ApproveAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Admin refusal of a swap awaiting approval; the target member's refusal goes through RespondAsync.</summary>
    Task RejectAsync(Guid id, CancellationToken cancellationToken = default);

    Task CancelAsync(Guid id, Guid cancellingMemberId, CancellationToken cancellationToken = default);
}
