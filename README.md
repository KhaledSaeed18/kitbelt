<div align="center">

<img src="https://shieldcn.dev/header/graph.svg?title=Kitbelt&subtitle=A%20native%20Windows%20toolbox%20for%20developers&theme=orange&size=lg&align=center" width="820" alt="Kitbelt" />

<p>
  <img src="https://shieldcn.dev/badge/platform-Windows-blue.svg?variant=secondary&logo=windows&logoColor=ffffff" alt="Platform: Windows" />
  <img src="https://shieldcn.dev/badge/.NET-10-purple.svg?variant=secondary&logo=dotnet&logoColor=ffffff" alt=".NET 10" />
  <img src="https://shieldcn.dev/badge/interface-WinUI%203-blue.svg?variant=secondary" alt="Interface: WinUI 3" />
  <img src="https://shieldcn.dev/badge/status-in%20development-orange.svg?variant=secondary" alt="Status: in development" />
  <a href="https://github.com/KhaledSaeed18/kitbelt/actions/workflows/ci.yml"><img src="https://shieldcn.dev/github/ci/KhaledSaeed18/kitbelt.svg?workflow=ci.yml&branch=main&variant=secondary" alt="CI status" /></a>
  <a href="LICENSE"><img src="https://shieldcn.dev/badge/license-MIT-green.svg?variant=secondary" alt="License: MIT" /></a>
</p>

<strong>Every tool within reach.</strong>

</div>

Kitbelt is a native Windows app that keeps the small tools a developer needs all day in one place:
format some JSON, test a regex, find out what is holding a port, see which AI agent is waiting for
you, measure something on screen, install a build on an Android device.

It is made to hold a lot of tools and still feel like a small app. One shortcut opens search, a few
letters find the tool, and Enter opens it.

> [!NOTE]
> Kitbelt is in early development. The window, the menu, search and the shortcut work, and so do
> the tools described below. This page describes where it is heading.

## What it is built around

- **Simple first.** Search is the main way in, and tools of the same kind look and work the same.
  Learn one and you know the rest.
- **Paste, then choose.** Paste something into search and Kitbelt suggests the tools that fit it.
- **Yours to arrange.** Show, hide, rename, reorder and pin tools, give them shortcuts, and change
  the colors, fonts and spacing.
- **Open to your own tools.** A script in any language can become a tool with its own page and
  shortcut.
- **Aware of your projects.** Processes, ports and agent sessions are grouped under the project they
  belong to.
- **Private.** No account and no telemetry.

## Getting around

| Key | What it does |
|---|---|
| Ctrl+Alt+K | opens search from any app; type a few letters, then press Enter |
| Ctrl+K | opens search inside Kitbelt |
| Alt+Left | goes back |
| Arrow keys | move between tools on a page |
| Ctrl+Shift+C | copies the result of a text tool |
| Delete | ends the selected process, after asking |
| Esc | stops aiming at the screen |

Paste a text into search, such as JSON, a token, a date, a regex or the path of a file, and it shows the
tools that fit. Press Enter and the tool opens with the text already in it.

Right-click a tool to pin it to the home page. There, drag the pinned tools into the order you like.

Closing the window keeps Kitbelt running, so the shortcut works everywhere. Its icon next to the
clock opens it again, and a right-click on the icon quits it.

To have the shortcut ready as soon as you sign in, right-click the icon and choose **Start with
Windows**. Kitbelt then waits next to the clock, without opening its window.

## Make it yours

Right-click a tool and choose **Customize** to give it another name, move it to another group, hide it, or
give it a shortcut. Search still finds a renamed tool by its original name.

A shortcut opens its tool from any app, also while Kitbelt's window is closed. Click into the box and press
the keys, such as Ctrl+Alt+J. Keys that another app or tool already has are refused, and so are those that
most apps need themselves, such as Ctrl+C. The shortcut for search is under **Settings**.

**Settings**, at the bottom of the menu, lists every tool with a switch. A tool that is off is in neither
the menu, the home page nor search. It keeps its pin, its options and its shortcut for when you
turn it on again.

Under **Look** in the settings you change how Kitbelt looks. Each choice shows at once, and **Reset the
look** brings everything back.

- Light, dark, or the same as Windows.
- The colors of Windows or **Terracotta**, a warm theme with square corners, in light and dark.
- An accent color from the list, or your own, such as `#d9634a`. Kitbelt makes it lighter or darker where it
  would be hard to read.
- Round or square corners, and normal or compact spacing.
- Any font that is installed, and another one for inputs and results.

Kitbelt doesn't change the colors of a high contrast theme of Windows.

## Tools

Text tools all work the same way: paste on the left, and the result is on the right. It follows while
you type. What you paste stays on your PC and is never saved.

