<div align="center">

<img src="design/readme/icon.png" width="88" alt="">

# Kitbelt

**Every tool within reach.**

A native Windows app for the small tools a developer needs all day.<br>
Press a shortcut, type a few letters, and you are in the tool.

[Get it](#get-kitbelt) · [Tools](#tools) · [Shortcuts](#getting-around) · [Terminal](#in-a-terminal) · [Make it yours](#make-it-yours) · [How it is built](#how-it-is-built)

**[Download for Windows](https://github.com/KhaledSaeed18/kitbelt/releases/latest)**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="design/readme/hero-dark.png">
  <img src="design/readme/hero-light.png" width="100%" alt="Kitbelt formatting an order in JSON. In front of it the search window lists the tools for the letters co, with Color formats first.">
</picture>

<sub>Windows 10 and 11 · C# and .NET 10 · WinUI 3 · <a href="LICENSE">MIT license</a> · <a href="https://github.com/KhaledSaeed18/kitbelt/actions/workflows/ci.yml">Builds and tests</a></sub>

</div>

Format some JSON, test a regex, check a token, find out what is holding a port. Each of these is a
website, a command to look up, or an app of its own. Kitbelt keeps them in one place, and what you paste
stays on your PC.

It is made to hold a lot of tools and still feel like a small app.

## Highlights

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="design/readme/search.png" alt="A JSON text pasted into search, which suggests JSON, and JSON, YAML and TOML">
      <h3>Paste, then choose</h3>
      Paste a text, a token, a date or the path of a file into search. Kitbelt suggests the tools that fit, and
      opens the one you choose with the text already in it.
    </td>
    <td width="50%" valign="top">
      <img src="design/readme/regex.png" alt="The regex tool with a pattern, and three matches with their named groups">
      <h3>Learn one, know them all</h3>
      Text tools have the input on the left and the result on the right. It follows while you type, and mistakes
      are explained in plain words.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="design/readme/ports.png" alt="A search for localhost:3000 shows the node server of the project storefront, with a button to end it">
      <h3>It knows your projects</h3>
      See which project holds a port, how much memory it takes, and end it from there.
    </td>
    <td width="50%" valign="top">
      <img src="design/readme/themes.png" alt="The home page in the Terracotta colors, half in light and half in dark">
      <h3>It looks the way you like</h3>
      Light or dark, colors, accent, fonts, corners and spacing. Rename, move, hide and pin tools, and give them
      shortcuts.
    </td>
  </tr>
</table>

- **Native and light on its feet.** No browser inside, and one shortcut opens it from any app.
- **Private.** No account and no telemetry. What you paste is never saved, and Kitbelt goes online only
  for the web tools, when you tell it to.
- **Open for your own tools.** A script in any language becomes a tool [with a small file](#your-own-tools).
- **In your terminal too.** `kitbelt json data.json` gives the same result as the app, and works in scripts.
- **All in a file.** Every setting is in one JSON file that you can edit, copy and keep in Git.

## Get Kitbelt

**[Download the latest version](https://github.com/KhaledSaeed18/kitbelt/releases/latest)**, for Windows 10 (version 2004)
or later on a 64-bit PC. Nothing else has to be installed, and [the changelog](CHANGELOG.md) says what is new.

| File | What it is |
|---|---|
| **Kitbelt-…-setup.exe** | installs it for you alone, without an administrator, and puts it in the start menu |
| **Kitbelt-….zip** | needs no installing; unpack it and open `Kitbelt.exe` in it |

Then press <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>K</kbd> in any app. To have the shortcut ready as soon as you sign in,
right-click Kitbelt's icon next to the clock and choose **Start with Windows**.

<details>
<summary><b>Update or remove it</b></summary>

- **To update**, open the installer of the new version. It closes Kitbelt after asking, and your settings stay. With the
  zip, right-click the icon next to the clock to quit Kitbelt, and unpack the new one.
- **To hear about new versions**, choose **Watch**, **Custom** and **Releases** on GitHub. Kitbelt never goes online by
  itself, so it doesn't look for them.
- **To remove it**, use **Installed apps** in the settings of Windows. Your settings and everything you saved, such as
  notes, stay in `%APPDATA%\Kitbelt` until you delete that folder.

</details>

### The warning of Windows

When you open the installer, Windows shows **Windows protected your PC**. Choose **More info**, then **Run anyway**.

It appears because Kitbelt has no paid signature yet, so Windows doesn't know who made it. It doesn't mean that something
was found. On a PC with **Smart App Control**, Windows may block Kitbelt completely, also one you built yourself. There is
no way around that yet.

<details>
<summary><b>Check your download</b></summary>

You don't have to take my word for it. GitHub builds every download from the code on this page, and keeps a proof of that.
With the [GitHub CLI](https://cli.github.com) you can check yours:

```powershell
gh attestation verify (Get-Item Kitbelt-*-setup.exe) --repo KhaledSaeed18/kitbelt
```

Or compare its hash with the one in `SHA256SUMS.txt`, next to the download:

```powershell
Get-FileHash Kitbelt-*-setup.exe
```

</details>

## Tools

There are 77 so far. Open one to see all it can do. Fifty-three of them also work [in a terminal](#in-a-terminal).
What is missing can be [a script of yours](#your-own-tools).

| Group | What it is for |
|---|---|
| [Text and data](#text-and-data) | format, convert, check and compare JSON, SQL, dates, tokens, colors, regex and more |
| [Projects and processes](#projects-and-processes) | see what runs, what holds a port and what isn't committed, and start a project at once |
| [AI agents](#ai-agents) | follow the sessions, tokens, files and prompts of Claude Code, Codex and OpenCode |
| [Web and mobile](#web-and-mobile) | send requests, catch webhooks, check a host, and work with Android devices |
| [Screen and interfaces](#screen-and-interfaces) | pick colors, measure, take screenshots, copy text from the screen and convert images |
| [Everyday](#everyday) | clipboard history, notes, snippets, a calculator, window layouts and more |
| [System](#system) | environment variables, the hosts file, disk space, file locks and startup programs |

### Text and data

Text tools all work the same way: paste on the left, and the result is on the right. It follows while
you type. What you paste stays on your PC and is never saved. A text file can also be dropped on the box, or pasted after
copying it in Explorer.

<details>
<summary><b>JSON</b> formats, checks and searches.</summary>

- Numbers and texts stay exactly as they were written, and comments stay where they are.
- A mistake is explained in plain words, with a button that shows the place.
- Search with [JSONPath](https://www.rfc-editor.org/rfc/rfc9535), such as `$.items[?@.price < 10].name`.
  A search that takes longer than 5 seconds is stopped.
- JSON Lines, with one value on each line, works too. A search looks through all of them.
- Under Options you choose the indent, or everything on one line, and whether to sort the names.

</details>

<details>
<summary><b>XML</b> formats it and says what is wrong.</summary>

- Every element gets a line of its own. Texts, quotes and entities stay as they were written, and where text stands
  next to a tag nothing moves, because every space counts there.
- When a tag isn't closed, it shows that tag, and not the place far below where it was noticed.
- Put the path of an XSD above the boxes to check against it. Kitbelt never loads anything from the internet for it.

</details>

<details>
<summary><b>SQL</b> puts a long query into a form that you can read.</summary>

- It works for PostgreSQL, MySQL, SQL Server, SQLite and others, and for several queries at once.
- What fits stays on one line. Only spaces, line breaks and the case of keywords change, never a name or a value.
- Under Options you choose the indent, and whether keywords become capital letters.

</details>

<details>
<summary><b>JSON, YAML and TOML</b> turns one of them into another. It sees by itself which one you pasted.</summary>

- JSON becomes YAML, and the other two become JSON. Under Options you choose another one, such as TOML from YAML.
- Numbers keep their digits, and a text gets quotes only where YAML would misread it.
- Values that YAML repeats with `&`, `*` and `<<` are written out.
- Comments are left out, and it says so. TOML has no null, so those values are left out there too.

</details>

<details>
<summary><b>JSON and CSV</b> turns a list of objects into a table, and a table into JSON.</summary>

- It sees by itself which one you pasted, and whether commas, semicolons, tabs or bars are between the values. Cells
  copied from Excel work too.
- Under Options you choose what a table looks like: CSV, tabs to paste into Excel, or a Markdown table.
- Objects inside objects become columns such as `home.city`. In JSON, `007` and long numbers stay text, because they
  are ids.

</details>

<details>
<summary><b>Dates and Unix time</b> shows a date in every form: Unix time, ISO 8601, your time and another time zone.</summary>

- It reads what programs and people write, such as `1766188800`, `Sun, 20 Dec 2026 09:30:00 GMT`,
  `9 pm Tokyo`, `tomorrow 15:00` or `now`.
- Type a city above the boxes to see the same moment there. A country works too when all of it has the same
  time, such as `India`, and so do letters such as `EST`, `CET` or `JST`, but not `BST` or `IST`, which stand
  for more than one zone.
- Paste a list of dates and choose one form under Options to convert them all at once.
- 12 digits such as `202612201530` are read as milliseconds, and it says so. Write `20261220T1530` for the date.
- The time zones come from Windows, so they are as up to date as your PC.

</details>

<details>
<summary><b>Letter case and lines</b> writes a name in every case, and puts lists in order.</summary>

- Type `user profile id` or `userProfileId` to see it as camelCase, snake_case, kebab-case, a slug for a
  web address and more.
- Under Options you choose one case for a whole list, sort its lines, turn them around, or remove duplicates
  and empty lines.
- `file 2` comes before `file 10`. Lines that only differ in spaces at the end are the same line.

</details>

<details>
<summary><b>Number bases</b> shows a number in decimal, hex, binary and octal.</summary>

- Type `255`, `0xFF`, `0b1010` or `ff`. A list works too, with one number on each line.
- For a negative number it shows how it stands in memory, and for `0xFFFFFFFE` that it can also be -2.

</details>

<details>
<summary><b>Color formats</b> shows a color as HEX, RGB, HSL and OKLCH.</summary>

- It reads all of them, also with a value for how much shines through, and the names of CSS such as `teal`.
- Paste a list and choose one form under Options to convert all of its colors.

</details>

<details>
<summary><b>JWT</b> shows what is in a JSON web token, with the times in a form you can read.</summary>

- It says when a token has expired or isn't valid yet.
- Put the secret or the public key above the boxes to check the signature. A PEM text, a certificate
  and a JWK all work.
- Like everything you paste, the token and the key stay on your PC and are never saved.

</details>

<details>
<summary><b>Base64 text</b> encodes text as Base64, and decodes it again.</summary>

- It sees by itself whether you pasted text or Base64. The options can tell it which way to go.
- Decoding takes both alphabets, with or without = at the end, and with line breaks.
- An address such as `data:text/plain;base64,...` is decoded as well.
- Packed with GZip, it is unpacked too. The options can pack text before it is encoded.
- Text that Windows wrote with two bytes for each letter, such as PowerShell's `-EncodedCommand`, is
  read as well.

</details>

<details>
<summary><b>Base64 images</b> turns an image into text for a web page, and back.</summary>

- Drop an image, or paste its path. The result is an address such as `data:image/png;base64,...`, or a line of HTML, CSS
  or Markdown that shows it.
- Paste such an address, or code with one inside, to see the image. **Save** writes the same file that was turned into
  text.
- It knows PNG, JPEG, GIF, WebP, AVIF, ICO, BMP and SVG, and looks into the file, because its name can be wrong.

</details>

<details>
<summary><b>URL encoding</b> writes text so that a web address can hold it, and turns <code>%20</code> and the like back into text.</summary>

- It sees by itself whether you pasted text or something encoded. The options can tell it which way to go.
- By default it encodes one value, such as a search term. The options can encode a whole address
  instead, which keeps its `/`, `?` and `&` and what is encoded already.
- When decoding, `+` becomes a space, except in the path of an address, as in `/c++/`.
- Addresses from older pages that aren't UTF-8 are read as Latin-1.

</details>

<details>
<summary><b>HTML encoding</b> writes text so that a page shows it as it is, and turns it back.</summary>

- It sees by itself which way to go. `&lt;b&gt;` becomes `<b>`, and `<b>` becomes `&lt;b&gt;`.
- Under Options, letters such as é can become numbers too, for pages that don't use UTF-8.

</details>

<details>
<summary><b>Escaped characters</b> adds the backslashes that a text needs in code, or removes them.</summary>

- `"{\"a\": 1}"` from a log becomes `{"a": 1}`, which JSON can read.
- It knows the escapes of JSON, JavaScript, C#, Java, Python, C and Go, such as `\n`, `\u00e9` and `\x41`.

</details>

<details>
<summary><b>Certificates</b> shows who a certificate is for, who signed it and how long it is valid.</summary>

- Paste the PEM text, or the path of a `.pem`, `.crt` or `.cer` file. A chain with several certificates works too.
- In a terminal, `kitbelt cert server.crt` ends with 1 when a certificate has expired, so a script can check it.
- When you paste a private key by mistake, it says so and shows nothing of it.

</details>

<details>
<summary><b>JSON to code</b> writes the types for a JSON in TypeScript, C# or Dart.</summary>

- Paste an example, such as the answer of an API. Each object becomes a type of its own, and the same shape twice
  becomes one type.
- What isn't in every item of a list may be missing in the type too, and a value that is sometimes null can be null.
- Type a name for the first type. The others get theirs from the JSON.
- C# gets records for `System.Text.Json`, and Dart gets classes with `fromJson` and `toJson`.

</details>

<details>
<summary><b>cURL to code</b> writes the same request in JavaScript, Python, C# or Dart.</summary>

- In the network tools of a browser, a right-click on a request copies it as cURL. Paste it here.
- It can make a `.http` file too, for your editor and for **Requests**.
- Nothing is sent. Look for keys and cookies in the code before you share it.

</details>

<details>
<summary><b>Docker run to Compose</b> makes a <code>compose.yaml</code> out of a <code>docker run</code> command.</summary>

- Ports, volumes, variables, networks, limits and health checks become what Compose calls them. Volumes with a name get
  their entry at the end.
- `$(pwd)` becomes `.`, the folder of the file.
- When it doesn't know an option, it says which one.

</details>

<details>
<summary><b>File permissions</b> says what <code>chmod 755</code> and <code>rwxr-xr-x</code> mean.</summary>

- Type the number, the letters, `u=rwx,go=rx`, or paste a line of `ls -l`. It shows all the others, and who may do what.
- It knows setuid, setgid and the sticky bit, and says when everybody can change a file.

</details>

<details>
<summary><b>UUID and ULID</b> makes unique ids, and reads the ones you paste.</summary>

- It shows a new random UUID as soon as it opens. **New** makes another, and a number makes that many.
- The options make UUIDs of version 7 or ULIDs instead, which sort by the time they were made, and
  write UUIDs in capital letters, without hyphens or in braces.
- Paste ids, one on each line, to see what kind they are and when they were made. A ULID is shown as a
  UUID too, and a UUID of version 7 as a ULID.

</details>

<details>
<summary><b>Hashes</b> shows MD5, SHA-1, SHA-2, SHA-3 and CRC-32 of a text or a file at once.</summary>

- Paste the path of a file, as Explorer's **Copy as path** gives it, to get the hashes of the file.
- Paste a hash into the box above to compare. It may be in hex, also with `:` or `-` between the pairs,
  or in Base64, with a label such as `SHA-256:` in front, and with the file name around it as `sha256sum`
  writes it. The note says which hash matches.
- Anything else in that box is taken as a key, and the result shows HMACs instead.
- The text is hashed exactly as typed, as UTF-8, so a line break at the end changes the hash.
- SHA-3 needs Windows 11 24H2 or later.

</details>

<details>
<summary><b>Passwords and tokens</b> makes random passwords, keys for an API and PINs.</summary>

- The first one is there right away, with 20 letters, digits and signs. **New** makes another one.
- It leaves out signs that cause trouble in a terminal or a config file, such as quotes, `$` and backslashes.
- **Easy to read out** has no letters that look alike. The note says how strong it is.
- The random numbers come from Windows, as for its own keys. Nothing is saved, and what you copy stays out of the
  clipboard history.

</details>

<details>
<summary><b>QR codes</b> turns a link or a text into a code for the camera of a phone.</summary>

- **Copy** takes it as an image, and **Save** makes a PNG of up to 2048 pixels.
- For the sign-in of a Wi-Fi, choose it under Options and type its name, and the password on the next line. A phone that
  sees the code joins without typing.
- A code still works when a part of it is damaged or covered. How much is up to you, and more makes the code larger.
- `kitbelt qr` draws it in the terminal.
- To read a code that you see on your screen, use **Text from screen**.

</details>

<details>
<summary><b>Lorem ipsum</b> makes text without a meaning, to see how a page looks with one.</summary>

- Type how many you need, and choose paragraphs, sentences or words. It can write them as HTML too.

</details>

<details>
<summary><b>Regex</b> tests a regular expression on your text.</summary>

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

</details>

<details>
<summary><b>Compare texts</b> shows what differs between two texts, lists or files.</summary>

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

</details>

<details>
<summary><b>Cron</b> says in words when a cron expression runs, and shows the next ten times.</summary>

- `*/15 9-17 * * 1-5` is every 15 minutes from 09:00 to 17:59 on Monday to Friday.
- Type `UTC` or a city above the boxes when it runs on a server there. You see both clocks.
- It also reads seconds in front, `@daily` and the like, `?` as in Quartz, and a whole crontab.

</details>

<details>
<summary><b>Markdown preview</b> shows Markdown as it will look, or as HTML.</summary>

- Type on the left and see headings, lists, tasks, tables, quotes and code on the right.
- **Copy** gives the HTML. Under Options you can see it too.
- It follows the rules of CommonMark, with the tables, tasks and struck text of GitHub.
- Nothing is loaded from the internet, so an image is shown as its words. Links to web and mail addresses open with a
  click.

</details>

<details>
<summary><b>Text statistics</b> counts characters, words, sentences, lines and bytes.</summary>

- An emoji is one character, as you see it. **Length in code** is what most programming languages say.

</details>

<details>
<summary><b>URL parts</b> shows every part of a web address on its own, decoded.</summary>

- Each parameter has its own line, so a long address with an address inside is easy to read.
- For a host such as `xn--caf-dma.example` it shows the name that people see.

</details>

<br>

<div align="center">
  <img src="design/readme/compare.png" width="75%" alt="Compare texts with two settings files. Marks below the changed lines show which numbers are different.">
  <br>
  <sub>Compare texts marks the words that changed, not only the lines.</sub>
</div>

### Projects and processes

<details>
<summary><b>Projects</b> shows your projects, and what runs in each one.</summary>

- A project is a folder with a Git repository. Kitbelt finds them by itself, up to four folders deep in your
  user folder and three on your drives. Somewhere else, a project shows up while something runs in it.
- Those where something runs come first, with their programs, ports and memory. The others show when Git
  was last used in them.
- **Open folder** opens it in Explorer. The menu of a row starts the project, writes a note for it, shows
  its processes, where you can end them, opens its address in the browser, and copies its path.

</details>

<details>
<summary><b>Ports and processes</b> shows what runs on your PC, grouped by project, and ends it.</summary>

- Type a port, such as `3000` or `localhost:3000`, to see what uses it, or that it is free. Names,
  projects and process numbers work too.
- **End** asks first. A program with a window gets the chance to save, as if you closed it yourself.
- The menu of a row opens its address in the browser or its folder, and copies its command.
- What belongs to Windows or runs as administrator is listed, but Kitbelt can't end it.
- A project is the closest folder with a Git repository.

</details>

<details>
<summary><b>Keep awake</b> stops your PC from going to sleep.</summary>

- Choose a time or type one, such as `45 min`, `1h30` or `7 days`. Or type a port or a program to stay
  awake for as long as it runs. A short restart of a server doesn't end it.
- Kitbelt tells you when it ends by itself.
- Under Options you choose whether the screen stays on too.
- Closing the lid or choosing Sleep still works, and quitting Kitbelt ends it.

</details>

<details>
<summary><b>Git overview</b> shows where you still have work to commit or push.</summary>

- Only what needs you is on top: changed files, commits that aren't pushed, conflicts, stashes, other branches that are only
  on this PC, commits on no branch, and a merge or rebase that isn't finished. An empty top means nothing is forgotten.
- The menu of a row opens the project in a terminal or on its web page, such as GitHub, and copies the name of the branch.
- It only reads, and never goes online. What can be pulled is as of your last fetch. A project without a server never waits
  to be pushed, and says that it is only on this PC.
- A repository can name programs in its settings that Git starts by itself. Kitbelt has them switched off while it asks, so
  what changed inside a submodule isn't shown.
- It needs [Git](https://git-scm.com/downloads/win) 2.35 or later.

</details>

<details>
<summary><b>Start project</b> opens the editor, the terminal and the servers of a project at once.</summary>

- Choose what belongs to a project, one thing on each line: a command such as `npm run dev`, an editor such as
  `code .`, a web address or a folder. Kitbelt suggests your editor and the server of the project, and starts nothing
  before you save it.
- **Start** opens all of it. Each command gets a tab of its own in the terminal, so you see what it writes and Ctrl+C
  ends it. An address on your PC opens as soon as its server is ready.
- When the project already runs, Kitbelt says so and doesn't start a second server by accident.
- It is all in [`start.json`](#the-settings-file) with your settings, and never in the project.

</details>

<details>
<summary><b>Run recorder</b> runs a command and shows what it started, what took the time and what it left running.</summary>

- The command runs in a window of its own, in the folder you choose. **Projects** can start it too, with the folder
  filled in.
- Every program is counted, also those that are over in a moment, and the ones that worked the most come first.
- What still runs after the command is done is at the top, and **End** ends it after asking.
- The last 20 recordings stay until Kitbelt quits. Nothing is written to disk.

</details>

Keep awake, Loupe, Rulers and guides, Design overlay and Break reminders go on while the window is closed. The icon next to
the clock tells what is on, and its menu turns it off.

### AI agents

<details>
<summary><b>Sessions</b> shows which session of Claude Code, Codex or OpenCode needs you, works or is idle.</summary>

- Sessions show up by themselves, with what needs you first. Kitbelt only reads the files that the agents keep about
  their sessions, and changes nothing in their settings.
- **Show** brings the window of a session to the front, such as its terminal. The menu of a row opens its folder,
  copies its path and shows its processes.
- Windows tells you within seconds when a session needs you, also while Kitbelt's window is closed. A click on the
  message opens the list.
- Under Options you choose to hear also when work of more than 30 seconds is done, or nothing at all.
- Codex and OpenCode don't note down that they wait for a permission, so such a session shows as working. Theirs stay
  in the list for half an hour after they were last used, or for a day while the agent is open in that folder.

</details>

<details>
<summary><b>After a session</b> shows what an agent ran, and what it left running.</summary>

- For each session of Claude Code and Codex it lists the commands, with the ones that failed marked. OpenCode isn't in
  it yet.
- A server or another program that a command left running is at the top, with its port and the command it came from.
  **End** ends it after asking.
- Windows doesn't keep who started what. So a program counts when it began while a command of the session ran, works in
  the folder of the session, and doesn't belong to one of your terminals.

</details>

<details>
<summary><b>Usage</b> shows how many tokens Claude Code, Codex and OpenCode used, per day and per project.</summary>

- The number of a row is what was new: what the model read for the first time, and what it wrote. What it got from the
  cache is much more and costs much less, so it stands next to it and isn't added.
- A session counts for the project it was started in. An answer counts once, also when it is in several logs.
- Under Options you choose the last 7 or 30 days, only today, or everything.
- The numbers come from the logs of the agents and go back only as far as those. Claude Code deletes its own after 30
  days, unless you tell it otherwise. Kitbelt saves none of it.
- It shows no prices, because they change and depend on your plan.

</details>

<details>
<summary><b>Agent files</b> shows what Claude Code, Codex and OpenCode read and use in each project.</summary>

- Instructions such as `CLAUDE.md` and `AGENTS.md`, MCP servers, plugins, skills and hooks, each with the agents that
  read it. What counts for all projects comes first.
- A click opens the file, and the menu of a row opens its folder or copies its path. Kitbelt never changes any of them.
- Of an MCP server or a hook it shows only which program it starts, or at which host it is. Arguments, passwords, keys
  and full addresses stay in the file.
- What is switched off says so. When a settings file has a mistake, the list names the line.
- Search also finds a kind, such as `mcp` or `skill`.

</details>

<details>
<summary><b>Prompts</b> keeps the prompts you use again, ready to paste.</summary>

- **New prompt** opens a window for the text. Without a name, its first words become the name.
- Type a few letters of a prompt and press <kbd>Enter</kbd>. It is copied, so you can paste it into any app.
- The menu of a row changes a prompt, opens its folder, or moves it to the Recycle Bin. Where Windows has none, such as on
  a network drive, Kitbelt asks before it deletes one for good.
- Each prompt is a text file in `%APPDATA%\Kitbelt\prompts`, so any editor and Git work with it too. Kitbelt also shows
  `.md` and `.txt` files that you put there, and a folder in there gets its own heading.

</details>

### Web and mobile

<details>
<summary><b>Requests</b> sends an HTTP request and shows the answer.</summary>

- Type an address, or a whole request with its method, headers and body. A cURL command works too, for example one that
  the browser copied.
- It reads `.http` files, with variables and several requests in one file. Then you say which one to send.
- The answer comes with its status, its headers and the time it took, and JSON gets lines.
- Nothing is sent before you press **Run**. Under Options you choose whether to follow redirects, and whether to trust
  any certificate, for test servers.

</details>

<details>
<summary><b>Webhook catcher</b> shows what a service sends to your PC.</summary>

- **Start** opens an address such as `http://localhost:4567`, which keeps the method, headers and body of everything
  that is sent there. Only your PC reaches it, so a service on the internet needs a tunnel such as cloudflared or ngrok.
- **Send it on** gives a caught request to your own server, byte for byte, as often as you like. A signature stays
  valid.
- Under Options you choose what it answers, for example an error, to see whether the service tries again.
- It keeps the last 100 in memory, until the next start or until Kitbelt quits.

</details>

<details>
<summary><b>Local HTTPS</b> gives your servers names such as <code>https://shop.test</code>.</summary>

- **New name** asks for a name and the port of your server, and makes a certificate that browsers on this PC trust.
  Windows asks you before it trusts one. Firefox may need the setting that uses the certificates of Windows.
- Names end with `.test` or `.localhost`, because those two never belong to a real site. A `.test` name also needs an
  entry in the hosts file, for which Windows asks for an administrator.
- Each certificate is good for its one name only. No authority is made that could sign others.
- The names work while Kitbelt runs. **Delete** also removes the certificate and the entry.

</details>

<details>
<summary><b>Host check</b> shows the DNS records, the certificate and the answer time of a host.</summary>

- It says whether the certificate is trusted, how long it is still valid and who signed it, and what is wrong with it.
- The time is split into finding the name, connecting, TLS and the answer.
- Type a name such as `example.com`, with a port or as a whole address if you like. It asks only after you press
  **Run**.

</details>

<details>
<summary><b>HTTP status codes</b> says what each code means.</summary>

- Search by number or by word, such as `404` or `gateway`. The explanations are in plain words.

</details>

<details>
<summary><b>Android devices</b> installs apps, takes screenshots and mirrors the screen.</summary>

- Drop an `.apk` file on the page to install it. The data of an older version stays.
- Screenshots and recordings of the screen go to your Pictures and Videos.
- **Let it reach a port of this PC** makes `localhost:3000` on the phone lead to your server.
- **Connect over Wi-Fi** pairs a phone without a cable. **Mirror the screen** is there when scrcpy is installed.
- It needs adb, which comes with Android Studio and with scrcpy.

</details>

<details>
<summary><b>Device logs</b> shows what the app on your phone writes, as it happens.</summary>

- It follows the app that is in front, also after it was started again. Under Options you see all apps, or only errors.
- A crash is one row, and **Copy** takes all of its lines.

</details>

<details>
<summary><b>Deep links</b> opens a link on a device and says which app takes it.</summary>

- Type a link such as `shop://items/5`. It says when no app takes it, before you open it.
- The last 10 links stay in the list until Kitbelt quits.

</details>

### Screen and interfaces

Screen tools start as soon as you open them: the screen stands still, and a zoomed-in view follows the
pointer. Click to copy, or press <kbd>Esc</kbd> to cancel. Opened with the shortcut, they leave the app you
are in where it is.

<details>
<summary><b>Color picker</b> copies the color of any pixel.</summary>

- Under Options you choose what a click copies: HEX, RGB, HSL or OKLCH. The page shows the last color
  in all of them.
- The arrow keys move the pointer by one pixel, and Enter does the same as a click.
- Kitbelt's own window isn't in the picture, so you can pick what is behind it.

</details>

<details>
<summary><b>Measure</b> tells how large something on the screen is, or how far apart.</summary>

- Drag from one corner to the other, or click one and then the other. The size is copied, such as `300 × 170`, and the
  page also shows the width, the height and the diagonal.
- The first and the last pixel both count, and the zoomed-in view helps to hit them.
- With the keyboard, go to a corner with the arrow keys and press <kbd>Enter</kbd>, then do the same for the other one.
- Under Options you choose to count as at 100% display scaling, as CSS and design tools do.

</details>

<details>
<summary><b>Rulers and guides</b> puts rulers at the edges of every screen, and lines that stay on top.</summary>

- Opening it turns it on. Click a ruler to place a line at that pixel, or drag to place it exactly. Drag its number to move
  it, or click the number to remove it.
- A line is exactly one pixel wide, and clicks go through it to the app below. The rulers themselves take clicks, so what is
  behind them can't be reached. When all lines are placed, choose **Only the guides** under Options.
- The page lists all of them, such as `x 320, y 96`. Type there for exact places, or empty the box to remove them all. On
  another screen it is `x 320 on screen 2`.
- They count the pixels of the screen, from its upper left corner, and are still there after a restart of Kitbelt.
- Open it again from another app to turn it off, or use its page or the menu of the icon next to the clock.
- They show up in screenshots, and you can measure from one line to the other.

</details>

<details>
<summary><b>Loupe</b> magnifies what is at the pointer, while you go on working.</summary>

- Opening it turns it on. The view follows the pointer and is live, so you can watch an animation or a hover effect. Clicks
  and keys go to the app below.
- Open it again from another app to turn it off, or use its page or the menu of the icon next to the clock. A shortcut of
  its own is the quickest way, see [Names, places and shortcuts](#names-places-and-shortcuts).
- Under Options you choose 2, 4, 8 or 16 times larger, also while it is on.
- It hides while you aim with another screen tool, and it doesn't show up in screenshots, recordings or shared screens.

</details>

<details>
<summary><b>Inspector</b> shows the size, the role and the spacing of any part of an app.</summary>

- Point at a button, a text or anything else. It gets a frame, and lines show how many pixels it is to what is around it.
- A click copies the size, such as `100 × 32`. The page also lists the role, the name, the id and all four gaps.
- A gap goes to the nearest edge: of a neighbor, or of the part that everything lies in.
- Under Options you choose whether to count as at 100% display scaling, as CSS and design tools do.
- It knows what apps tell screen readers, so it also shows a missing name or a wrong role. An app that tells nothing,
  hangs or runs as administrator may only show the size of its window.
- It leaves out text that you type into a box or edit on a web page, as long as the app says that it can be edited.

</details>

<details>
<summary><b>Contrast check</b> tells whether a text can be read on its background.</summary>

- Click a pixel of the text, then one of its background. The ratio is copied, such as `4.54:1`. Small letters are smoothed
  at their edges, so aim at the middle of a stroke.
- Or type two colors into the box, such as `#777 on white` or `hsl(210, 50%, 40%) on #123`. It reads HEX, `rgb()`, `hsl()`
  and `oklch()`, but no see-through colors, because their contrast depends on what is behind them.
- It says what the colors are enough for under [WCAG 2.2](https://www.w3.org/TR/WCAG22/#contrast-minimum): normal text,
  large text and icons. Large means 24 pixels, or about 19 when it is bold.
- When normal text is too weak, it names the closest color that can be read.

</details>

<details>
<summary><b>Screenshot</b> takes a picture of a window or any part of the screen, to draw on, copy or save.</summary>

- Click a window, or drag over an area. The picture is copied at once, and its page shows it. A click on the empty desktop
  takes the whole screen.
- **Arrow** and **Number** point out what matters. The numbers count up by themselves.
- **Hide** covers what nobody should see. It isn't a blur, which can sometimes be undone: only the average color of the area
  is left. Then press **Copy** again, because the first copy still shows everything.
- **Undo** takes back the last step, and **Save** makes a PNG file.
- It takes what can be seen, so a window that is partly covered stays covered. Kitbelt itself is never in the picture.

</details>

<details>
<summary><b>Text from screen</b> copies text that can't be selected, such as in a picture or a video.</summary>

- Drag over the text, or click two corners around it. The text is copied, and the page shows all of it.
- It uses the text recognition of Windows, which works offline, and reads the first of your Windows languages that it knows.
- With a QR code in the frame, you get what is in the code, such as its link. The code can be turned or a little damaged.
- The columns of a table have a tab between them, so you can paste it into a spreadsheet.
- Under Options you choose whether it keeps the line breaks or makes one paragraph.
- Check what it read. Normal text works well, but code often comes out with wrong or missing characters, and without its
  indents.

</details>

<details>
<summary><b>Design overlay</b> lays an image of a design over the running app, to see where the two differ.</summary>

- Open an image, paste one with <kbd>Ctrl</kbd>+<kbd>V</kbd>, or drop one on the page. It is on the screen at once, half
  see-through, and clicks go through it to the app below.
- Hide the design before you use Color picker below it, which would otherwise read the mixed color.
- Drag the handle above its upper left corner to move it. A click on the handle hides the design, and another one shows it
  again. Going back and forth shows even small differences.
- For an exact place, type it on the page, such as `x 100, y 80`.
- Under Options you choose how see-through it is, and its size: half or a third for designs saved at 2x or 3x, or larger by
  the display scaling, as in CSS.
- It reads PNG, JPEG, GIF, BMP and TIFF, and WebP when Windows can, up to 50 million pixels. It doesn't read SVG.
- The place is still there after a restart of Kitbelt. The image isn't, because Kitbelt never saves it.
- Open it again from another app to turn it off, or use its page or the menu of the icon next to the clock.

</details>

<details>
<summary><b>Color-blind preview</b> shows the screen as someone color-blind sees it.</summary>

- The screen stands still and shows how someone green-blind sees it. A click goes on to red-blind, blue-blind, no color at
  all, and the usual colors to compare.
- The keys <kbd>1</kbd> to <kbd>5</kbd> go straight to one of them, and the arrow keys go back and forth.
  <kbd>Esc</kbd> or a right click closes it.
- It shows the strongest form of each kind, calculated as in
  [a study from 2009](https://doi.org/10.1109/TVCG.2009.113). What one person sees can be different, so use it to find
  problems, and not as proof that there are none.

</details>

<details>
<summary><b>Convert and resize images</b> changes the format, the size and the compression of an image.</summary>

- Open an image, paste one with <kbd>Ctrl</kbd>+<kbd>V</kbd>, or drop one on the page, one at a time. It reads PNG, JPEG,
  GIF, BMP and TIFF, and WebP, HEIC and AVIF when Windows can, up to 50 million pixels.
- Type a width or a height, in pixels or as a part such as `50%`. The other one follows, so nothing gets distorted.
- Choose PNG or JPEG, and how good the JPEG is. The page shows at once how the result looks and how large the file will be.
- **Save** suggests the folder of the image, with the new size in the name. **Copy** puts the result on the clipboard.
- The new file has nothing in it about the place or the camera. A photo that lies on its side is turned upright.
- Of an animated image, it takes the first picture.

</details>

<details>
<summary><b>App icons</b> makes every icon size an app needs out of one image.</summary>

- Open an image, paste one, or drop one on the page. A square one with 1024 pixels or more is best. The page shows how it
  looks at 16, 32, 48 and 128 pixels.
- Choose everything, or only one of them:
  - **Web**: `favicon.ico`, the icon for the iPhone home screen, icons for a web app, a manifest, and the lines for your page.
  - **Windows**: `app.ico` with all sizes from 16 to 256.
  - **Android**: the folder `res` with adaptive, round and older icons, and the picture for the Play Store.
  - **iOS**: `AppIcon.appiconset` for Xcode.
- **Save in a folder** always makes a new folder, so nothing you have is replaced. The page says where each part goes.
- Phones cut icons into a circle or another shape. Kitbelt makes the image just small enough that nothing of it is cut off.
- Where an icon can't have clear parts, they get white or black, as you choose. An image without clear parts goes on in the
  color of its upper left corner.

</details>

### Everyday

<details>
<summary><b>Clipboard history</b> finds what you copied before, and pastes it again.</summary>

- Type a few letters and press <kbd>Enter</kbd>. It is pasted into the app you were in before Kitbelt.
- The menu of a row pastes it as plain text, without colors, links and sizes, only copies it, or removes it.
- It is the history of Windows, the same that <kbd>Win</kbd>+<kbd>V</kbd> shows: the last 25 texts and pictures. Kitbelt
  saves none of it, and what a password manager keeps out of it isn't here either.
- When the history is off in Windows, the page says so and opens the setting.
- Windows doesn't let Kitbelt press keys in an app that runs as administrator. There it copies, and you press
  <kbd>Ctrl</kbd>+<kbd>V</kbd>.

</details>

<details>
<summary><b>Notes</b> keeps what you want to remember, in general or for one project.</summary>

- **New note** opens a window for the text. Without a name, its first words become the name.
- The search looks into the whole text, and <kbd>Enter</kbd> opens the first note in the list. The newest comes first.
- **New note** in the menu of a project, in **Projects**, puts the note under a heading with the name of the project.
- Each note is a text file in `%APPDATA%\Kitbelt\notes`, so any editor and Git work with it too. A folder in there gets its
  own heading.
- Notes are not encrypted, so they are no place for passwords.

</details>

<details>
<summary><b>Links</b> keeps your web pages, folders and files under a name.</summary>

- **New link** asks for a name and an address or a path. `example.com/board`, `localhost:3000`, `C:\Work` and addresses that
  open an app, such as `ms-settings:display`, all work.
- Search finds your links too, by name and by address. So <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>K</kbd> and a few letters open
  one from any app.
- They are in one file, `%APPDATA%\Kitbelt\links.json`, that you can edit, copy and keep in Git.

</details>

<details>
<summary><b>Snippets</b> turns a short name into a long text, in any app.</summary>

- **New snippet** asks for a name and a text. With the name `mail`, typing `;mail` in any app becomes that text.
- It is off until you turn it on, because Kitbelt has to see the keys you press for it. It keeps none of them, except for
  letters after a `;` that can still become one of your snippets.
- `{date}`, `{time}` and `{clipboard}` are filled in, and `{cursor}` says where to go on typing. For another way to write
  a date, there is `{date:yyyy-MM-dd}`.
- What you copied before is on the clipboard again right after, and a snippet never gets into the clipboard history.
- It leaves boxes for passwords alone, as far as the app says that it is one, and apps that run as administrator.
- Each snippet is a text file in `%APPDATA%\Kitbelt\snippets`, so any editor and Git work with it too. The files are not
  encrypted.

</details>

<details>
<summary><b>Emoji and symbols</b> finds an emoji, an arrow or a sign by its name.</summary>

- Type `rocket`, `right arrow` or `euro`. **Copy** takes it, and its menu copies it for HTML or JavaScript.
- Paste a sign to see what it is called and what number it has.
- The names are those of Unicode, in English, with some everyday words such as `done` or `idea`.

</details>

<details>
<summary><b>Calculator</b> works with percentages and units, and adds up a list.</summary>

- Type `(1200 - 15%) / 12`, `15% of 80` or `0xff + 1`. The result is there while you type, and `0.1 + 0.2` is 0.3.
- `1.5 GB in MB`, `24 px in rem`, `90 min in h` or `20 °C in °F` converts. It knows units of data, time, length, weight and
  temperature, and what comes out of them: `5 GB / 100 Mbit/s` is 400 s, or 6 min 40 s.
- Each line is a sum of its own, and `sum` adds up all lines above. A line can have a name, such as `Rent: 800`.
- `1,000` is a thousand and `1,5` is one and a half. When a number can be read in two ways, Kitbelt says which one it took.
- A GB is a billion bytes and a GiB is 1,073,741,824. Next to the result is always the other one.
- For more, there are `^`, `%` for what is left of a division, `pi`, `sqrt`, `round`, `floor`, `ceil`, `abs`, `ln`, `log2` and
  `log10`.

</details>

<details>
<summary><b>Break reminders</b> reminds you to look away and stretch.</summary>

- Turn it on, and choose the time between two breaks under Options. After that much work, a message of Windows tells you.
- Five minutes away from the PC count as a break, so it doesn't remind you right after lunch.
- It waits while a presentation, a game or a video fills the screen.
- It is on again when Kitbelt starts the next time, until you turn it off.

</details>

<details>
<summary><b>Window layouts</b> moves windows, keeps one in front, and puts all of them back.</summary>

- **Keep in front** holds a window above all others, such as a video, a log or a note. **Release** lets it go again.
- The menu of a window moves it to a place on its screen, such as **Left half** or **Middle**, or to the next screen.
- **Edit places** in the same menu changes them. Each line is a name and four numbers in percent, such as
  `Wide: 0 0 70 100`: where it starts from the left and the top, and how wide and high it is.
- **Save layout** remembers where all windows are, and **Restore** puts them back, also after a second screen was away. It
  moves windows that are open, and names the apps that aren't.
- Windows doesn't let Kitbelt change the window of an app that runs as administrator.

</details>

<details>
<summary><b>Bulk rename</b> gives many files a new name at once.</summary>

- Choose files or a folder, or drop or paste them. Next to each name you see the new one before anything happens.
- Replace a part of the names, or leave **Find** empty and write whole new ones: `Trip {n:001}` makes `Trip 001.jpg`,
  `Trip 002.jpg` and so on, in the order of Explorer. `{date}` is the day the file was changed, and `{name}` its name now.
- Under Options, find with a pattern, as in **Regex**, and use what it found as `$1`. You can also change the case of the
  letters, and endings such as `.jpg`.
- It never replaces another file. When one file can't be renamed, all of them keep their names.
- **Undo** gives the files their old names back, until you quit Kitbelt.

</details>

### System

<details>
<summary><b>Environment variables</b> changes them one by one, and shows what is wrong with your PATH.</summary>

- Each folder of the PATH has a row of its own. One that is **missing** or **there twice** says so.
- **Remove** takes a folder out of the PATH, and its menu edits it, moves it up or adds another one after it. **Undo**
  brings back what was there.
- **New variable** and **Edit** are for all the others. A value that looks like a secret, such as `API_TOKEN`, is hidden
  until you copy it or edit it.
- Programs see a change after their next start, also a terminal.
- The variables of the whole PC are there too. For those, Windows asks for an administrator.

</details>

<details>
<summary><b>Hosts file</b> leads a name to an address, on your PC only.</summary>

- **New entry** asks for a name and an address, such as `shop.test` and `127.0.0.1`.
- **Turn off** keeps an entry for later, and **Turn on** brings it back. The menu edits, copies or deletes it.
- All other lines of the file stay exactly as they are, with their comments.
- Windows asks for an administrator before each change.

</details>

<details>
<summary><b>Disk space</b> finds caches and old dependencies, and gives you the space back.</summary>

- It measures what npm, Yarn, pip, uv, NuGet, Gradle, Cargo, Go, Flutter, Playwright and Electron have downloaded.
- It finds what was installed or built in your projects, such as `node_modules`, `.next`, `target`, `bin` and `obj`, and
  says when each project was last used. Such a folder only counts next to the file it is made from, such as
  `package.json`.
- **Delete** asks first, and says how the content comes back. It doesn't go to the Recycle Bin, because that would free
  nothing.
- It deletes nothing while a program uses it, nothing that Git keeps, and never what a link leads to.
- The menu of a drive opens the clean-up of Windows, for everything else.

</details>

<details>
<summary><b>Tool versions</b> shows which Node, Python or .NET runs in a terminal.</summary>

- It knows about 30 programs, from languages to package managers, Git, Docker and FFmpeg, and shows the ones you have.
- When there are two of one, the first on the PATH runs. The other one is under **Also installed**, together with what
  nvm, fnm, Volta and the installers of Python, Java and .NET keep.
- It says when `python` only opens the Microsoft Store, although there is a real one.
- It starts each program once to ask for its version, and tells it to stay offline.

</details>

<details>
<summary><b>File locks</b> shows which program holds a file or folder that you can't delete.</summary>

- Paste a path, also with the quotes of **Copy as path**, or drop a file or folder on the page.
- For a folder it looks at everything in it, and says which file a program holds.
- **End** ends the program after asking. What belongs to Windows or runs as administrator is listed, but can't be ended.
- In a very large folder, programs that run as administrator can be missing. The page says so.

</details>

<details>
<summary><b>Startup programs</b> shows what starts with Windows, with an off switch.</summary>

- **Turn off** keeps a program from starting the next time, and **Turn on** brings it back. Nothing is deleted, and Task
  Manager shows the same.
- What starts for all users is marked. To switch that, Windows asks for an administrator.
- For apps from the Microsoft Store, a row opens the settings of Windows, because only those can change them.

</details>

## Getting around

| Key | What it does |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>K</kbd> | opens search from any app; type a few letters of a tool, an app or a file, then press Enter |
| <kbd>Ctrl</kbd>+<kbd>K</kbd> | opens search inside Kitbelt |
| <kbd>Alt</kbd>+<kbd>Left</kbd> | goes back |
| Arrow keys | move between tools on a page |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>C</kbd> | copies the result of a text tool |
| <kbd>Ctrl</kbd>+<kbd>Enter</kbd> | runs Requests, Host check and the tools of your own |
| <kbd>Enter</kbd> | in Prompts, copies the first one in the list, or the selected one. In Notes it opens it, and in Clipboard history it pastes it |
| <kbd>Delete</kbd> | ends the selected process, after asking |
| <kbd>Space</kbd> | marks the first corner of a screenshot, <kbd>Enter</kbd> the other one |
| <kbd>Ctrl</kbd>+<kbd>Z</kbd> | takes back what you drew last on a screenshot |
| <kbd>Esc</kbd> | stops aiming at the screen |

Search finds more than tools:

- **Apps** of the start menu, also by their first letters, such as `vsc` for Visual Studio Code.
- **Projects**, which open as a folder, and your own [links](#everyday).
- **Files and folders** by name, in your user folder, in your projects and on other built-in drives. `shop readme` finds the
  readme in the folder shop. What programs make, such as `node_modules`, is left out.
- A script or a program among the files is shown in its folder, and never started.

Under **Settings** you can make it find only tools.

Closing the window keeps Kitbelt running, so the shortcut works everywhere. Its icon next to the
clock opens it again, and a right-click on the icon quits it.

Right-click a tool to pin it to the home page. There, drag the pinned tools into the order you like.

## In a terminal

The text tools and most lists, such as **Ports and processes**, **Git overview** and **Tool versions**, are also a
command, and so are [your own tools](#your-own-tools). It doesn't come with the download yet.
[Get the source and the .NET SDK](#build-it-yourself), and install it in the folder of Kitbelt:

```powershell
dotnet pack src/Kitbelt.Cli -c Release
```

```powershell
dotnet tool update --global Kitbelt.Cli --source artifacts
```

The same two commands update it after a `git pull`. It goes where .NET keeps its tools, a folder that the .NET SDK
puts on your PATH, so a new terminal finds it. `dotnet tool uninstall --global Kitbelt.Cli` removes it again.

```powershell
kitbelt
kitbelt json package.json --path '$.scripts'
Get-Content data.json | kitbelt yaml
kitbelt hash setup.exe --with setup.exe.sha256
git log -1 --format=%ct | kitbelt dates --zone Tokyo
kitbelt jwt token.txt --key public.pem
kitbelt compare old.txt new.txt
kitbelt case 'user profile id' --to snake
kitbelt uuid 5 --kind 7
kitbelt csv people.json --make semicolons
kitbelt cron '0 9 * * 1-5' --zone UTC
kitbelt password 3
kitbelt calc '1.5 GB in MB'
kitbelt ports 3000
kitbelt git
kitbelt start
kitbelt sessions
kitbelt after-session
kitbelt usage --period today
kitbelt agent-files mcp
kitbelt prompts review
kitbelt notes printer
kitbelt requests https://api.github.com/zen
kitbelt host-check example.com
kitbelt status-codes 404
kitbelt tool-versions node
kitbelt file-locks build
```

`kitbelt` alone lists the tools, and `kitbelt json --help` shows the options of one. They are the same as in the
app, except for alerts, and part of a choice is enough: `--kind 7` means **UUID version 7, sorted by time**. The
command always starts from the defaults and doesn't read your settings, so a choice in the app never changes what a
script does. Only your own tools come from the folder with the settings.

- **Input.** If there is a file with that name, it is read, and anything else is taken as the text itself. What is
  missing comes from the pipe, and `-` stands for it, as in `git show HEAD:a.txt | kitbelt compare - a.txt`.
- **Line breaks.** One at the very end isn't part of the text, because `echo` adds it. Only `compare`, `hash` and `count`
  look at it, and `hash` and `count` take every byte of a file as it is, as `sha256sum` and `wc` do.
- **Output.** Only the result goes to the output, in UTF-8. Mistakes and notes go to the error output.
- **Keys.** What you type stays in the history of your terminal, so give `--key` and `--with` a file with a secret in
  it, and not the secret itself.
- **Limits.** A text can have up to 100 MB, and `hash` takes files of any size.
- **Only reading.** Except for your own tools, it changes nothing on your PC. It shows what runs with its process number, but
  doesn't end anything, and `kitbelt start` shows what starts with a project, but doesn't start it. `kitbelt requests`
  does send the request you give it.
- **Ports.** `:3000` looks for the port alone, and `3000` also for a process with that number.

| Exit code | What it means |
|---|---|
| 0 | it worked |
| 1 | there is a mistake in the input, or the answer is no: nothing was found, the texts differ, the hash doesn't match, or a token isn't valid with the `--key` |
| 2 | the command was typed wrong |

<details>
<summary>In Windows PowerShell and Git Bash</summary>

- **Windows PowerShell 5.1** turns letters such as é into `?` in a pipe. This line in your `$PROFILE` changes it for
  all programs. PowerShell 7 needs only the part about `[Console]`.

  ```powershell
  $OutputEncoding = [Console]::InputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
  ```

- It also removes the double quotes inside an argument, so hand JSON over in a pipe or a file.
- **Git Bash** turns an argument that starts with a slash, such as `/error/i`, into a path. Type
  `--pattern error --case same` instead, or put `MSYS_NO_PATHCONV=1` in front of the command.

</details>

## Make it yours

### Names, places and shortcuts

Right-click a tool and choose **Customize** to give it another name, move it to another group, hide it, or
give it a shortcut. Search still finds a renamed tool by its original name.

A shortcut opens its tool from any app, also while Kitbelt's window is closed. Click into the box and press
the keys, such as Ctrl+Alt+J. Keys that another app or tool already has are refused, and so are those that
most apps need themselves, such as Ctrl+C. The shortcut for search is under **Settings**.

**Settings**, at the bottom of the menu and in search, lists every tool with a switch. A tool that is off is
in neither the menu, the home page nor search. It keeps its pin, its options and its shortcut for when you
turn it on again.

### Your own tools

A script in any language can be a tool, with its own page, shortcut and command. Put it in a folder in
`%APPDATA%\Kitbelt\tools`, with a `tool.json` next to it:

```json
{
  "name": "Make a slug",
  "run": "slug.js"
}
```

It is in search within a second, without a restart. The script gets the text on its standard input, and what it writes
is the result. It runs when you press **Run**, and **Stop** ends it with everything it started.

**New tool** under **Settings** makes the folder for you. [OWN-TOOLS.md](OWN-TOOLS.md) says what else a tool can have,
such as options, and is written so that you can also hand it to an agent. [`examples/slug`](examples/slug) is one to
copy.

### The look

Under **Look** in the settings you change how Kitbelt looks. Each choice shows at once, and **Reset the
look** brings everything back.

- Light, dark, or the same as Windows.
- The colors of Windows or **Terracotta**, a warm theme with square corners, in light and dark.
- An accent color from the list, or your own, such as `#d9634a`. Kitbelt makes it lighter or darker where it
  would be hard to read.
- Round or square corners, and normal or compact spacing.
- Any font that is installed, and another one for inputs and results.

Kitbelt doesn't change the colors of a high contrast theme of Windows.

### The settings file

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

Leave `shortcut` empty to turn it off. The groups are `text`, `screen`, `projects`, `agents`,
`web`, `everyday`, `system` and `mine`, for **My tools**. Whatever is empty under `look` is automatic.

What **Start project** starts is in `start.json`, in the same folder:

```json
{
  "C:/code/shop": ["code .", "npm run dev", "http://localhost:5173"]
}
```

## How it is built

C# and .NET 10, with WinUI 3 from the Windows App SDK for the interface. Two small libraries come with it:
[YamlDotNet](https://github.com/aaubry/YamlDotNet), which reads YAML, and [Tomlyn](https://github.com/xoofx/Tomlyn), which
reads TOML.

```mermaid
flowchart LR
    App["<b>Kitbelt.App</b><br>window, pages, search panel,<br>tray icon, screen overlay"]
    Cli["<b>Kitbelt.Cli</b><br>the kitbelt command"]
    Tools["<b>Kitbelt.Tools</b><br>one folder for each tool"]
    Core["<b>Kitbelt.Core</b><br>catalog, search, settings,<br>shortcuts, look"]
    Tests["<b>tests</b>"]
    App --> Tools --> Core
    Cli --> Tools
    Tests -.-> Cli
    Tests -.-> Tools
    Tests -.-> Core
```

Only the app knows about windows. A tool is described once, in
[`ToolList.cs`](src/Kitbelt.Tools/ToolList.cs), and the menu, the pages, search and the command all read it from there.
It is one of four kinds, and its page comes with it:

| Kind | What the tool is | For example |
|---|---|---|
| Text | a function that gets a text and returns one | JSON |
| List | a function that returns rows | Ports and processes |
| Screen | a function that says what is at a pixel, at two, in an area, or in a part of an app | Color picker |
| Background | how to start, and when to stop | Keep awake |

The tests cover the core, the tools and the command. They also check the limits that keep the app simple: a short menu,
short sections, and a search that puts the right tool first.

### Build it yourself

You need Windows 10 (version 2004) or later, [Git](https://git-scm.com/downloads/win) and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Visual Studio and Developer Mode
aren't needed.

```powershell
git clone https://github.com/KhaledSaeed18/kitbelt
```

```powershell
dotnet run -c Release --project kitbelt/src/Kitbelt.App
```

The first start takes longer than the next ones. To update, quit Kitbelt, run `git pull` in the folder, and start it
again. If you use [the command](#in-a-terminal), install it again too.

### Work on it

```powershell
dotnet test -c Release
```

These options help to try a change without touching your own settings:

| Option | What it does |
|---|---|
| `--settings <folder>` | uses another settings folder, and runs next to your own Kitbelt |
| `--theme light` or `--theme dark` | shows that mode, whatever the settings say |
| `--tools <file.json>` | uses another tool list |
| `--hidden` | starts without the window |

```powershell
dotnet run -c Release --project src/Kitbelt.App -- --settings $env:TEMP\kitbelt-try --theme light
```

A running Kitbelt locks its own files, so quit it before you build again.

## Take part

Something is missing or doesn't work? [Open an issue](https://github.com/KhaledSaeed18/kitbelt/issues/new/choose).
[CONTRIBUTING.md](CONTRIBUTING.md) says how to build Kitbelt, how to add a tool, and what a change needs.
Report security problems [in private](SECURITY.md). [ACCESSIBILITY.md](ACCESSIBILITY.md) says how Kitbelt works
without a mouse or with a screen reader, and what is still missing.

## License

MIT. See [LICENSE](LICENSE). The licenses of the libraries in it are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
