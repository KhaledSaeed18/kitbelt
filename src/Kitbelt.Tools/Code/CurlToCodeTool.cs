using Kitbelt.Core;
using Kitbelt.Tools.Requests;

namespace Kitbelt.Tools.Code;

/// <summary>Turns a cURL command, such as a browser copies it, into code.</summary>
public static class CurlToCodeTool
{
    private const string Language = "language";
    private const string JavaScript = "JavaScript, with fetch";
    private const string Python = "Python, with requests";
    private const string CSharp = "C#, with HttpClient";
    private const string Dart = "Dart, with http";
    private const string HttpFile = "A .http file";

    public static TextTool Tool { get; } = new()
    {
        Id = "curl-to-code",
        Command = "curl-code",
        Name = "cURL to code",
        Description = "The same request in JavaScript, Python, C# or Dart",
        Group = ToolGroups.Text,
        Section = "Make code",
        Icon = "\uE756",
        OtherWords = ["curl converter", "curl to fetch", "curl to python", "curl to c#", "httpclient", "fetch code"],
        InputHint = "Paste a cURL command. In the network tools of a browser, a right-click on a request copies one",
        Options = [new(Language, "Language", JavaScript, Python, CSharp, Dart, HttpFile)],
        Fits = CurlCommand.IsPasted,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        try
        {
            if (!CurlCommand.IsOne(input.Text))
            {
                return new("") { Problem = new("This is no cURL command. One begins with curl.", 0) };
            }

            var request = CurlCommand.Parse(input.Text);

            return new(input.Options[Language] switch
            {
                Python => RequestCode.Python(request),
                CSharp => RequestCode.CSharp(request),
                Dart => RequestCode.Dart(request),
                HttpFile => RequestCode.HttpFile(request),
                _ => RequestCode.JavaScript(request),
            })
            {
                Note = request[RequestCode.LeftOut] is null ? null : $"{RequestCode.LeftOut} left out",
            };
        }
        catch (RequestMistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position) };
        }
    }
}
