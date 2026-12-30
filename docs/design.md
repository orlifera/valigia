# Valigia: design

**Goal:** make a new Mac feel like the old one, without carrying secrets along by accident.

**Constraints:** macOS 26 or later, Swift only, no account, no upload, nothing replaced without a copy.

**Approaches considered:** a dotfiles repository with a script (public by accident, and it knows nothing about apps or macOS settings), copying whole settings folders (tools keep their logins next to their settings), a list of single files with a check for keys (chosen).

**Decisions**
- Files are allowed one by one. A second list refuses keys, logins, histories and programs that start by themselves, in both directions, and wins over everything else.
- The check for keys names the line and the kind, never the value.
- What can’t be read as text can’t be checked, so it is held back too.
- Names are compared the way the disk does it, and the real folder behind a link is checked before reading or writing. Otherwise `.ſsh` or a link could lead into `.ssh`.
- A suitcase is not trusted. Paths have to stay in the home folder, contents have to match their checksum, and files that can run commands, files off the list and apps from other people’s Homebrew collections are switched off until someone ticks them, one by one. *Look* shows the changes, and writes out characters that would hide something.
- A yes to a file with a suspicious line belongs to the content that was on show. It is kept as a seal, not as a plain checksum, and the file is checked again while packing.
- A Brewfile is code that Homebrew runs. So Valigia never runs the one in a suitcase, but writes a new one from names it has checked.
- Homebrew runs in Terminal and asks first, because it may need a password and people should see what it does.
- Only known macOS settings are read or written, each with a value of the right kind.
- A receipt is written before every change, so undo also works after a crash. Undo leaves alone what changed since.
- A link stays a link, and the file it leads to changes. So people who keep their settings in a repository can go on doing that.
- Timbro's settings stay home: they say which folders were stamped, and those are not on the other Mac.
