using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.StatusCodes;

/// <summary>Says what each HTTP status code means, and what to do about it.</summary>
public static class StatusCodesTool
{
    /// <summary>Those of https://www.iana.org/assignments/http-status-codes, and a few that servers use without asking.</summary>
    private static readonly (string Name, (int Code, string Name, string Meaning)[] Codes)[] Groups =
    [
        ("Success",
        [
            (200, "OK", "It worked, and the answer is in the body."),
            (201, "Created", "Something new was made. Location says where it is."),
            (202, "Accepted", "The server will do it later. Nothing is done yet."),
            (203, "Non-Authoritative Information", "A proxy in between has changed the answer."),
            (204, "No Content", "It worked, and there is nothing to send back."),
            (205, "Reset Content", "It worked. Empty the form that was sent."),
            (206, "Partial Content", "The part of a file that was asked for with Range."),
            (207, "Multi-Status", "Several answers in one, from WebDAV."),
            (208, "Already Reported", "Listed earlier in the same answer, from WebDAV."),
            (226, "IM Used", "Only what has changed since the last time."),
        ]),
        ("Redirects",
        [
            (300, "Multiple Choices", "There are several versions to choose from."),
            (301, "Moved Permanently", "It has a new address for good. Browsers remember that, and a POST may become a GET."),
            (302, "Found", "It is somewhere else for now. A POST usually becomes a GET."),
            (303, "See Other", "Get the result from another address, usually after a form."),
            (304, "Not Modified", "The copy in the cache is still good, so there is no body."),
            (305, "Use Proxy", "Not used any more."),
            (307, "Temporary Redirect", "Somewhere else for now. The method and the body stay the same."),
            (308, "Permanent Redirect", "A new address for good. The method and the body stay the same."),
        ]),
        ("Mistakes in the request",
        [
            (400, "Bad Request", "The server doesn't understand the request. Look at the JSON, the headers and the parameters."),
            (401, "Unauthorized", "Not signed in, or the token is missing, wrong or too old."),
            (402, "Payment Required", "Some services send it when a plan or a limit is used up."),
            (403, "Forbidden", "The server knows who you are, and you may not do this."),
            (404, "Not Found", "Nothing is at this address. Some servers also say it to hide what you may not see."),
            (405, "Method Not Allowed", "The address exists, but not for this method. Allow lists the ones that work."),
            (406, "Not Acceptable", "The server has no version that fits the Accept header."),
            (407, "Proxy Authentication Required", "The proxy in between wants you to sign in."),
            (408, "Request Timeout", "The request took too long to arrive."),
            (409, "Conflict", "It doesn't fit what is there now, such as a name that is taken or an old version."),
            (410, "Gone", "It was here, and won't come back."),
            (411, "Length Required", "The Content-Length header is missing."),
            (412, "Precondition Failed", "A condition such as If-Match isn't true any more."),
            (413, "Content Too Large", "The body is larger than the server allows. The limit is often in nginx or the framework."),
            (414, "URI Too Long", "The address is too long. Send the data in the body."),
            (415, "Unsupported Media Type", "Content-Type is missing, or not one that the server reads."),
            (416, "Range Not Satisfiable", "The file is shorter than the part that was asked for."),
            (417, "Expectation Failed", "The server can't do what the Expect header asks."),
            (418, "I'm a teapot", "An old joke. Some servers use it to turn away bots."),
            (421, "Misdirected Request", "This server doesn't answer for that host name."),
            (422, "Unprocessable Content", "The format is right, but the values aren't. It is common for forms that don't validate."),
            (423, "Locked", "Somebody else has locked it, from WebDAV."),
            (424, "Failed Dependency", "Something before it failed, from WebDAV."),
            (425, "Too Early", "The server doesn't want to risk that the request is sent twice."),
            (426, "Upgrade Required", "Use another protocol, such as a newer TLS or a WebSocket."),
            (428, "Precondition Required", "Send If-Match, so that nobody's change gets lost."),
            (429, "Too Many Requests", "You are over the limit. Retry-After says how long to wait."),
            (431, "Request Header Fields Too Large", "The headers are too large, often because of the cookies."),
            (451, "Unavailable For Legal Reasons", "A law or a court keeps it from being shown."),
            (499, "Client Closed Request", "Only in the logs of nginx: the client didn't wait for the answer."),
        ]),
        ("Problems of the server",
        [
            (500, "Internal Server Error", "The code of the server failed. Its log says why."),
            (501, "Not Implemented", "The server doesn't know this method."),
            (502, "Bad Gateway", "The proxy reached the app behind it, but got no valid answer. The app may have crashed."),
            (503, "Service Unavailable", "Too busy, or closed for maintenance. Retry-After may say how long."),
            (504, "Gateway Timeout", "The app behind the proxy took too long."),
            (505, "HTTP Version Not Supported", "The server doesn't speak this version of HTTP."),
            (506, "Variant Also Negotiates", "The server is set up in a circle."),
            (507, "Insufficient Storage", "The server has no space left, from WebDAV."),
            (508, "Loop Detected", "The server went in a circle, from WebDAV."),
            (511, "Network Authentication Required", "Sign in to the network first, such as in a hotel."),
            (520, "Unknown Error", "Only from Cloudflare: your server sent something it can't use."),
            (521, "Web Server Is Down", "Only from Cloudflare: your server refused the connection."),
            (522, "Connection Timed Out", "Only from Cloudflare: your server didn't answer the connection."),
            (523, "Origin Is Unreachable", "Only from Cloudflare: there is no way to your server."),
            (524, "A Timeout Occurred", "Only from Cloudflare: your server connected, and then took too long."),
            (525, "SSL Handshake Failed", "Only from Cloudflare: no TLS connection to your server."),
            (526, "Invalid SSL Certificate", "Only from Cloudflare: the certificate of your server isn't valid."),
        ]),
        ("Before the answer",
        [
            (100, "Continue", "Send the body now."),
            (101, "Switching Protocols", "From here on it is another protocol, usually a WebSocket."),
            (102, "Processing", "The server is still working on it."),
            (103, "Early Hints", "What the page will need, so that the browser can load it already."),
        ]),
    ];

    private static readonly IReadOnlyList<ListSection> All =
        [.. Groups.Select(group => new ListSection(group.Name, group.Name, [.. group.Codes.Select(code => Row(code.Code, code.Name, code.Meaning))]))];

    public static ListTool Tool { get; } = new()
    {
        Id = "status-codes",
        Name = "HTTP status codes",
        Description = "What each status code means",
        Group = ToolGroups.Web,
        Section = "Web",
        Icon = "\uE946",
        OtherWords = ["404", "500", "301", "http error", "not found"],
        SearchHint = "Search by number or word",
        Read = _ => All,
        NothingFound = typed => $"Nothing found for \"{typed}\". The first digit still tells who has to act: 4 for the request, and 5 for the server.",
    };

    private static ListRow Row(int code, string name, string meaning)
    {
        var number = code.ToString(CultureInfo.InvariantCulture);

        return new(number, $"{number} {name}")
        {
            Detail = meaning,
            Numbers = [code],
            Main = new CopyAction("Copy", $"{number} {name}"),
        };
    }
}
