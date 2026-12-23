using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Adapted from operator's NTWR project (NTWR.AI.Application/ModelRouter.cs).
// One environment per request. Discovery and permission to transmit to cloud are strictly separated.
public static class ModelRouter
{
    public static IEnumerable<Model> Candidates(
        IEnumerable<Model> discovered,
        Capability required,
        int contextTokens,
        EnvironmentKind environment = EnvironmentKind.Local,
        bool allowCloudTransmission = false)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(contextTokens);
        if (!Enum.IsDefined(environment))
        {
            throw new ArgumentOutOfRangeException(nameof(environment));
        }

        if (environment == EnvironmentKind.Cloud && !allowCloudTransmission)
        {
            return [];
        }

        return discovered.Where(m =>
            m.Available &&
            m.Environment == environment &&
            !string.IsNullOrWhiteSpace(m.ProviderId) &&
            !string.IsNullOrWhiteSpace(m.Id) &&
            m.ContextTokens >= contextTokens &&
            m.Verified.HasFlag(required));
    }
}
