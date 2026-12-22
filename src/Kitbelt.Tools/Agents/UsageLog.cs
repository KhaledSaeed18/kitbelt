using System.Buffers;
using System.Text.Json;

namespace Kitbelt.Tools.Agents;

/// <summary>A log with one JSON object in each line, to which an agent only adds. Each part is read once.</summary>
internal abstract class UsageLog(string path)
{
    // The end of what was read. It is still there when the agent only added to the file.
    private readonly byte[] _end = new byte[64];

    private long _position;
    private DateTime _written;

    protected string FilePath => path;

    /// <summary>Where the session was started.</summary>
    public string? Folder { get; protected set; }

    public abstract IEnumerable<AgentAnswer> Answers { get; }

    /// <returns>False when what was read isn't in the file any more, so it has to be read from its start.</returns>
    public bool Update()
    {
        var info = new FileInfo(path);

        if (info.LastWriteTimeUtc == _written && info.Length == _position)
        {
            return true;
        }

        using var file = AgentFiles.Open(path);

        if (file.Length < _position || !EndOf(file).SequenceEqual(_end))
        {
            return false;
        }

        file.Position = _position;
        ReadLines(file);
        EndOf(file).CopyTo(_end, 0);
        _written = info.LastWriteTimeUtc;
        return true;
    }

    protected abstract void Take(ReadOnlySpan<byte> line);

    protected static JsonElement? ReadObject(ReadOnlySpan<byte> line)
    {
        try
        {
            var reader = new Utf8JsonReader(line);
            using var document = JsonDocument.ParseValue(ref reader);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    protected static DateTime? TimeOf(JsonElement entry) =>
        entry.TryGetProperty("timestamp", out var time) && time.ValueKind == JsonValueKind.String && time.TryGetDateTimeOffset(out var at)
            ? at.UtcDateTime
            : null;

    /// <summary>The last bytes before the place up to which the file was read.</summary>
    private byte[] EndOf(FileStream file)
    {
        var end = new byte[_end.Length];
        var length = (int)Math.Min(_position, end.Length);

        file.Position = _position - length;
        file.ReadAtLeast(end.AsSpan(0, length), length, throwOnEndOfStream: false);
        return end;
    }

    /// <summary>The last line stays for the next time when its end isn't written yet.</summary>
    private void ReadLines(FileStream file)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(1024 * 1024);
        var filled = 0;

        try
        {
            while (file.Read(buffer, filled, buffer.Length - filled) is > 0 and var read)
            {
                var (start, look, end) = (0, filled, filled + read);

                while (buffer.AsSpan(look..end).IndexOf((byte)'\n') is >= 0 and var at)
                {
                    Take(buffer.AsSpan(start..(look + at)));
                    start = look += at + 1;
                }

                _position += start;
                filled = end - start;
                buffer.AsSpan(start, filled).CopyTo(buffer);

                if (filled == buffer.Length)
                {
                    var larger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
                    buffer.CopyTo(larger, 0);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = larger;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}

/// <summary>All logs of an agent. What was read stays in memory, so the next time costs little.</summary>
internal sealed class UsageLogs<T>(Func<string, T> create)
    where T : UsageLog
{
    private readonly Dictionary<string, T> _logs = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="since">Logs that were last written before are left out.</param>
    public IReadOnlyDictionary<string, T> Read(string folder, string pattern, DateTime since)
    {
        if (!Directory.Exists(folder))
        {
            return new Dictionary<string, T>();
        }

        var everywhere = new EnumerationOptions { RecurseSubdirectories = true };
        var paths = Directory.EnumerateFiles(folder, pattern, everywhere).Where(path => File.GetLastWriteTimeUtc(path) >= since).ToArray();
        var logs = new T?[paths.Length];

        Parallel.For(0, paths.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) }, at =>
        {
            var log = _logs.GetValueOrDefault(paths[at]) ?? create(paths[at]);

            try
            {
                if (!log.Update())
                {
                    log = create(paths[at]);
                    log.Update();
                }

                logs[at] = log;
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // It is gone, or can't be read. What was read of it before still counts.
                logs[at] = log;
            }
        });

        foreach (var (path, log) in paths.Zip(logs))
        {
            _logs[path] = log!;
        }

        return paths.ToDictionary(path => path, path => _logs[path], StringComparer.OrdinalIgnoreCase);
    }
}
