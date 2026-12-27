# Contributing to Kitbelt

Thanks for helping. Kitbelt is in early development and changes every few days, so small and careful
changes are the most useful.

By taking part you agree to the [Code of Conduct](CODE_OF_CONDUCT.md).

## What to do for what

| You want to | Do this |
|---|---|
| Report something that doesn't work | open a [bug report](https://github.com/KhaledSaeed18/kitbelt/issues/new?template=bug_report.yml) |
| Suggest a tool, or a change to one | open an [idea](https://github.com/KhaledSaeed18/kitbelt/issues/new?template=idea.yml) before you write code |
| Report something you can't use the way you work | open an [accessibility issue](https://github.com/KhaledSaeed18/kitbelt/issues/new?template=accessibility.yml), and see [ACCESSIBILITY.md](ACCESSIBILITY.md) |
| Report a security problem | don't open an issue, follow [SECURITY.md](SECURITY.md) |
| Fix a mistake in the text or a small bug | open a pull request |

For anything larger, open an issue first. It would be a pity to turn down something you spent a weekend on.

## Set it up

You need Windows 10 (version 2004) or later and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Visual Studio and Developer Mode aren't
needed.

```powershell
dotnet build -c Release
```

```powershell
dotnet test -c Release
```

To try your change without touching your own settings, give the app another settings folder:

```powershell
dotnet run -c Release --project src/Kitbelt.App -- --settings $env:TEMP\kitbelt-try
```

To try the command without installing it:

```powershell
dotnet run -c Release --project src/Kitbelt.Cli -- json package.json
```

A running Kitbelt locks its own files, so quit it before you build. The other options are in the README under
[Work on it](README.md#work-on-it).

## Where things are

| Folder | What is in it |
|---|---|
| `src/Kitbelt.Core` | the catalog behind the menu, search, settings, shortcuts and the look, without any interface code |
| `src/Kitbelt.Tools` | the tools, one folder for each |
| `src/Kitbelt.Cli` | the `kitbelt` command, made from the same tools |
| `src/Kitbelt.App` | the windows, the pages, the tray icon and what talks to Windows |
| `tests` | tests for the core, the tools and the command |
| `examples` | a tool made from a script, to copy. A test runs it |
| `design` | scripts that draw the icon and the pictures of the README and the installer |
| `installer` | the installer, its pictures, and the scripts that make and test a release |

## What Kitbelt holds on to

- **Simple first.** Easy to use and easy to find comes before any feature. The tests in
  `SimplicityTests.cs` keep the menu and the sections short, and make sure that search finds the right tool.
- **Tools of the same kind look and work the same.** A new tool uses one of the pages that exist.
- **One page shows many tools, one after the other.** Nothing of one tool may show up at the next: no text,
  no result and no undo.
- **What someone pastes stays theirs.** It is never saved, never logged and never sent anywhere. Only a tool that is
  for the web goes online, and only when someone presses **Run** or the like.
- **Settings are never lost.** A settings file with a mistake in it is explained, and not overwritten.
- **Nothing runs forever.** A tool copes with very large texts and with ones made to be slow.
- **Mistakes are explained in plain words**, and say what to do.
- **No new libraries without talking about it first.** Each one makes the app bigger and has to be kept up to
  date.

## Add a tool

For a tool of your own you don't need any of this. [OWN-TOOLS.md](OWN-TOOLS.md) says how a script becomes one. This is for
tools that come with Kitbelt.

1. Make a folder in `src/Kitbelt.Tools`, and describe the tool there: its name, its group, other words
   people search for, its options, and the function that does the work. `Url/UrlTool.cs` is a short example.
2. Add it to `ToolList.cs`. The menu, its page and search then show it by themselves, and so does the `kitbelt`
   command. If its id is long, give it a short `Command` to type.
3. If it clearly recognizes a text, set `Fits`, so that pasting the text into search suggests it.
4. If the answer can be no, such as when nothing is found, set `IsNo`, so scripts get exit code 1. Messages have to
   make sense in a terminal too, so they don't mention boxes or buttons.
5. Test the function: normal texts, empty ones, broken ones, and very large ones.
6. Describe it in the README, and add a line under **Unreleased** in `CHANGELOG.md`.

## Style

- The code says what it does, and comments only say why. Warnings are errors, so the build shows them.
- Texts in the app and in the documentation are in US spelling and sentence case, in short and plain sentences.
- Commits follow [Conventional Commits](https://www.conventionalcommits.org), such as
  `feat(search): find a tool by its old name`. Each one is a single step that builds by itself.

## Make a release

Only the maintainer can do this. A tag does the rest: GitHub tests Kitbelt, makes the installer and the zip, updates the
version that is out with them, and publishes them with what the changelog says.

1. Set the version in `Directory.Build.props`. A name such as `0.5.0-beta.1` becomes a pre-release.
2. Read **Unreleased** in `CHANGELOG.md` as somebody who uses Kitbelt, and make it clear. Then change
   **Unreleased** to the version and the day, such as `## 0.5.0 (2027-01-31)`.
3. Commit both, push, and wait until the build has passed.
4. Push the tag, such as `git tag v0.5.0` and `git push origin v0.5.0`.

To make the same files on your PC, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) and run this. They are in
`artifacts/release` then.

```powershell
powershell -ExecutionPolicy Bypass -File installer/build.ps1
```

## Pull requests

Keep one to a single change. Say what it does and why, and how you tried it. For anything that is on screen, add
a picture in light and in dark. The build and the tests run by themselves, and both have to pass.

What you contribute is under the [MIT license](LICENSE) of the project.
