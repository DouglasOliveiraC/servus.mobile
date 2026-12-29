using System.Text.RegularExpressions;
using Servus.Mobile.Services.Http;

namespace Servus.Mobile.Services.SwapRequests;

// Must keep Servus.Domain's DutyWarningKind order: the API sends the numeric value.
public enum DutyWarningKindDto
{
    MinInterval = 0,
    Unavailable = 1
}

/// <summary>Date is the day the person takes over; the API's Message is English and never shown.</summary>
public record DutyWarningDto(DutyWarningKindDto Kind, Guid MemberId, DateOnly Date, string? Message = null);

public record SwapRequestActionResultDto(Guid SwapRequestId, SwapRequestStatusDto Status, IReadOnlyList<DutyWarningDto>? Warnings = null);

public static partial class SwapMessages
{
    // Null Warnings: an API older than the warnings contract.
    public static string? DescribeWarnings(IReadOnlyList<DutyWarningDto>? warnings, IReadOnlyDictionary<Guid, string> memberNames)
    {
        if (warnings is not { Count: > 0 }) return null;

        // The API sends one warning per neighbouring duty, so the same sentence can repeat.
        return string.Join("\n", warnings.Select(w =>
        {
            var name = memberNames.TryGetValue(w.MemberId, out var n) ? n : "Um membro";
            return w.Kind == DutyWarningKindDto.Unavailable
                ? $"{name} tem uma ausência que afeta {w.Date:dd/MM/yyyy}."
                : $"{name} fica sem o descanso mínimo com o plantão de {w.Date:dd/MM/yyyy}.";
        }).Distinct());
    }

    public static Dictionary<Guid, string> Names(params (Guid Id, string? Name)[] members)
    {
        var result = new Dictionary<Guid, string>();
        foreach (var (id, name) in members)
        {
            if (!string.IsNullOrWhiteSpace(name)) result[id] = name;
        }

        return result;
    }

    public static string Translate(Exception exception, string fallback)
    {
        if (exception is not ApiException api || string.IsNullOrEmpty(api.Title)) return fallback;

        var title = api.Title;
        if (title.Contains("The schedule changed since this swap was requested"))
            return "A escala mudou desde que esta troca foi solicitada. Solicite uma nova troca.";
        if (title.Contains("already an open swap request between these two duties"))
            return "Já existe uma solicitação de troca em aberto entre estes dois plantões.";
        if (title.Contains("Only published duties can be swapped"))
            return "Só é possível trocar entre membros plantões já publicados.";
        if (title.Contains("has expired and can no longer be accepted or approved"))
            return "Esta solicitação de troca expirou e não pode mais ser aceita nem aprovada.";
        if (title.Contains("This record was modified by another request"))
            return "Este registro foi alterado por outra operação. Tente novamente.";

        if (Match(OnDutyPattern(), title) is { } onDuty)
            return $"Este membro já está de plantão em {onDuty}, possivelmente em outra escala.";
        if (Match(StartedPattern(), title) is { } started)
            return $"O dia {started} já começou; as alterações devem ser registradas no fechamento do dia.";
        if (Match(ClosedPattern(), title) is { } closed)
            return $"O dia {closed} já foi fechado e não pode ser alterado.";
        if (Match(CapacityPattern(), title) is { } capacity)
            return $"Este turno não tem vaga em {capacity}.";

        if (title.Contains("Cannot ") && title.Contains("a swap request currently in status"))
            return "Esta solicitação não está mais em um estado que permita esta ação. A lista foi atualizada.";

        return fallback;
    }

    private static string? Match(Regex pattern, string title)
    {
        var match = pattern.Match(title);
        if (!match.Success) return null;

        return DateOnly.TryParseExact(match.Groups[1].Value, "yyyy-MM-dd", out var date)
            ? date.ToString("dd/MM/yyyy")
            : match.Groups[1].Value;
    }

    [GeneratedRegex(@"already on duty on (\d{4}-\d{2}-\d{2})")]
    private static partial Regex OnDutyPattern();

    [GeneratedRegex(@"Service day '(\d{4}-\d{2}-\d{2})' has already started")]
    private static partial Regex StartedPattern();

    [GeneratedRegex(@"Service day '(\d{4}-\d{2}-\d{2})' is already closed")]
    private static partial Regex ClosedPattern();

    [GeneratedRegex(@"no open capacity on (\d{4}-\d{2}-\d{2})")]
    private static partial Regex CapacityPattern();
}
