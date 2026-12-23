using System.Security.Cryptography;
using System.Text;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Adapted from operator's NTWR project (NTWR.AI.Security/ProposalIntegrity.cs).
public static class ProposalIntegrity
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static FileDigest Fingerprint(string argumentsJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argumentsJson);
        var bytes = StrictUtf8.GetBytes(argumentsJson);
        return new FileDigest(bytes.LongLength, Convert.ToHexString(SHA256.HashData(bytes)));
    }

    public static bool Verify(string argumentsJson, string expectedSha256Hex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argumentsJson);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSha256Hex);
        var actual = Fingerprint(argumentsJson).Sha256Hex;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(actual),
            Encoding.ASCII.GetBytes(expectedSha256Hex.ToUpperInvariant()));
    }
}
