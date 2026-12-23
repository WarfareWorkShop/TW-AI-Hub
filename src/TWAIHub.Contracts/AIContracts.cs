namespace TWAIHub.Contracts;

// Adapted from operator's NTWR project (NTWR.AI.Contracts/AI.cs).
[Flags]
public enum Capability
{
    None = 0,
    Streaming = 1,
    Vision = 2,
    ToolCalling = 4,
    StructuredOutput = 8,
    Embeddings = 16,
    Reasoning = 32
}

public enum EnvironmentKind
{
    Local,
    Cloud
}

public sealed record FileDigest(long SizeBytes, string Sha256Hex);

public sealed record Model(
    string ProviderId,
    string Id,
    EnvironmentKind Environment,
    Capability Verified,
    int? ContextTokens,
    bool Available);

public sealed record ProviderHealth(bool Ready, string? ErrorCode, string? Detail = null);

public sealed record Generation(
    string ModelId,
    string Input,
    int MaxOutputTokens,
    string? SystemPrompt = null,
    double? Temperature = null);

public sealed record Usage(long? InputTokens, long? OutputTokens, decimal? Cost, string? Currency);

public sealed record Response(string Text, Usage Usage, string? ModelId = null);

public sealed record Chunk(string Text, Usage? FinalUsage = null);

public interface IAIProvider
{
    string Id { get; }
    EnvironmentKind Environment { get; }
    Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken cancellationToken);
    Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken);
    IAsyncEnumerable<Chunk> StreamAsync(Generation request, CancellationToken cancellationToken);
}

public enum ApprovalState
{
    Pending,
    Approved,
    Rejected,
    Expired,
    Executed,
    Failed
}

public sealed record Proposal(
    Guid Id,
    string AgentId,
    string ToolId,
    string Description,
    string ArgumentsJson,
    FileDigest Payload,
    DateTimeOffset Created,
    DateTimeOffset Expires);

public sealed record Approval(Proposal Proposal, ApprovalState State, string? ApprovedBy);
