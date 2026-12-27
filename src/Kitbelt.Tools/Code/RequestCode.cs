using System.Text;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Requests;

namespace Kitbelt.Tools.Code;

/// <summary>Writes a request as code.</summary>
internal static class RequestCode
{
    // The library asks for what it can unpack by itself, and what it can't would arrive as noise.
    public const string LeftOut = "Accept-Encoding";

    public static string JavaScript(WrittenRequest request)
    {
        var json = Json(request);
        var text = new StringBuilder($"const response = await fetch({Quoted.Double(Address(request))}");
        var parts = new List<string>();

        if (request.Method != "GET")
        {
            parts.Add($"method: {Quoted.Double(request.Method)}");
        }

        if (Headers(request).ToArray() is { Length: > 0 } headers)
        {
            parts.Add($"headers: {{\n{string.Join("\n", headers.Select(header => $"    {Quoted.Double(header.Key)}: {Quoted.Double(header.Value)},"))}\n  }}");
        }

        if (request.Body is { } body)
        {
            parts.Add($"body: {(json is null ? Quoted.Double(body) : $"JSON.stringify({Indented(json, "  ")})")}");
        }

        if (parts.Count > 0)
        {
            text.Append($", {{\n{string.Join("\n", parts.Select(part => $"  {part},"))}\n}}");
        }

        return text.Append(");\n\nif (!response.ok) {\n  throw new Error(`The server answered ${response.status}`);\n}\n\nconst result = await response.text();").ToString();
    }

    public static string Python(WrittenRequest request)
    {
        var json = Json(request);
        var text = new StringBuilder($"import requests\n\nresponse = requests.request(\n    {Quoted.Double(request.Method)},\n    {Quoted.Double(Address(request))},\n");

        // It writes this one itself for a JSON.
        if (Headers(request).Where(header => json is null || !IsJsonType(header)).ToArray() is { Length: > 0 } headers)
        {
            text.Append($"    headers={{\n{string.Join("\n", headers.Select(header => $"        {Quoted.Double(header.Key)}: {Quoted.Double(header.Value)},"))}\n    }},\n");
        }

        if (request.Body is { } body)
        {
            text.Append(json is null ? $"    data={Quoted.Double(body)}.encode(),\n" : $"    json={PythonValue(json, "    ")},\n");
        }

        return text.Append("    timeout=30,\n)\nresponse.raise_for_status()\n\nresult = response.text").ToString();
    }

    public static string CSharp(WrittenRequest request)
    {
        var json = Json(request);
        var text = new StringBuilder("using var client = new HttpClient();\n");
        text.Append($"using var request = new HttpRequestMessage(new HttpMethod({Quoted.Double(request.Method)}), {Quoted.Double(Address(request))});\n");

        if (request.Body is { } body)
        {
            text.Append($"request.Content = new StringContent({(json is null ? Quoted.Double(body) : Quoted.Raw(Indented(json, ""), "    "))});\n");

            if (request["Content-Type"] is null)
            {
                text.Append("request.Content.Headers.ContentType = null;\n");
            }
        }

        foreach (var (name, value) in Headers(request))
        {
            var isOfBody = name.StartsWith("Content-", StringComparison.OrdinalIgnoreCase);

            if (isOfBody && request.Body is null)
            {
                continue;
            }

            if (name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                text.Append($"request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse({Quoted.Double(value)});\n");
            }
            else
            {
                text.Append($"request.{(isOfBody ? "Content." : "")}Headers.TryAddWithoutValidation({Quoted.Double(name)}, {Quoted.Double(value)});\n");
            }
        }

        text.Append("\nusing var response = await client.SendAsync(request);\nresponse.EnsureSuccessStatusCode();\n\nvar result = await response.Content.ReadAsStringAsync();");
        return (text.ToString().Contains("MediaTypeHeaderValue", StringComparison.Ordinal) ? "using System.Net.Http.Headers;\n\n" : "") + text;
    }

