# Accessibility

Kitbelt should work for everyone who develops on Windows, also with a keyboard alone, with a screen reader, with
larger text or with other colors. This page says what it does for that, where it falls short, and how to
report a barrier. A barrier is a bug.

## What Kitbelt does

- **Keyboard.** Search opens with a shortcut, and every tool opens from there without a mouse. Moving pinned
  tools, choosing a shortcut and ending a process work with keys too. The tools for the
  screen move by one pixel with the arrow keys, and Enter does the same as a click. The places of
  guides and of a design can be typed.
- **Screen readers.** It uses the standard controls of Windows. Buttons, boxes and headings have names, search
  says which tool is selected, and results and mistakes are marked to be read out when they change.
- **In a terminal.** The text tools and the lists also work as a command, `kitbelt`. It writes plain text without
  colors, one line for each row, and never waits for a key.
- **Text before color.** What is wrong, what matches and what differs is always said in words or signs too.
- **Contrast.** Text in the Terracotta colors has a contrast of at least 4.5 to 1, light and dark. An accent
  color of your own is made lighter or darker until it has that too.
- **Your own look.** Light or dark, the accent, the fonts, and one of its own for inputs and results.
- **High contrast.** With a high contrast theme of Windows, Kitbelt leaves the colors to the theme, also when you
  chose colors of your own.

## Known limitations

- Kitbelt hasn't been tested from start to end with a screen reader such as Narrator or NVDA.
- The `kitbelt` command hasn't been tested with a screen reader either.
- High contrast was tested with one dark theme of Windows, not with the light one.
- The tools for the screen show a picture of the screen, which a screen reader can't describe.
- A screenshot can be taken, copied and saved with the keyboard, but arrows, numbers and hidden parts need a pointer.
- The rulers and guides on the screen always have the same colors, also with a high contrast theme.
- The size of the text can't be set in Kitbelt itself, only in Windows.
- The interface is only in English.

## Report a barrier

Open an [accessibility issue](https://github.com/KhaledSaeed18/kitbelt/issues/new?template=accessibility.yml). Say
what you wanted to do, what you use, such as a screen reader or only the keyboard, and what got in the way.
Share only what you like to.
