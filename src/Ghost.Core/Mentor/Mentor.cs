using Ghost.Core.Operations;

namespace Ghost.Core.Mentor;

/// <summary>One command the operator ran and what they saw, as given to the mentor.</summary>
public sealed record MentorExchange(string Command, string Output);

/// <summary>
/// The only view of the game a mentor receives: what the operator can already see.
/// It never contains expected answers, so a mentor cannot leak them, and it carries no authority over scoring.
/// </summary>
public sealed record MentorContext(
    string OperationTitle,
    string Briefing,
    OperationMode Mode,
    IReadOnlyList<ObjectiveView> Objectives,
    IReadOnlyList<MentorExchange> RecentCommands,
    string Question);

public enum MentorSource { Rules, Claude }

public sealed record MentorReply(string Text, MentorSource Source, string? Notice = null);

/// <summary>Port for coaching. Implementations explain and guide; they never change game state.</summary>
public interface IMentor
{
    Task<MentorReply> AskAsync(MentorContext context, CancellationToken cancellationToken = default);
}

/// <summary>
/// Hybrid mentor: the offline rule mentor by default; an optional remote mentor (for example Claude)
/// when the player enables one. Any failure, timeout or refusal falls back to the rules, so the game
/// stays fully playable offline.
/// </summary>
public sealed class HybridMentor : IMentor
{
    private readonly IMentor? _remote;
    private readonly RuleMentor _rules = new();
    private readonly TimeSpan _timeout;

    public HybridMentor(IMentor? remote = null, TimeSpan? timeout = null)
    {
        _remote = remote;
        _timeout = timeout ?? TimeSpan.FromSeconds(30);
    }

    public bool RemoteEnabled => _remote is not null;

    public async Task<MentorReply> AskAsync(MentorContext context, CancellationToken cancellationToken = default)
    {
        if (_remote is null) return await _rules.AskAsync(context, cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            var reply = await _remote.AskAsync(context, timeout.Token);
            if (!string.IsNullOrWhiteSpace(reply.Text)) return reply;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return await Fallback(context, "Le mentor en ligne a mis trop de temps ; voici l'aide hors ligne.", cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return await Fallback(context, "Le mentor en ligne est indisponible ; voici l'aide hors ligne.", cancellationToken);
        }
        return await Fallback(context, "Le mentor en ligne n'a pas répondu ; voici l'aide hors ligne.", cancellationToken);
    }

    private async Task<MentorReply> Fallback(MentorContext context, string notice, CancellationToken token) =>
        (await _rules.AskAsync(context, token)) with { Notice = notice };
}
