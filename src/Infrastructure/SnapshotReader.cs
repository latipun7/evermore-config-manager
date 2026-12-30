using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

internal sealed class SnapshotReader(CancellationToken token)
{
    private long total;
    public int Count { get; private set; }
    public Snapshot Result { get; } = new();

    public void Add(string name, Stream input, long length) => Result.Add(name, ReadBytes(input, length));

    public byte[] ReadBytes(Stream input, long length)
    {
        if (++Count > 10_000 || length is < 0 or > 16_000_000 || (total += length) > 128_000_000)
            throw new InvalidDataException("Configuration input limit exceeded.");
        var bytes = new byte[(int)length];
        for (var offset = 0; offset < bytes.Length;)
        {
            token.ThrowIfCancellationRequested();
            var read = input.Read(bytes, offset, Math.Min(65536, bytes.Length - offset));
            if (read == 0) throw new InvalidDataException("Truncated configuration.");
            offset += read;
        }
        if (input.ReadByte() != -1) throw new InvalidDataException("Unexpected configuration length.");
        return bytes;
    }
}
