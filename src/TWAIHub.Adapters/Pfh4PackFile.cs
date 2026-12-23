using System.Text;

namespace TWAIHub.Adapters;

public enum Pfh4PackType : uint
{
    Boot = 0,
    Release = 1,
    Patch = 2,
    Mod = 3,
    Movie = 4
}

public sealed record Pfh4EntryInfo(string Path, uint SizeBytes, long PayloadOffset);

public sealed record Pfh4HeaderInfo(
    string Magic,
    uint Bitmask,
    Pfh4PackType PackType,
    bool HasEntryTimestamps,
    uint DependencyCount,
    uint DependencyIndexLength,
    uint FileCount,
    uint FileIndexLength,
    uint Timestamp);

// Byte-exact PFH4 reader/writer verified against real Total War: Rome II .pack files
// (boot.pack, invasion.pack, data_rome2.pack).
public static class Pfh4PackFile
{
    public const string MagicString = "PFH4";
    private const uint EntryTimestampFlag = 0x40;

    public static void WriteModPack(
        string outputPath,
        IReadOnlyDictionary<string, byte[]> files,
        Pfh4PackType packType = Pfh4PackType.Mod,
        uint? unixTimestamp = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(files);

        var dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // Total War virtual paths use backslashes, sorted deterministically.
        var ordered = files
            .Select(kvp => (Path: NormalizeVirtualPath(kvp.Key), Data: kvp.Value))
            .OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var indexEntries = new List<(byte[] PathBytes, byte[] Data)>(ordered.Count);
        uint indexLen = 0;
        foreach (var item in ordered)
        {
            var pathBytes = Encoding.UTF8.GetBytes(item.Path);
            indexEntries.Add((pathBytes, item.Data));
            // 4-byte uint32 data size + UTF-8 path + NUL terminator.
            indexLen += 4u + (uint)pathBytes.Length + 1u;
        }

        var timestamp = unixTimestamp ?? (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var tmpPath = $"{outputPath}.{Guid.NewGuid():N}.tmp";

        using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var bw = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: false))
        {
            bw.Write(Encoding.ASCII.GetBytes(MagicString)); // 0x00..0x03
            bw.Write((uint)packType);                       // 0x04..0x07 (no 0x40 flag -> no per-entry timestamps)
            bw.Write(0u);                                   // 0x08..0x0B dependency count
            bw.Write(0u);                                   // 0x0C..0x0F dependency index length
            bw.Write((uint)indexEntries.Count);             // 0x10..0x13 file count
            bw.Write(indexLen);                             // 0x14..0x17 file index length
            bw.Write(timestamp);                            // 0x18..0x1B header timestamp

            foreach (var (pathBytes, data) in indexEntries)
            {
                bw.Write((uint)data.Length);
                bw.Write(pathBytes);
                bw.Write((byte)0);
            }

            foreach (var (_, data) in indexEntries)
            {
                bw.Write(data);
            }
        }

        File.Move(tmpPath, outputPath, overwrite: true);
    }

    public static (Pfh4HeaderInfo Header, IReadOnlyList<Pfh4EntryInfo> Entries) ReadIndex(string packPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packPath);
        using var fs = new FileStream(packPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: false);

        var magicBytes = br.ReadBytes(4);
        var magic = Encoding.ASCII.GetString(magicBytes);
        if (!string.Equals(magic, MagicString, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Cabecera PFH4 inválida: '{magic}'.");
        }

        var bitmask = br.ReadUInt32();
        var hasEntryTs = (bitmask & EntryTimestampFlag) != 0;
        var packType = (Pfh4PackType)(bitmask & 0x0Fu);
        var depCount = br.ReadUInt32();
        var depLen = br.ReadUInt32();
        var fileCount = br.ReadUInt32();
        var indexLen = br.ReadUInt32();
        var timestamp = br.ReadUInt32();

        fs.Seek(depLen, SeekOrigin.Current);
        var indexStart = fs.Position;
        var payloadOffset = indexStart + indexLen;
        var entries = new List<Pfh4EntryInfo>((int)Math.Min(fileCount, 100_000));
        var pathBuf = new List<byte>(128);

        for (uint i = 0; i < fileCount; i++)
        {
            var size = br.ReadUInt32();
            if (hasEntryTs)
            {
                _ = br.ReadUInt32();
            }

            pathBuf.Clear();
            byte b;
            while ((b = br.ReadByte()) != 0)
            {
                pathBuf.Add(b);
            }

            var path = Encoding.UTF8.GetString(pathBuf.ToArray());
            entries.Add(new Pfh4EntryInfo(path, size, payloadOffset));
            payloadOffset += size;
        }

        if (fs.Position - indexStart != indexLen)
        {
            throw new InvalidDataException(
                $"Índice PFH4 inconsistente: leídos {fs.Position - indexStart} bytes, esperados {indexLen}.");
        }

        var header = new Pfh4HeaderInfo(
            magic,
            bitmask,
            packType,
            hasEntryTs,
            depCount,
            depLen,
            fileCount,
            indexLen,
            timestamp);

        return (header, entries);
    }

    public static byte[]? ReadEntryBytes(string packPath, string virtualPath)
    {
        var normalized = NormalizeVirtualPath(virtualPath);
        var (_, entries) = ReadIndex(packPath);
        var match = entries.FirstOrDefault(e => string.Equals(e.Path, normalized, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return null;
        }

        using var fs = new FileStream(packPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        fs.Seek(match.PayloadOffset, SeekOrigin.Begin);
        var data = new byte[match.SizeBytes];
        var read = 0;
        while (read < data.Length)
        {
            var chunk = fs.Read(data, read, data.Length - read);
            if (chunk == 0)
            {
                throw new EndOfStreamException($"Entrada PFH4 truncada: {normalized}");
            }

            read += chunk;
        }

        return data;
    }

    public static string NormalizeVirtualPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalized = path.Trim().Replace('/', '\\').TrimStart('\\');
        if (normalized.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Ruta virtual no segura: {path}", nameof(path));
        }

        return normalized;
    }
}
