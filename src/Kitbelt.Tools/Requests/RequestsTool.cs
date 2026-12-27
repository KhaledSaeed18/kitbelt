using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Requests;

/// <summary>Sends HTTP requests, and shows the answer.</summary>
public static partial class RequestsTool
{
    private const string Redirects = "redirects";
    private const string Follow = "Follow them";
    private const string Certificates = "certificates";
    private const string TrustAll = "Trust any, for test servers";
    private const string Show = "show";
    private const string OnlyBody = "Only the body";

    public static TextTool Tool { get; } = new()
    {
        Id = "requests",
        Name = "Requests",
        Description = "Send HTTP requests and see the answer",
        Group = ToolGroups.Web,
        Section = "Web",
        Icon = "\uE724",
        OtherWords = ["http", "api", "rest api", "postman", "curl", "get", "post request", "endpoint"],
        InputHint = "Type an address, or paste a cURL command or a request:\n\nPOST https://example.com/items\nAuthorization: Bearer ...\n\n{ \"name\": \"Shoe\" }",
        Field = new("request", "Request", "The name or number of the request to send") { IsFor = text => Several().IsMatch(text) },
        Options =
        [
            new(Show, "Show", "Status, headers and body", OnlyBody),
            new(Redirects, "Redirects", Follow, "Show them"),
            new(Certificates, "Certificates", "Check them", TrustAll),
        ],
        OpensFiles = true,
        RunsWhenAsked = true,
        KeepLines = true,
        Fits = CurlCommand.IsPasted,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        try
        {
            var text = TypedFile.In(input.Text) is { } file ? ReadFile(file) : input.Text;
            var answer = Sender.Send(
                Choose(Read(text), input.Field.Trim()), input.Options[Redirects] == Follow, input.Options[Certificates] == TrustAll, input.Stop);

            return new(Write(answer, input.Options[Show] == OnlyBody))
            {
                Note = string.Create(CultureInfo.InvariantCulture, $"{answer.Status}, {answer.Time.TotalMilliseconds:0} ms, {Size(answer.Body.Length)}"),
                IsNo = answer.Status >= 400,
            };
        }
        catch (RequestMistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position, mistake.InField) { IsAboutAll = mistake.Position == 0 && !mistake.InField } };
        }
    }

    internal static IReadOnlyList<WrittenRequest> Read(string text) => CurlCommand.IsOne(text) ? [CurlCommand.Parse(text)] : RequestFile.Parse(text);

    internal static WrittenRequest Choose(IReadOnlyList<WrittenRequest> requests, string which)
    {
        if (requests.Count == 0)
        {
            throw new RequestMistake("Type an address first, such as https://example.com.", 0);
        }

        if (which.Length == 0)
        {
            // Sending the first of many by accident could change something.
            return requests.Count == 1 ? requests[0] : throw new RequestMistake(
                $"There are {requests.Count} requests here. Type which one to send: {Names(requests)}.", 0) { InField = true };
        }

        return requests.FirstOrDefault(request => which.Equals(request.Name, StringComparison.OrdinalIgnoreCase))
            ?? (int.TryParse(which, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0 && number <= requests.Count
                ? requests[number - 1]
                : throw new RequestMistake($"There is no request \"{which}\", only {Names(requests)}.", 0) { InField = true });
    }

    private static string Names(IReadOnlyList<WrittenRequest> requests) =>
        string.Join(", ", requests.Take(8).Select((request, at) => request.Name ?? (at + 1).ToString(CultureInfo.InvariantCulture))) + (requests.Count > 8 ? " and more" : "");

    private static string ReadFile(FileInfo file)
    {
        const int most = 10 * 1024 * 1024;

        try
        {
            return file.Length > most ? throw new RequestMistake("This file is too large for requests.", 0) : File.ReadAllText(file.FullName);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new RequestMistake($"Kitbelt can't read this file. {problem.Message}", 0);
        }
    }

    internal static string Write(Answer answer, bool onlyBody)
    {
        var body = BodyOf(answer);

        if (onlyBody)
        {
            return body;
        }

        var text = new StringBuilder();
        var protocol = answer.Protocol.ToString(answer.Protocol.Major >= 2 ? 1 : 2);
        text.Append($"HTTP/{protocol} {answer.Status} {answer.Reason}".TrimEnd()).Append('\n');

        foreach (var (name, value) in answer.Headers)
        {
            text.Append(name).Append(": ").Append(value).Append('\n');
        }

        return text.Append('\n').Append(body).ToString().TrimEnd('\n');
    }

    private static string BodyOf(Answer answer)
    {
        if (answer.Body.Length == 0)
        {
            return "";
        }

        var type = answer.Headers.FirstOrDefault(header => header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)).Value ?? "";

        if (answer.Body.AsSpan().Contains((byte)0))
        {
            return $"{Size(answer.Body.Length)} that aren't text{(type.Length > 0 ? $", but {type}" : "")}";
        }

        var text = EncodingOf(type).GetString(answer.Body);
        text = text.TrimStart('\uFEFF');

        if (answer.IsCut)
        {
            return $"{text}\n\nOnly the first {Size(Sender.MostBytes)} are here.";
        }

        if (type.Contains("json", StringComparison.OrdinalIgnoreCase) || (type.Length == 0 && text.AsSpan().TrimStart() is ['{' or '[', ..]))
        {
            try
            {
                return new JsonWriter("  ", sort: false).Write(JsonSource.ReadLines(text));
            }
            catch (JsonMistake)
            {
                // Then it stays as the server wrote it.
            }
        }

        return text.ReplaceLineEndings("\n");
    }

    private static Encoding EncodingOf(string type)
    {
        try
        {
            return System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(type, out var parsed) && parsed.CharSet?.Trim('"') is { Length: > 0 } name
                ? Encoding.GetEncoding(name)
                : Encoding.UTF8;
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }

    internal static string Size(long bytes) => bytes switch
    {
        1 => "1 byte",
        < 1000 => $"{bytes} bytes",
        < 1_000_000 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1000.0:0.#} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1_000_000.0:0.#} MB"),
    };

    /// <summary>A line with ### that comes after a request.</summary>
    [GeneratedRegex(@"^\s*[^\s#/@][\s\S]*?^###", RegexOptions.Multiline)]
    private static partial Regex Several();
}