**JSON** formats, checks and searches.

- Numbers and texts stay exactly as they were written, and comments stay where they are.
- A mistake is explained in plain words, with a button that shows the place.
- Search with [JSONPath](https://www.rfc-editor.org/rfc/rfc9535), such as `$.items[?@.price < 10].name`.
- JSON Lines, with one value on each line, works too. A search looks through all of them.
- Under Options you choose the indent, or everything on one line, and whether to sort the names.

**JSON and YAML** turns one into the other. It sees by itself which one you pasted.

- Numbers keep their digits, and a text gets quotes only where YAML would misread it.
- Values that YAML repeats with `&`, `*` and `<<` are written out in JSON.
- Comments are left out, and it says so.

**Dates and Unix time** shows a date in every form: Unix time, ISO 8601, your time and another time zone.

- It reads what programs and people write, such as `1766188800`, `Sun, 20 Dec 2026 09:30:00 GMT`,
  `9 pm Tokyo`, `tomorrow 15:00` or `now`.
- Type a city above the boxes to see the same moment there.
- Paste a list of dates and choose one form under Options to convert them all at once.
- The time zones come from Windows, so they are as up to date as your PC.

**JWT** shows what is in a JSON web token, with the times in a form you can read.

- It says when a token has expired or isn't valid yet.
- Put the secret or the public key above the boxes to check the signature. A PEM text, a certificate
  and a JWK all work.
- Like everything you paste, the token and the key stay on your PC and are never saved.

**Base64 text** encodes text as Base64, and decodes it again.

- It sees by itself whether you pasted text or Base64. The options can tell it which way to go.
- Decoding takes both alphabets, with or without = at the end, and with line breaks.
- An address such as `data:text/plain;base64,...` is decoded as well.
- Packed with GZip, it is unpacked too. The options can pack text before it is encoded.
- Text that Windows wrote with two bytes for each letter, such as PowerShell's `-EncodedCommand`, is
  read as well.

**URL encoding** writes text so that a web address can hold it, and turns `%20` and the like back into
text.

- It sees by itself whether you pasted text or something encoded. The options can tell it which way to go.
- By default it encodes one value, such as a search term. The options can encode a whole address
  instead, which keeps its `/`, `?` and `&` and what is encoded already.
- When decoding, `+` becomes a space, except in the path of an address, as in `/c++/`.
- Addresses from older pages that aren't UTF-8 are read as Latin-1.

**UUID and ULID** makes unique ids, and reads the ones you paste.

- It shows a new random UUID as soon as it opens. **New** makes another, and a number makes that many.
- The options make UUIDs of version 7 or ULIDs instead, which sort by the time they were made, and
  write UUIDs in capital letters, without hyphens or in braces.
- Paste ids, one on each line, to see what kind they are and when they were made. A ULID is shown as a
  UUID too, and a UUID of version 7 as a ULID.

**Hashes** shows MD5, SHA-1, SHA-2, SHA-3 and CRC-32 of a text or a file at once.

- Paste the path of a file, as Explorer's **Copy as path** gives it, to get the hashes of the file.
- Paste a hash into the box above to compare. It may be in hex, also with `:` or `-` between the pairs,
  or in Base64, and with the file name around it as `sha256sum` writes it. The note says which hash
  matches.
- Anything else in that box is taken as a key, and the result shows HMACs instead.
- The text is hashed exactly as typed, as UTF-8, so a line break at the end changes the hash.
- SHA-3 needs Windows 11 24H2 or later.

**Regex** tests a regular expression on your text.

- Type the pattern above the boxes. Each match is shown with its line and character, such as `2:7`, and
  with its groups. The options can show only the matches, ready to copy.
- `s/old/new/` replaces every match. The new text can hold groups, such as `$1`, `\1` or `${name}`, and
  `\n` for a new line.
- By default `^` and `$` stand for the start and end of each line, and capital letters count. The options
  change both.
- A pattern pasted as `/error/i` works as in JavaScript: the letters behind it decide, and not the
  options. Every match is shown, with or without `g`.
- A mistake is explained in plain words, and a pattern that would run forever is stopped after a second.
- Patterns are read as in [.NET](https://learn.microsoft.com/en-us/dotnet/standard/base-types/regular-expression-language-quick-reference).
  Other languages differ in a few places: .NET counts groups with a name after all the others, for example.
- Lines end with `\n`, also when the text was copied with `\r\n`.

**Compare texts** shows what differs between two texts, lists or files.

- Lines that are only in the first text start with `-`, and those only in the second with `+`. Marks below a
  changed line show which words are different.
- The number in front is that of the line in its own text. Same lines have the number of the first text.
- Texts with very long lines are compared word by word instead, with `[-what is gone-]` and
  `{+what is new+}`. The options can choose this for any text.
- As lists, the order doesn't matter, and the result shows what is only in one of them. An item that is
  there twice counts once.
- The options can also show everything, and ignore spaces, empty lines and capital letters.
- When only spaces or only capital letters differ, it says so.
- Paste the path of a file into either box to compare what is in it.
- Whether lines end with `\n` or `\r\n` makes no difference.

**Projects** shows your projects, and what runs in each one.

- A project is a folder with a Git repository. Kitbelt finds them by itself, up to four folders deep in your
  user folder and three on your drives. Somewhere else, a project shows up while something runs in it.
- Those where something runs come first, with their programs, ports and memory. The others show when Git
  was last used in them.
- **Open folder** opens it in Explorer. The menu of a row shows its processes, where you can end them,
  opens its address in the browser, and copies its path.

**Ports and processes** shows what runs on your PC, grouped by project, and ends it.

- Type a port, such as `3000` or `localhost:3000`, to see what uses it, or that it is free. Names,
  projects and process numbers work too.
- **End** asks first. A program with a window gets the chance to save, as if you closed it yourself.
- The menu of a row opens its address in the browser or its folder, and copies its command.
- What belongs to Windows or runs as administrator is listed, but Kitbelt can't end it.
- A project is the closest folder with a Git repository.

Screen tools start as soon as you open them: the screen stands still, and a zoomed-in view follows the
pointer. Click to copy, or press Esc to cancel. Opened with Ctrl+Alt+K, they leave the app you are in
where it is.

**Color picker** copies the color of any pixel.

- Under Options you choose what a click copies: HEX, RGB, HSL or OKLCH. The page shows the last color
  in all of them.
- The arrow keys move the pointer by one pixel, and Enter does the same as a click.
- Kitbelt's own window isn't in the picture, so you can pick what is behind it.

Background tools keep working while the window is closed. The icon next to the clock tells what is on,
and its menu turns it off.

**Keep awake** stops your PC from going to sleep.

- Choose a time or type one, such as `45 min`. Or type a port or a program to stay awake for as long
  as it runs. A short restart of a server doesn't end it.
- Kitbelt tells you when it ends by itself.
- Under Options you choose whether the screen stays on too.
- Closing the lid or choosing Sleep still works, and quitting Kitbelt ends it.

## Settings

Everything you choose is in `%APPDATA%\Kitbelt\settings.json`. Edit the file and the change applies
as soon as you save it.

```json
{
  "shortcut": "Ctrl+Alt+K",
  "startWithWindows": false,
  "pinned": ["json"],
  "hidden": ["hashes"],
  "names": { "regex": "Patterns" },
  "groups": { "json": "mine" },
  "shortcuts": { "json": "Ctrl+Alt+J" },
  "look": {
    "mode": "dark",
    "colors": "terracotta",
    "accent": "",
    "font": "",
    "codeFont": "Consolas",
    "corners": "round",
    "spacing": "compact"
  },
  "tools": {
    "json": { "indent": "4 spaces" }
  }
}
```

Leave `shortcut` empty to turn it off. The groups are `text`, `screen`, `projects` and `mine`, for **My
tools**. Whatever is empty under `look` is automatic.

## Build it yourself

You need Windows 10 (version 2004) or later and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Visual Studio and Developer Mode
aren't needed.

```powershell
git clone https://github.com/KhaledSaeed18/kitbelt
cd kitbelt
dotnet run -c Release --project src/Kitbelt.App
```

The first start takes longer than the next ones.

Run the tests with:

```powershell
dotnet test -c Release
```

## How it is built

C# and .NET 10, with WinUI 3 from the Windows App SDK for the interface.

- **`src/Kitbelt.Core`** holds the catalog behind the menu, search and the settings. It has no
  interface code.
- **`src/Kitbelt.Tools`** holds the tools, one folder for each. A text tool is a function that gets a
  text and returns one, a list tool is a function that returns rows, a screen tool is a function that
  says what is at a pixel, and a background tool says how to start and when to stop. The page comes
  with it.
- **`src/Kitbelt.App`** is the window, the pages, the search panel and the overlay of the screen tools.
- **`tests`** covers the core and the tools, and checks the limits that keep the app simple: a short menu, short
  sections, and a search that puts the right tool first.

A tool is described once, in `ToolList.cs`. The menu, the pages and search all read it from there.

To try the app with another tool list or theme, start it with `--tools <file.json>` or
`--theme light`. With `--settings <folder>` it uses another settings folder and leaves yours alone.
With `--hidden` it starts without its window.

## License

MIT. See [LICENSE](LICENSE). The licenses of the libraries in it are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
