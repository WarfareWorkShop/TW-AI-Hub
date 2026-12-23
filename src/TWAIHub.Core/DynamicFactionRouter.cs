using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Thread-safe dynamic multi-faction router.
// Allows hot-swapping which faction/character/role/model receives AI decisions while the game is already running.
public sealed class DynamicFactionRouter
{
    private readonly object _gate = new();
    private readonly Dictionary<string, FactionAiAssignment> _assignments = new(StringComparer.OrdinalIgnoreCase);
    private FactionAiAssignment? _activeFallback;

    public void SetActiveFallback(FactionAiAssignment assignment)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        lock (_gate)
        {
            _activeFallback = assignment;
        }
    }

    public void UpsertAssignment(FactionAiAssignment assignment)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        ArgumentException.ThrowIfNullOrWhiteSpace(assignment.FactionId);
        lock (_gate)
        {
            _assignments[Key(assignment.Game, assignment.FactionId)] = assignment;
            _activeFallback = assignment;
        }
    }

    public bool RemoveAssignment(GameId game, string factionId)
    {
        lock (_gate)
        {
            return _assignments.Remove(Key(game, factionId));
        }
    }

    public IReadOnlyList<FactionAiAssignment> GetAll(GameId? gameFilter = null)
    {
        lock (_gate)
        {
            return _assignments.Values
                .Where(a => gameFilter is null || a.Game == gameFilter.Value)
                .OrderBy(a => a.FactionId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public FactionAiAssignment? Resolve(GameId game, string? factionId)
    {
        lock (_gate)
        {
            if (!string.IsNullOrWhiteSpace(factionId) &&
                _assignments.TryGetValue(Key(game, factionId), out var exact))
            {
                return exact;
            }

            if (_activeFallback is not null && _activeFallback.Game == game)
            {
                return _activeFallback;
            }

            return null;
        }
    }

    private static string Key(GameId game, string factionId) => $"{game}:{factionId.Trim()}";
}
