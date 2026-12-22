# Make your own tool

Any script or command can be a tool in Kitbelt. It gets a page, a place in search, a shortcut and a terminal command,
like the built-in ones. You don't build Kitbelt again, and you don't restart it.

This page is short on purpose. If you want an agent such as Claude Code or Codex to make a tool for you, hand it this
page and say what the tool should do.

## The files

A tool is a folder in `%APPDATA%\Kitbelt\tools`, with a `tool.json` and whatever it needs next to it:

```text
%APPDATA%\Kitbelt\tools\
  slug\
    tool.json
    slug.ps1
```

The smallest `tool.json` has a name and a command:

```json
{
  "name": "Make a slug",
  "run": "slug.ps1"
}
```

**New tool** under **Settings** makes such a folder and opens it. [`examples/slug`](examples/slug) is a complete one:
copy it into `tools` to try it.

## What can be in tool.json

| Key | What it is | Without it |
|---|---|---|
| `name` | what the tool is called, up to 40 letters | it is needed |
| `run` | the command, as you would type it in a terminal in the folder of the tool | it is needed |
| `description` | what it does, in one short line | "Runs" and the command |
| `hint` | what to put into the input, shown while it is empty | a general one |
| `words` | a list of other words to find it by | none |
| `options` | a list of choices, each with a `name` and its `choices`; the first one is the default | none |
| `live` | `true` runs it while you type | it waits for **Run** |
| `icon` | a code from [Segoe Fluent Icons](https://learn.microsoft.com/en-us/windows/apps/design/style/segoe-fluent-icons-font), such as `E8A5` | a terminal |

The name of the folder is the command in a terminal: the tool in `slug` is `kitbelt slug`. It has to be one that no
other tool has. The shortcut, the group and the place on the home page are yours to choose, with a right-click on
the tool.

If `run` starts with a script, it gets its program: `.js` runs with `node`, `.py` with `python` and `.ps1` with
Windows PowerShell. For anything else, write the whole command, such as `pwsh -File slug.ps1` or
`npx prettier --parser css`.

## What the script gets and gives

- **The text** of the input comes on the standard input, in UTF-8. It is never a part of the command, so a text can't
  run anything. The input can be empty.
- **An option** comes as an environment variable. "Word separator" is `KITBELT_WORD_SEPARATOR`.
- **The result** is what the script writes to the standard output, in UTF-8.
- **Exit code 0** means that it worked. With any other one, what is on the error output is shown as the mistake. If
  only the normal output has something, that is shown, and the command ends with code 1.

The script runs in its own folder, without a window, and with your normal rights. It can't ask anything while it runs.
More than 10 MB of output stops it, and so do 10 seconds in the app when it is `live`.

## Before you make it live

A live tool runs again after every pause in typing, and when you come back to its page with a text in it. That is right
for a script that only turns one text into another. One that saves, sends or deletes something should wait for **Run**.

**Stop** ends the script and everything it started, and so does quitting Kitbelt. What a script leaves open after a
normal end stays open.

## Try it

1. Save the files. The tool is in search within a second. If `tool.json` has a mistake, Kitbelt names it above the page.
2. Try a normal text, an empty one, and one with quotes, `&` and letters such as é.
3. The same in a terminal, if you have [the command](README.md#in-a-terminal): `'Crème brûlée' | kitbelt slug`.

Run only scripts that you trust, also when an agent or someone else wrote them. Kitbelt doesn't check what they do.
