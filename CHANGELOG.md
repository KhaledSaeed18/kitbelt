# Changelog

What changes for the people who use Kitbelt, newest first. It follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the numbers follow [Semantic Versioning](https://semver.org).

## 0.5.0 (2026-12-27)

21 new tools, most of them in two new groups: System, and Web and mobile. Kitbelt now has 77, and 53 also work in a terminal.

### New tools

**System**

- **Environment variables** edits those of you and of the PC, and marks the folders in the PATH that are missing.
- **Hosts file** adds entries and switches them on and off.
- **Disk space** shows what caches and old dependencies take, and deletes what comes back by itself.
- **Tool versions** shows which Node, Python, .NET and others are installed, and which one runs.
- **File locks** shows which program holds a file or folder that you can't delete.
- **Startup programs** shows what starts with Windows, with an off switch.

**Web and mobile**

- **Requests** sends HTTP requests, also from a cURL command or an `.http` file.
- **Webhook catcher** shows what a service sends to your PC.
- **Local HTTPS** gives your servers names such as `https://shop.test`.
- **Host check** shows the DNS records, the certificate and the answer time of a host.
- **HTTP status codes** says what each one means.
- **Android devices**, **Device logs** and **Deep links** work with a phone or an emulator, through the `adb` you have.

**In the other groups**

- **JSON to code**, **cURL to code**, **Docker run to Compose** and **File permissions** write what you would look up.
- **Run recorder** shows what a command started, where the time went and what it left running.
- **After a session** shows what an agent ran and left running.
- **Emoji and symbols** finds one by its name.

### Changed

- JSON and YAML knows TOML too, and is now called **JSON, YAML and TOML**.
- **Text from screen** also reads QR codes.
- The window opens where you left it, with the same size. A folder opens on the screen where Kitbelt is.
- **Requests** and **Host check** are the first tools that go online, only when you press **Run**. **Webhook catcher** does it
  only when you send a request on. Kitbelt itself still never goes online.
- For a change to the whole PC, such as an entry in the hosts file, Windows now asks for an administrator. Kitbelt itself still
  runs without.

### Fixed

- In a list, a long name no longer pushes away the word next to it, such as "still running".

### Known limitations

- The downloads still aren't signed, so Windows warns about them. The [README](README.md#the-warning-of-windows) says what to do.
- The tools for Android were tried with a stand-in for `adb`, and not yet with a real phone.
- The names of **Local HTTPS** work while Kitbelt runs, and Firefox may need the setting that uses the certificates of Windows.
- The `kitbelt` command for the terminal still has to be [built from the source](README.md#in-a-terminal).

## 0.4.0 (2026-12-27)

The first version to download. Until now, Kitbelt had to be built from its source.

### Highlights

- **One shortcut for everything.** Press <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>K</kbd> in any app, type a few letters, and you are
  in the tool. Paste a text, and Kitbelt suggests the tools that fit. The same search finds your apps, projects, links and files.
- **Private.** No account, no telemetry and no network. What you paste stays on your PC.
- **Your own tools.** A script in any language becomes a tool with a small file.
- **Your own look.** Colors, fonts, spacing, names, places and shortcuts, all in one file that you can copy.
- **An installer and a zip.** Both bring everything they need, and neither asks for an administrator.

### Tools

There are 56 of them, and 39 also work in a terminal.

| Group | Some of what is in it |
|---|---|
| Text and data | JSON, XML, SQL, YAML, CSV, dates, colors, JWT, Base64, hashes, regex, cron, Markdown, QR codes |
| Projects and processes | what holds a port, work that isn't pushed yet, and starting a whole project at once |
| AI agents | sessions, tokens, settings and skills of Claude Code, Codex and OpenCode, and your prompts |
| Screen and interfaces | color picker, rulers, inspector, screenshots, text from the screen, app icons |
| Everyday | clipboard history, notes, links, snippets, calculator, window layouts, break reminders, bulk rename |

**Snippets** turns a short name into a long text in any app. It has to see your keys for that, so it is off until you turn it
on, and it keeps nothing of what you type.

The [README](README.md#tools) lists every tool and what it can do.

### Known limitations

- The downloads aren't signed yet, so Windows warns about them. The
  [README](README.md#the-warning-of-windows) says what to do.
- Kitbelt doesn't tell you about new versions, because it never goes online.
- The `kitbelt` command for the terminal isn't in the download yet. It has to be
  [built from the source](README.md#in-a-terminal).
- Kitbelt hasn't been tested from start to end with a screen reader. [ACCESSIBILITY.md](ACCESSIBILITY.md) says what works.
