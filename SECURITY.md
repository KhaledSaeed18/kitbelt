# Security policy

Kitbelt handles what developers paste all day, such as tokens, keys and settings. A way to get at that, or to
make Kitbelt do something its user didn't ask for, is taken seriously.

## Supported versions

Only the [latest release](https://github.com/KhaledSaeed18/kitbelt/releases/latest) and the latest commit on `main` are
supported. Kitbelt never goes online by itself, so it can't tell you about a new version.

The downloads aren't signed yet, so Windows warns about them. GitHub builds them from the tagged commit and keeps a proof of
that. The README says [how to check yours](README.md#the-warning-of-windows).

## Report a vulnerability

**Please don't open a public issue for a security problem.**

Report it privately on GitHub:
[Report a vulnerability](https://github.com/KhaledSaeed18/kitbelt/security/advisories/new). Only the maintainer
can see it.

It helps to include:

- what an attacker needs, and what they gain
- the steps, or a small text or file that shows it
- the version or the commit you tested (`git log -1 --format=%h`), and your version of Windows

Never send real tokens, keys or passwords. Made-up ones show the problem just as well.

## What happens next

Kitbelt is maintained by one person, so these are goals and not promises:

- an answer within 7 days
- a plan, or the reason why it isn't one, within 14 days
- a fix as soon as it is ready, with a security advisory that names you, unless you don't want that

Please keep the problem private until it is fixed.

## What Kitbelt does on a PC

This is what it is meant to do. Anything beyond it is worth a report.

- It runs with the rights of the user. Only a change to the whole PC needs more: an entry in the hosts file, a variable
  of the PC, and a startup program of all users. Then Kitbelt starts itself once more for that one change, after a
  click, and Windows asks the user. That second Kitbelt can do these three things and nothing else, checks that what it
  changes is still what the user saw, and ends right after.
- It goes online only for these tools, and only to the address the user gave. **Requests** and **Host check** do it
  after **Run** or Ctrl+Enter, or as a command. **Webhook catcher** does it after **Send it on**. Kitbelt itself never
  asks for updates and sends nothing about its use. If you paste the path of a file on another PC, Windows fetches the
  file.
- What is typed or pasted into a tool is never written to disk, except for the places of guides and of a design, and
  what you save in **Prompts**, **Notes** and **Snippets**. Those are normal text files in `prompts`, `notes` and
  `snippets`, in the folder with the settings, and they aren't encrypted. Deleting one moves it to the Recycle Bin.
  Where Windows has none, it is only deleted after you confirm it.
- **Search** reads the names of the files and folders in the user's folder, in projects and on other built-in drives, a
  moment after the start and when it opens. It never opens a file for that, and the names stay in memory. It also reads
  the names of the apps in the start menu. A file opens only after Enter or a click, and a script or a program is shown
  in its folder instead. Settings has a switch that turns all of this off.
- What you save in **Links** is in `links.json`, in the folder with the settings. It isn't encrypted. Opening a link
  opens it in the browser or the app that Windows uses for it.
- For **Git overview** it starts the installed Git to ask about the repositories in the user's folder and close to the top of
  the drives, while the page is open. Git gets told to stay offline, to write nothing, and to start none of the programs that
  the settings of a repository name. It doesn't look inside submodules, because those have settings of their own.
- **Start project** starts what the user wrote down for a project, after a click on **Start**. That is in `start.json`,
  in the folder with the settings, and never in the project. For a project without an entry it suggests a line from the
  names in the project's `package.json` and the like, and runs nothing of it before the user saved it. The commands run
  in a terminal with the rights of the user.
- For **Sessions** it reads what Claude Code, Codex and OpenCode keep about their sessions in the user's folder: names,
  folders, times and states. When a Codex session has no name, it shows the start of its first message. It never opens
  their keys or sign-ins, and changes nothing there. While alerts are on, it looks every 3 seconds, and the messages
  of Windows show the name and the folder of a session.
- For **Usage** it reads the logs of the same agents, and takes only times, folders, ids and numbers of tokens from them.
- For **After a session** it reads the commands that Claude Code and Codex note in their logs, with their times and
  whether they failed. It shows them as they were written, so a secret in a command shows up too. It never runs one
  again, and keeps them only in memory.
- For **Agent files** it reads the settings, instructions and skills of the same agents in the user's folder, in projects
  and in the folders above them. Settings can hold keys. Of an MCP server or a hook it shows only the name, the program
  it starts or the host it is at, and when a hook runs. It never shows or remembers arguments, environment variables,
  headers or full addresses, starts nothing that is written there, and changes none of these files.
- For **Clipboard history** it reads the history that Windows keeps, while the page is open. It stays in memory, and Kitbelt
  has no history of its own. **Paste** puts one entry back on the clipboard, goes to the window that was in front before
  and presses Ctrl+V there. Except for **Snippets**, Kitbelt never types anything else into another app.
- **Snippets** is off until the user turns it on. While it is on, Windows shows Kitbelt every key that is pressed in
  apps with the same rights. It looks only for `;` and the name of a snippet, and holds letters after a `;` in memory
  for as long as they can still become one. Nothing about keys is written to disk or kept in any other way. When a
  snippet is complete, it asks the app whether the box is for a password, and does nothing if it is. Otherwise it
  deletes the name, puts the text on the clipboard, presses Ctrl+V, and puts back what was on the clipboard. Keys that
  are pressed in that moment wait in memory, and go to the app right after. The texts are files in `snippets`, in the
  folder with the settings, and aren't encrypted.
- **Break reminders** asks Windows how long ago the last key or movement of the mouse was, and whether something fills the
  screen, only while it is on. Windows doesn't say which key or which app, and nothing about it is kept.
- **Window layouts** reads the titles, the places and the program names of the open windows, while its page is open. It
  moves a window or keeps it in front only after a click. **Save layout** writes titles, places and program names to
  `windows.json`, in the folder with the settings.
- **Bulk rename** gives files new names, only after a click on **Rename**, and only inside the folder they are in. It never
  replaces another file and never opens one.
- **Environment variables** reads the variables of the user and of the PC, and changes one only after a click. A value
  whose name sounds like a secret isn't shown, also not by the command. **Copy** and **Edit** show it to you.
- **Hosts file** changes only the line you chose, and only to an address with names.
- **Disk space** reads names and sizes, and never opens a file. **Delete** asks first, and is only there for caches it
  knows and for folders that a project makes again. It deletes nothing that a program uses or that Git keeps, and of a
  link only the link. What it deletes is gone, and not in the Recycle Bin.
- **Tool versions** starts the programs it knows from the folders of the PATH, only to ask for their version, while its
  page is open or for the command.
- **File locks** asks Windows which programs have a file open. It reads the names of open files, and never what is in them.
- **Startup programs** changes only the switches that Task Manager uses too.
- **Requests** sends exactly what is written, and adds only what HTTP needs, a type for JSON and `User-Agent: Kitbelt`.
  It keeps no cookies, and checks certificates unless the user chose otherwise. The answer is shown as text, and nothing
  in it runs.
- **Host check** asks the DNS servers of Windows, and connects to the host once for its certificate and once for its
  answer.
- **Webhook catcher** listens only while it is on, and only on this PC. What it caught stays in memory, also keys in the
  headers.
- **Local HTTPS** listens on port 443, only on this PC and only while a name is on, and hands the connection to the port
  that the user chose. For each name it makes one certificate, which can't sign others, and adds it to the trusted ones
  of the user after Windows has asked. Its key stays with Windows. The names are in `https.json`, in the folder with the
  settings, and only names that end with `.test` or `.localhost` count. A `.test` name also gets an entry in the hosts
  file, after Windows has asked. **Delete** takes all of it back.
- **Android devices**, **Device logs** and **Deep links** start the installed adb while their page is open, and adb goes
  on running by itself. They change something on a device only after a click. Screenshots and recordings are saved to
  Pictures and Videos. Logs and links stay in memory.
- **Run recorder** runs the command that the user typed, in a window and with the rights of the user. It keeps the
  names, command lines and times of the programs that it started, only in memory.
- The tools for the screen take a picture of it when they start. It stays in memory until they close, and is never saved or
  sent.
- Loupe reads the pixels around the pointer while it is on, and keeps none of them.
- Rulers and guides puts windows of its own on top of others and reads nothing from the screen. It keeps the places of the
  guides in `memory.json`, in the folder with the settings.
- Design overlay reads only the image you open, paste or drop, with the image reader of Windows. The image stays in memory
  until Kitbelt quits. Only its place is written, next to those of the guides.
- Convert and resize images and App icons read an image in the same way, and forget it when you leave their page. They write
  files only when you save, and App icons always into a new folder. No new file takes over what the old
  one says about the place, the camera or the time.
- Inspector asks the open windows for the places, roles, names and ids of their parts, the way a screen reader does. It never
  asks for what is typed into a box, and leaves out text that the app or browser says is being edited. It keeps only the
  part you click, until Kitbelt quits.
- Screenshot keeps the part you take in memory until the next one or until Kitbelt quits, and copies it to the clipboard. It
  makes a file only when you save one. What you hide is gone from everything you copy or save after that.
- Text from screen looks for a QR code in the part you mark. Without one, it gives the part to the text recognition of
  Windows. Both work on your PC and offline, and a link in a code is only copied, never opened.
- It writes its settings, the list of the tools last used, whether Break reminders is on, and the places of its window,
  of guides and of a design to `%APPDATA%\Kitbelt`, or to the folder it is started with. **New tool** makes a folder in `tools` there.
- It runs the scripts of the user, and only those that a `tool.json` in that `tools` folder names. They run with the rights
  of the user, and can do whatever the user can, also go online. A script runs after a click on **Run**, Ctrl+Enter, or as
  `kitbelt <name>`. One with `"live": true` in its file runs while its page is open and has a text. The text goes to the
  standard input of the script, and never into the command.
- It writes to the registry only for **Start with Windows**, **Environment variables** and **Startup programs**, in the
  user's own part of it, or as said above after Windows has asked. The installer also adds Kitbelt to the installed apps
  of Windows there. It installs for one user, never asks for an administrator, and goes online only when you choose to
  see what changed. It closes a running Kitbelt after asking. Removing Kitbelt takes both entries out again, and leaves
  the folder with the settings.
- From other apps it gets only the shortcuts it has registered with Windows. It looks at every key only while
  the box for a new shortcut has the focus, and while Snippets is on.
- It ends a process only after asking.
- The `kitbelt` command reads the files and the pipe it is given, what runs on the PC, for `kitbelt git` what Git says
  about the repositories, and for `kitbelt sessions`, `kitbelt after-session`, `kitbelt usage` and `kitbelt agent-files`
  the same files of the agents. `kitbelt start` shows what is in `start.json`, and starts nothing. `kitbelt prompts`, `kitbelt notes`,
  `kitbelt links` and `kitbelt snippets` read the saved ones, and show their names and first words or addresses. Except
  for the scripts of the user, the command writes only to its output, doesn't touch the settings, and never ends a
  process.

## In scope

- A download of a release that isn't what GitHub built from the tagged commit.
- Pasted text that is saved without a click on Save, logged, sent, or shown to another app.
- A text or a file that runs code, or that makes Kitbelt open or end something without a click.
- A token, a signature or a hash shown as valid when it isn't, also by the exit code of the command.
- A text that makes Kitbelt hang, or fill the memory of the PC.
- A settings file that does more than change settings. Only a `tool.json` in `tools` and `start.json` may
  name a command.
- A text or an option that changes which command a script of the user runs, and a script that runs without being asked, or
  goes on after **Stop**.
- A script or a program that **Search** starts because its file was chosen in the list.
- A file that **Bulk rename** loses, replaces or moves to another folder.
- Anything that **Disk space** deletes although it isn't in the folder it asked about, a program uses it, or Git keeps it.
- A change to the whole PC that the user didn't choose, or that goes further than one entry, one variable or one switch.
- A repository that starts a program, or goes online, because **Git overview** looks at it.
- A project that gets a program started which the user didn't choose, by **Start project**.
- A request that is sent without **Run**, or to another address than the one that is written.
- **Webhook catcher** or **Local HTTPS** answering another PC, and a certificate that is good for more than its name.
- A page, an answer, a log or a device that makes Kitbelt do anything but show it.
- A key that **Snippets** writes down, holds without need, or sees while it is off.
- A snippet that ends up in a box for a password, although the app says that it is one.
- Something from the clipboard that is saved, or pasted into another window than the one from before.
- A name or a file of an agent's session that makes Kitbelt do anything but show it.
- A key, a password, an argument or a full address from the settings of an agent that shows up in **Agent files**.

## Out of scope

- Secrets that are typed as a part of a command. They stay in the history of the terminal, and other programs of
  the same user can see them. Give the command a file instead.
- What a script does that the user put into `tools`, or let somebody else put there.
- An attacker who already runs programs as the same user, or as an administrator.
- What another program does with a text after it was copied to the clipboard.
- Weak algorithms that Kitbelt shows on purpose, such as MD5 and SHA-1 in **Hashes**.
