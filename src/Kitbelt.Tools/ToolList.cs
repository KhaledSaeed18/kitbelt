using Kitbelt.Core;
using Kitbelt.Tools.Agents;
using Kitbelt.Tools.Android;
using Kitbelt.Tools.Base64;
using Kitbelt.Tools.Bases;
using Kitbelt.Tools.Breaks;
using Kitbelt.Tools.Calculate;
using Kitbelt.Tools.Certificates;
using Kitbelt.Tools.Code;
using Kitbelt.Tools.ColorBlind;
using Kitbelt.Tools.ColorPicker;
using Kitbelt.Tools.Colors;
using Kitbelt.Tools.Compare;
using Kitbelt.Tools.ContrastCheck;
using Kitbelt.Tools.Copied;
using Kitbelt.Tools.Cron;
using Kitbelt.Tools.Csv;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Design;
using Kitbelt.Tools.Disk;
using Kitbelt.Tools.Emoji;
using Kitbelt.Tools.Escapes;
using Kitbelt.Tools.Git;
using Kitbelt.Tools.Hashes;
using Kitbelt.Tools.HostCheck;
using Kitbelt.Tools.Hosts;
using Kitbelt.Tools.Html;
using Kitbelt.Tools.Ids;
using Kitbelt.Tools.Images;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Jwt;
using Kitbelt.Tools.KeepAwake;
using Kitbelt.Tools.Layouts;
using Kitbelt.Tools.Lines;
using Kitbelt.Tools.Links;
using Kitbelt.Tools.Inspect;
using Kitbelt.Tools.LocalHttps;
using Kitbelt.Tools.Locks;
using Kitbelt.Tools.Lorem;
using Kitbelt.Tools.Loupe;
using Kitbelt.Tools.Markdown;
using Kitbelt.Tools.Measure;
using Kitbelt.Tools.Notes;
using Kitbelt.Tools.Passwords;
using Kitbelt.Tools.Patterns;
using Kitbelt.Tools.Ports;
using Kitbelt.Tools.Projects;
using Kitbelt.Tools.Prompts;
using Kitbelt.Tools.Qr;
using Kitbelt.Tools.Recorder;
using Kitbelt.Tools.Rename;
using Kitbelt.Tools.Requests;
using Kitbelt.Tools.Rulers;
using Kitbelt.Tools.ScreenPictures;
using Kitbelt.Tools.ScreenText;
using Kitbelt.Tools.Snippets;
using Kitbelt.Tools.Sql;
using Kitbelt.Tools.Start;
using Kitbelt.Tools.Startup;
using Kitbelt.Tools.Statistics;
using Kitbelt.Tools.StatusCodes;
using Kitbelt.Tools.Url;
using Kitbelt.Tools.UrlParts;
using Kitbelt.Tools.Variables;
using Kitbelt.Tools.Versions;
using Kitbelt.Tools.Webhooks;
using Kitbelt.Tools.Xml;
using Kitbelt.Tools.Yaml;

namespace Kitbelt.Tools;

/// <summary>The built-in tools. A new tool gets one entry here and then shows up everywhere.</summary>
public static class ToolList
{
    public static IReadOnlyList<Tool> All { get; } =
    [
        JsonTool.Tool,
        XmlTool.Tool,
        SqlTool.Tool,
        JsonYamlTool.Tool,
        DateTool.Tool,
        JsonCsvTool.Tool,
        BaseTool.Tool,
        ColorTool.Tool,
        LinesTool.Tool,
        JwtTool.Tool,
        Base64TextTool.Tool,
        Base64ImageTool.Tool,
        UrlTool.Tool,
        HtmlTool.Tool,
        EscapeTool.Tool,
        CertificateTool.Tool,
        JsonToCodeTool.Tool,
        CurlToCodeTool.Tool,
        ComposeTool.Tool,
        PermissionsTool.Tool,
        IdTool.Tool,
        HashTool.Tool,
        PasswordTool.Tool,
        QrTool.Tool,
        LoremTool.Tool,
        RegexTool.Tool,
        CompareTool.Tool,
        CronTool.Tool,
        MarkdownTool.Tool,
        StatisticsTool.Tool,
        UrlPartsTool.Tool,
        ColorPickerTool.Tool,
        MeasureTool.Tool,
        RulersTool.Tool,
        LoupeTool.Tool,
        InspectorTool.Tool,
        ContrastTool.Tool,
        ScreenshotTool.Tool,
        ScreenTextTool.Tool,
        DesignTool.Tool,
        ColorBlindTool.Tool,
        ImageTool.Tool,
        AppIconsTool.Tool,
        ProjectsTool.Tool,
        PortsTool.Tool,
        KeepAwakeTool.Tool,
        GitOverviewTool.Tool,
        StartProjectTool.Tool,
        RunRecorderTool.Tool,
        SessionsTool.Tool,
        AfterSessionTool.Tool,
        UsageTool.Tool,
        AgentFilesTool.Tool,
        PromptsTool.Tool,
        RequestsTool.Tool,
        WebhooksTool.Tool,
        LocalHttpsTool.Tool,
        HostCheckTool.Tool,
        StatusCodesTool.Tool,
        AndroidTool.Tool,
        DeviceLogsTool.Tool,
        DeepLinksTool.Tool,
        CopiedTool.Tool,
        NotesTool.Tool,
        LinksTool.Tool,
        SnippetsTool.Tool,
        EmojiTool.Tool,
        CalculatorTool.Tool,
        BreaksTool.Tool,
        WindowLayoutsTool.Tool,
        BulkRenameTool.Tool,
        EnvironmentTool.Tool,
        HostsTool.Tool,
        DiskSpaceTool.Tool,
        ToolVersionsTool.Tool,
        FileLocksTool.Tool,
        StartupTool.Tool,
    ];
}
