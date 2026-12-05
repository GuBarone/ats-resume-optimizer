using System.Net.Sockets;
using System.Text;

namespace AtsResumeOptimizer.Api.Rag;

/// <summary>
/// Cliente RESP/TCP enxuto para Redis Stack (sem dependências externas obrigatórias).
/// Executa PING, SET EX, GET, HSET e EXPIRE em transação (MULTI/EXEC) garantindo TTL LGPD (RAG-03 / SEC-03).
/// </summary>
public sealed class RedisStackClient
{
    private readonly string _host;
    private readonly int _port;
    private readonly int _timeoutMs;

    public RedisStackClient(string? host = null, int? port = null, int timeoutMs = 1500)
    {
        _host = host ?? Environment.GetEnvironmentVariable("REDIS_HOST") ?? "localhost";
        _port = port ?? (int.TryParse(Environment.GetEnvironmentVariable("REDIS_PORT"), out var p) ? p : 6379);
        _timeoutMs = timeoutMs;
    }

    public bool IsAvailable()
    {
        try
        {
            var reply = SendCommand("PING");
            return reply is not null && reply.Contains("PONG", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public bool SetWithTtl(string key, string value, int ttlSeconds)
    {
        try
        {
            var reply = SendCommand("SET", key, value, "EX", ttlSeconds.ToString());
            return reply is not null && reply.Contains("OK", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public bool HSetWithAtomicTtl(string key, Dictionary<string, string> fields, int ttlSeconds)
    {
        try
        {
            using var client = new TcpClient();
            var connectTask = client.ConnectAsync(_host, _port);
            if (!connectTask.Wait(_timeoutMs)) return false;

            using var stream = client.GetStream();
            stream.ReadTimeout = _timeoutMs;
            stream.WriteTimeout = _timeoutMs;

            var hsetArgs = new List<string> { "HSET", key };
            foreach (var kv in fields)
            {
                hsetArgs.Add(kv.Key);
                hsetArgs.Add(kv.Value);
            }

            WriteResp(stream, ["MULTI"]);
            ReadSimpleLine(stream);
            WriteResp(stream, hsetArgs);
            ReadSimpleLine(stream);
            WriteResp(stream, ["EXPIRE", key, ttlSeconds.ToString()]);
            ReadSimpleLine(stream);
            WriteResp(stream, ["EXEC"]);
            var execLine = ReadSimpleLine(stream);
            return execLine is not null && !execLine.StartsWith('-');
        }
        catch
        {
            return false;
        }
    }

    public string? Get(string key)
    {
        try
        {
            using var client = new TcpClient();
            var connectTask = client.ConnectAsync(_host, _port);
            if (!connectTask.Wait(_timeoutMs)) return null;

            using var stream = client.GetStream();
            stream.ReadTimeout = _timeoutMs;
            stream.WriteTimeout = _timeoutMs;

            WriteResp(stream, ["GET", key]);
            var header = ReadSimpleLine(stream);
            if (header is null || header == "$-1" || !header.StartsWith('$')) return null;
            if (!int.TryParse(header[1..], out var length) || length < 0) return null;

            var buf = new byte[length];
            var read = 0;
            while (read < length)
            {
                var n = stream.Read(buf, read, length - read);
                if (n <= 0) break;
                read += n;
            }
            return Encoding.UTF8.GetString(buf, 0, read);
        }
        catch
        {
            return null;
        }
    }

    private string? SendCommand(params string[] args)
    {
        using var client = new TcpClient();
        var connectTask = client.ConnectAsync(_host, _port);
        if (!connectTask.Wait(_timeoutMs)) return null;

        using var stream = client.GetStream();
        stream.ReadTimeout = _timeoutMs;
        stream.WriteTimeout = _timeoutMs;

        WriteResp(stream, args);
        return ReadSimpleLine(stream);
    }

    private static void WriteResp(NetworkStream stream, IReadOnlyList<string> args)
    {
        var sb = new StringBuilder();
        sb.Append('*').Append(args.Count).Append("\r\n");
        foreach (var arg in args)
        {
            var bytes = Encoding.UTF8.GetBytes(arg);
            sb.Append('$').Append(bytes.Length).Append("\r\n").Append(arg).Append("\r\n");
        }
        var payload = Encoding.UTF8.GetBytes(sb.ToString());
        stream.Write(payload, 0, payload.Length);
    }

    private static string? ReadSimpleLine(NetworkStream stream)
    {
        var sb = new StringBuilder();
        int b;
        while ((b = stream.ReadByte()) != -1)
        {
            if (b == '\r')
            {
                stream.ReadByte(); // '\n'
                break;
            }
            sb.Append((char)b);
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }
}
