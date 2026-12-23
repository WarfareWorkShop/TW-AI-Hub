using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace TWAIHub.Providers;

public interface IMutableApiKeyStore : IApiKeyStore
{
    void SetKey(string providerId, string apiKey);
    bool DeleteKey(string providerId);
}

// Windows Credential Manager store (advapi32.dll CredWriteW / CredReadW / CredDeleteW).
// Secrets are stored encrypted by Windows DPAPI per-user, never in plain-text project files.
public sealed class WindowsCredentialStore : IMutableApiKeyStore
{
    private const uint CredTypeGeneric = 1;
    private const uint CredPersistLocalMachine = 2;
    private const int ErrorNotFound = 1168;

    private readonly string _targetPrefix;

    public WindowsCredentialStore(string targetPrefix = "TWAIHub/ApiKey/")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPrefix);
        _targetPrefix = targetPrefix;
    }

    public static bool IsSupported => OperatingSystem.IsWindows();

    public string? GetKey(string providerId)
    {
        if (!IsSupported || string.IsNullOrWhiteSpace(providerId))
        {
            return null;
        }

        var target = BuildTarget(providerId);
        if (!NativeMethods.CredReadW(target, CredTypeGeneric, 0, out var credPtr))
        {
            var err = Marshal.GetLastWin32Error();
            if (err == ErrorNotFound)
            {
                return null;
            }

            return null;
        }

        try
        {
            var cred = Marshal.PtrToStructure<CREDENTIAL>(credPtr);
            if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0)
            {
                return null;
            }

            var bytes = new byte[cred.CredentialBlobSize];
            Marshal.Copy(cred.CredentialBlob, bytes, 0, bytes.Length);
            return Encoding.Unicode.GetString(bytes);
        }
        finally
        {
            NativeMethods.CredFree(credPtr);
        }
    }

    public void SetKey(string providerId, string apiKey)
    {
        if (!IsSupported)
        {
            throw new PlatformNotSupportedException("Windows Credential Manager solo está disponible en Windows.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        var target = BuildTarget(providerId);
        var secretBytes = Encoding.Unicode.GetBytes(apiKey.Trim());
        var blobPtr = Marshal.AllocCoTaskMem(secretBytes.Length);
        try
        {
            Marshal.Copy(secretBytes, 0, blobPtr, secretBytes.Length);
            var cred = new CREDENTIAL
            {
                Type = CredTypeGeneric,
                TargetName = target,
                CredentialBlobSize = (uint)secretBytes.Length,
                CredentialBlob = blobPtr,
                Persist = CredPersistLocalMachine,
                UserName = providerId.Trim().ToLowerInvariant()
            };

            if (!NativeMethods.CredWriteW(ref cred, 0))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"No se pudo guardar la credencial '{target}'.");
            }
        }
        finally
        {
            // Clear temporary unmanaged secret buffer before freeing.
            var zeros = new byte[secretBytes.Length];
            Marshal.Copy(zeros, 0, blobPtr, zeros.Length);
            Marshal.FreeCoTaskMem(blobPtr);
        }
    }

    public bool DeleteKey(string providerId)
    {
        if (!IsSupported || string.IsNullOrWhiteSpace(providerId))
        {
            return false;
        }

        var target = BuildTarget(providerId);
        if (NativeMethods.CredDeleteW(target, CredTypeGeneric, 0))
        {
            return true;
        }

        return false;
    }

    private string BuildTarget(string providerId) =>
        $"{_targetPrefix}{providerId.Trim().ToLowerInvariant()}";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    private static class NativeMethods
    {
        [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CredReadW(string target, uint type, uint reservedFlag, out IntPtr credentialPtr);

        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CredWriteW(ref CREDENTIAL userCredential, uint flags);

        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CredDeleteW(string target, uint type, uint flags);

        [DllImport("advapi32.dll", EntryPoint = "CredFree")]
        internal static extern void CredFree(IntPtr cred);
    }
}

public sealed class CompositeApiKeyStore(params IApiKeyStore[] stores) : IApiKeyStore
{
    private readonly IApiKeyStore[] _stores = stores;

    public string? GetKey(string providerId)
    {
        foreach (var store in _stores)
        {
            var value = store.GetKey(providerId);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }
}
