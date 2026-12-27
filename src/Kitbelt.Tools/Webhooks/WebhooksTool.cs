using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Requests;

namespace Kitbelt.Tools.Webhooks;

/// <summary>Catches what a service sends to this PC, and sends it on again as often as needed.</summary>
public static class WebhooksTool
{
    // One that hardly anything uses. The next one is taken when it isn't free.
    private const int Port = 4567;

    private const string Answer = "answer";

    // Those only say how the request came here.
    private static readonly string[] OfTheWay = ["Host", "Connection", "Content-Length", "Transfer-Encoding", "Expect", "Accept-Encoding"];

    private static readonly Lock OneAtATime = new();
    private static RequestCatcher? _catcher;
    private static IReadOnlyList<CaughtRequest> _before = [];

    public static ListTool Tool { get; } = new()
    {
        Id = "webhooks",
        Name = "Webhook catcher",
        Description = "See what a service sends to your PC",
        Group = ToolGroups.Web,
        Section = "Web",
        Icon = "\uE896",
        OtherWords = ["callback", "http listener", "request bin"],
        SearchHint = "Search by address or content",
        // The server is a part of the app.
        IsOnlyForApp = true,
        Options = [new(Answer, "Answer with", "200 OK", "204 No Content", "400 Bad Request", "500 Internal Server Error", "503 Service Unavailable")],
        Read = options =>
        {
            lock (OneAtATime)
            {
                if (_catcher is { } catcher)
                {
                    catcher.Status = int.Parse(options[Answer][..3], CultureInfo.InvariantCulture);
                }

                return List(_catcher?.Port, _catcher?.Caught() ?? _before, DateTime.UtcNow);
            }
        },
        NothingFound = typed => $"Nothing found for \"{typed}\".",
    };

    /// <param name="port">Null while it is off.</param>
    internal static IReadOnlyList<ListSection> List(int? port, IReadOnlyList<CaughtRequest> caught, DateTime now)
    {
        var address = $"http://localhost:{port ?? Port}";

        ListRow server = port is null
            ? new("server", "Off")
            {
                Detail = $"Start it, and it keeps everything that is sent to {address}",
                Main = new DoAction("Start", Start),
            }
            : new("server", address)
            {
                Mark = "listening",
                Detail = "Only this PC reaches it. For a service on the internet, let a tunnel such as cloudflared or ngrok lead here",
                Main = new CopyAction("Copy", address),
                More = [new DoAction("Stop", Stop)],
            };

        ListSection first = new("address", "Address", [server]);

        return caught.Count == 0 ? [first] :
        [
            first,
            new("caught", "Caught", [.. caught.Select(request => Row(request, now))]) { Note = caught.Count == 1 ? "1 request" : $"{caught.Count} requests" },
        ];
    }

    private static ListRow Row(CaughtRequest request, DateTime now)
    {
        var body = BodyOf(request);
        var isRecent = now - request.Time < TimeSpan.FromMinutes(1);

        return new(request.Id.ToString(CultureInfo.InvariantCulture), $"{request.Method} {request.Target}")
        {
            Detail = body.Length == 0 ? "No body" : Cut(string.Join(' ', body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))),
            FoundBy = Write(request),
            Value = isRecent ? "just now" : At(request.Time).From(At(now)),
            Main = new CopyAction("Copy", Write(request)),
            More =
            [
                .. body.Length == 0 ? Array.Empty<RowAction>() : [new CopyAction("Copy the body", body)],
                new EditAction("Send it on", () => Again(request)),
                new DoAction("Remove", () => Forget(request.Id, "It is off the list.")),
                new DoAction("Remove all", () => Forget(null, "The list is empty.")),
            ],
        };
    }

    private static string Cut(string text) => text.Length <= 300 ? text : text[..300];

    /// <summary>As it came, with JSON in lines.</summary>
    internal static string Write(CaughtRequest request) =>
        $"{request.Method} {request.Target}\n{string.Join('\n', request.Headers.Select(header => $"{header.Key}: {header.Value}"))}\n\n{BodyOf(request)}".TrimEnd('\n');

    private static string BodyOf(CaughtRequest request)
    {
        if (request.Body.AsSpan().Contains((byte)0))
        {
            return $"{RequestsTool.Size(request.Body.Length)} that aren't text";
        }

        var text = Encoding.UTF8.GetString(request.Body);

        if (request.IsCut)
        {
            return $"{text}\n\nOnly the first {RequestsTool.Size(RequestCatcher.MostBytes)} are here.";
        }

        try
        {
            return text.AsSpan().TrimStart() is ['{' or '[', ..] ? new JsonWriter("  ", sort: false).Write(JsonSource.ReadLines(text)) : text;
        }
        catch (JsonMistake)
        {
            return text;
        }
    }

    private static TextDraft Again(CaughtRequest request) =>
        new("Send it on", "", "", $"http://localhost:3000{(request.Target.StartsWith('/') ? request.Target : "/")}", (_, address) => SendOn(request, address))
        {
            LineName = "Address of your server",
            CanBeNamed = false,
            SaveName = "Send",
            Done = "Your server has taken it.",
        };

    /// <summary>Sends the same method, headers and body, so a signature in a header stays valid.</summary>
    internal static string? SendOn(CaughtRequest request, string address)
    {
        if (request.IsCut)
        {
            return "It was too large to keep all of it, so it can't be sent on.";
        }

        try
        {
            var answer = Sender.Send(
                new(request.Method, address.Trim(), [.. request.Headers.Where(header => !OfTheWay.Contains(header.Key, StringComparer.OrdinalIgnoreCase))], null) { Bytes = request.Body },
                follows: false,
                trustsAll: false,
                CancellationToken.None);

            return answer.Status < 400 ? null : $"Your server answered {answer.Status} {answer.Reason}.".Replace(" .", ".", StringComparison.Ordinal);
        }
        catch (RequestMistake mistake)
        {
            return mistake.Message;
        }
    }

    private static ActionResult Start()
    {
        lock (OneAtATime)
        {
            try
            {
                _catcher ??= new RequestCatcher(Port);
                _before = [];
                return new($"It listens on port {_catcher.Port} until you stop it or quit Kitbelt.", Worked: true);
            }
            catch (SocketException problem)
            {
                return new($"It can't listen. {problem.Message}", Worked: false);
            }
        }
    }

    private static ActionResult Stop()
    {
        lock (OneAtATime)
        {
            _before = _catcher?.Caught() ?? _before;
            _catcher?.Dispose();
            _catcher = null;
            return new("It doesn't listen any more. What it caught stays until the next start.", Worked: true);
        }
    }

    private static ActionResult Forget(int? id, string done)
    {
        lock (OneAtATime)
        {
            _catcher?.Forget(id);
            _before = id is null ? [] : [.. _before.Where(request => request.Id != id)];
            return new(done, Worked: true);
        }
    }

    private static Moment At(DateTime time) => new(new DateTimeOffset(time).ToUnixTimeSeconds(), 0);
}