    public static string Dart(WrittenRequest request)
    {
        var json = Json(request);
        var text = new StringBuilder(json is null ? "" : "import 'dart:convert';\n\n");
        text.Append("import 'package:http/http.dart' as http;\n\nFuture<String> send() async {\n");
        text.Append($"  final request = http.Request({Quoted.Dart(request.Method)}, Uri.parse({Quoted.Dart(Address(request))}));\n");

        if (Headers(request).ToArray() is { Length: > 0 } headers)
        {
            text.Append($"  request.headers.addAll({{\n{string.Join("\n", headers.Select(header => $"    {Quoted.Dart(header.Key)}: {Quoted.Dart(header.Value)},"))}\n  }});\n");
        }

        if (request.Body is { } body)
        {
            // In a text of Dart, a $ begins a variable. JSON knows it by its number too.
            text.Append($"  request.body = {(json is null ? Quoted.Dart(body) : $"jsonEncode({Indented(json, "  ").Replace("$", "\\u0024", StringComparison.Ordinal)})")};\n");
        }

        return text.Append("""

              final response = await http.Response.fromStream(await request.send());

              if (response.statusCode >= 400) {
                throw Exception('The server answered ${response.statusCode}');
              }

              return response.body;
            }
            """.ReplaceLineEndings("\n")).ToString();
    }

    public static string HttpFile(WrittenRequest request)
    {
        var text = new StringBuilder($"{request.Method} {Address(request)}\n");

        foreach (var (name, value) in Headers(request))
        {
            text.Append($"{name}: {value}\n");
        }

        return request.Body is null ? text.ToString().TrimEnd('\n') : text.Append($"\n{(Json(request) is { } json ? Indented(json, "") : request.Body)}").ToString();
    }

    private static string Address(WrittenRequest request) => Sender.FullAddress(request.Address);

    private static IEnumerable<KeyValuePair<string, string>> Headers(WrittenRequest request) =>
        request.Headers.Where(header => !header.Key.Equals(LeftOut, StringComparison.OrdinalIgnoreCase) && !header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase));

    private static bool IsJsonType(KeyValuePair<string, string> header) =>
        header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) && header.Value.StartsWith("application/json", StringComparison.OrdinalIgnoreCase);

    /// <summary>The body, when it says that it is JSON, and is.</summary>
    private static JsonItem? Json(WrittenRequest request)
    {
        if (request.Body is not { } body || !request.Headers.Any(IsJsonType))
        {
            return null;
        }

        try
        {
            var source = JsonSource.Read(body);
            return source.HasComments || source.HasExtraComma ? null : source.Root;
        }
        catch (JsonMistake)
        {
            return null;
        }
    }

    private static string Indented(JsonItem json, string indent) =>
        new JsonWriter("  ", sort: false).Write(json).ReplaceLineEndings("\n").Replace("\n", $"\n{indent}", StringComparison.Ordinal);

    /// <summary>Python has its own words for true, false and null, and reads some escapes in another way.</summary>
    private static string PythonValue(JsonItem item, string indent)
    {
        var inner = indent + "    ";

        return item.Kind switch
        {
            JsonKind.True => "True",
            JsonKind.False => "False",
            JsonKind.Null => "None",
            JsonKind.Number => item.Written,
            JsonKind.Text => Quoted.Double(item.Text),
            JsonKind.Array when item.Entries.Count == 0 => "[]",
            JsonKind.Object when item.Entries.Count == 0 => "{}",
            JsonKind.Array => $"[\n{string.Join("\n", item.Entries.Select(entry => $"{inner}{PythonValue(entry.Value, inner)},"))}\n{indent}]",
            _ => $"{{\n{string.Join("\n", item.Entries.Select(entry => $"{inner}{Quoted.Double(entry.Name!)}: {PythonValue(entry.Value, inner)},"))}\n{indent}}}",
        };
    }
}
