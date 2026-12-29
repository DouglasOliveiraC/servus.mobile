using System.Net.Http.Json;
using Servus.Mobile.Services.Http;

namespace Servus.Mobile.Services.SwapRequests;

public class SwapRequestService : ISwapRequestService
{
    private readonly HttpClient _httpClient;

    public SwapRequestService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<Guid> RequestSwapAsync(Guid requestingDutyAssignmentId, Guid targetDutyAssignmentId, Guid requestingMemberId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/swap-request", new
        {
            RequestingDutyAssignmentId = requestingDutyAssignmentId,
            TargetDutyAssignmentId = targetDutyAssignmentId,
            RequestingMemberId = requestingMemberId
        }, cancellationToken);
        await response.EnsureSuccessWithProblemAsync(cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<CreatedResult>(cancellationToken: cancellationToken);
        return result!.Id;
    }

    public async Task<SwapRequestDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _httpClient.GetFromJsonAsync<SwapRequestDto>($"api/swap-request/{id}", cancellationToken);
        return result!;
    }

    public async Task<IReadOnlyList<SwapRequestDto>> GetPendingAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var result = await _httpClient.GetFromJsonAsync<List<SwapRequestDto>>($"api/swap-request/pending?memberId={memberId}", cancellationToken);
        return result ?? [];
    }

    public async Task<IReadOnlyList<SwapRequestDto>> GetAwaitingMyApprovalAsync(CancellationToken cancellationToken = default)
    {
        var result = await _httpClient.GetFromJsonAsync<List<SwapRequestDto>>("api/swap-request/awaiting-approval", cancellationToken);
        return result ?? [];
    }

    public async Task<SwapRequestActionResultDto?> RespondAsync(Guid id, Guid respondingMemberId, bool accept, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/swap-request/{id}/respond", new
        {
            RespondingMemberId = respondingMemberId,
            Accept = accept
        }, cancellationToken);
        await response.EnsureSuccessWithProblemAsync(cancellationToken);
        return await ReadActionResultAsync(response, cancellationToken);
    }

    public async Task<SwapRequestActionResultDto?> ApproveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsync($"api/swap-request/{id}/approve", null, cancellationToken);
        await response.EnsureSuccessWithProblemAsync(cancellationToken);
        return await ReadActionResultAsync(response, cancellationToken);
    }

    public async Task RejectAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsync($"api/swap-request/{id}/reject", null, cancellationToken);
        await response.EnsureSuccessWithProblemAsync(cancellationToken);
    }

    public async Task CancelAsync(Guid id, Guid cancellingMemberId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/swap-request/{id}?cancellingMemberId={cancellingMemberId}", cancellationToken);
        await response.EnsureSuccessWithProblemAsync(cancellationToken);
    }

    // A body that is empty or not the expected shape must not fail an action that already succeeded.
    private static async Task<SwapRequestActionResultDto?> ReadActionResultAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<SwapRequestActionResultDto>(cancellationToken: cancellationToken);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private record CreatedResult(Guid Id);
}
