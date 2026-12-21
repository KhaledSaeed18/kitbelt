using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Jwt;

/// <summary>Shows what is in a JSON web token, and checks its signature when there is a key.</summary>
public static partial class JwtTool
{
    private const string Part = "part";
    private const string Everything = "Everything";
    private const string OnlyPayload = "Only the payload";
    private const string OnlyHeader = "Only the header";

    // All of them count the seconds since 1970, which nobody can read.
    private static readonly string[] Times = ["exp", "nbf", "iat", "auth_time", "updated_at"];

    public static TextTool Tool { get; } = new()
    {
        Id = "jwt",
        Name = "JWT",
        Description = "Read and check a JSON web token",
        Group = ToolGroups.Text,
        Section = "Encode and decode",
        Icon = "\uE8D7",
        OtherWords = ["json web token", "bearer", "claims", "decode token"],
        InputHint = "Paste a token",
        Field = new("key", "Key", "To check the signature: the secret, or the public key") { IsOftenFile = true },
        Fits = text => LooksLikeToken().IsMatch(text),
        Options = [new(Part, "Show", Everything, OnlyPayload, OnlyHeader)],
        Run = input =>
        {
            TimeZoneInfo.ClearCachedData();
            return Run(input, new Moment(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 0), TimeZoneInfo.Local);
        },
    };

    /// <summary>Every token starts with {" in Base64.</summary>
    [GeneratedRegex(@"\A\s*(authorization\s*:\s*)?(bearer\s+)?[""']?eyJ[\w-]*\.[\w-]*\.[\w-]*", RegexOptions.IgnoreCase)]
    private static partial Regex LooksLikeToken();

    internal static TextResult Run(TextInput input, Moment now, TimeZoneInfo local)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        try
        {
            var token = Token.Read(input.Text);
            var signature = Check(token, input.Field);
            var part = input.Options[Part];
            var writer = new JsonWriter("  ", sort: false);

            if (part == Everything && token.Payload is not null)
            {
                ExplainTimes(token.Payload, now, local);
            }

            var payload = token.Payload is null
                ? "Encrypted. Only the receiver can read it."
                : writer.Write(token.Payload);

            var isValidNow = signature.IsValid == true && token.Payload is not null && Validity(token.Payload, now) is null;

            return new TextResult(part switch
            {
                OnlyHeader => writer.Write(token.Header),
                OnlyPayload => token.Payload is null ? "" : payload,
                _ => $"""
                    // Header
                    {writer.Write(token.Header)}

                    // Payload
                    {payload}

                    // Signature
                    {signature.Text}
                    """.ReplaceLineEndings("\n"),
            })
            {
                Note = token.Payload is null ? "Encrypted"
                    : signature.IsValid == false ? token.Signature.Length == 0 ? "No signature" : "Signature is wrong"
                    : Validity(token.Payload, now)
                    ?? (signature.IsValid == true ? "Signature is valid" : "Signature not checked"),
                // Without a key, nobody asked whether it is valid.
                IsNo = !string.IsNullOrWhiteSpace(input.Field) && !isValidNow,
            };
        }
        catch (TokenMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position) };
        }
        catch (KeyMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, 0, InField: true) };
        }
    }

    private static (bool? IsValid, string Text) Check(Token token, string key)
    {
        if (token.Payload is null)
        {
            return (null, "None, because the token is encrypted.");
        }

        if (token.Algorithm.Equals("none", StringComparison.OrdinalIgnoreCase) || token.Signature.Length == 0)
        {
            return (false, "Missing. Anyone can make or change a token like this.");
        }

        if (!SignatureCheck.Knows(token.Algorithm))
        {
            return (null, $"Not checked. Kitbelt can't check {(token.Algorithm.Length > 0 ? token.Algorithm : "it without alg in the header")}.");
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            return (null, $"Not checked. That needs the {(token.Algorithm[..2] == "HS" ? "secret" : "public key")}.");
        }

        return SignatureCheck.IsValid(token, key)
            ? (true, "Valid. It was made with this key, and nothing was changed.")
            : (false, "Wrong. It was made with another key, or something was changed.");
    }

    private static string? Validity(JsonItem payload, Moment now) =>
        TimeOf(payload.Find("exp")) is { } end && end.Seconds <= now.Seconds ? "Expired"
        : TimeOf(payload.Find("nbf")) is { } start && start.Seconds > now.Seconds ? "Not valid yet"
        : null;

    /// <summary>Puts a comment behind every time, such as "exp": 1516239022 // 8 years ago, 2018-01-18 01:30.</summary>
    private static void ExplainTimes(JsonItem payload, Moment now, TimeZoneInfo local)
    {
        foreach (var entry in payload.Entries.Where(entry => Times.Contains(entry.Name)))
        {
            if (TimeOf(entry.Value) is { } moment)
            {
                var date = moment.In(local).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                entry.After.Add($"// {moment.From(now)}, {date}");
            }
            else if (entry.Value.Kind == JsonKind.Number && entry.Value.Written.Length == 13)
            {
                entry.After.Add("// These are milliseconds, but a JWT needs seconds");
            }
        }
    }

    private static Moment? TimeOf(JsonItem? item) =>
        item is { Kind: JsonKind.Number }
        && decimal.TryParse(item.Written, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
        && Math.Abs(seconds) < 1_000_000_000_000
        && Moment.FromNanoseconds(seconds * Moment.Second) is { IsInRange: true } moment
            ? moment
            : null;
}
