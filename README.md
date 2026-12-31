<div align="center">

<img src="docs/images/icon.png" width="112" alt="">

# Valigia

[![Tests](https://raw.githubusercontent.com/orlifera/valigia/badges/tests.svg)](https://github.com/orlifera/valigia/actions/workflows/tests.yml) [![Core coverage](https://raw.githubusercontent.com/orlifera/valigia/badges/coverage.svg)](#tests) [![Version](https://raw.githubusercontent.com/orlifera/valigia/badges/version.svg)](https://github.com/orlifera/valigia/releases/latest)

**Pack your Mac's apps and settings into one folder, and unpack them on the next Mac.**

Native Swift, for macOS 26 and later on Apple silicon. There is a [version for Windows 11](docs/windows.md) too, in beta.

<img src="docs/images/pack.webp" width="720" alt="The Pack list: apps, programs, extensions and settings files, with one file held back because a line looks like a password">

</div>

*Valigia* is Italian for *suitcase*. What you get is a plain folder: a list, a `Brewfile` and copies of your files. You can read all of it, and a copy of Homebrew can use the `Brewfile` without Valigia.

## What comes along

- **Apps and programs** from Homebrew, and VS Code extensions, by name
- **Settings files** of your shell, Git, terminal, editors and Claude Code
- **macOS settings** for the Dock, Finder, keyboard and screenshots
- **Looks:** fonts, wallpapers in `~/Pictures/Wallpapers`, and the settings of Cornice, Tavolozza, Lanterna, Oblò, Persiana, Vetrata and Portineria
- **A reminder** of the apps that Homebrew didn't install
- **Your own additions,** with *Add a file…*

## What stays home

Only [files on a list](Sources/Core/Rules.swift) are offered, never whole folders. SSH keys, `.env` files, shell history and the logins of tools such as `gh` and `npm` never travel, not even when you add them by hand.

Valigia also reads each settings file for passwords and keys. A file with a suspicious line is held back, and you see which line. You can still tick it. Your tick counts for the file as it is now: if it changes, Valigia asks again. No such check finds everything, so keep the suitcase somewhere private.

## Unpacking

<img src="docs/images/unpack.webp" width="720" alt="The Unpack list: each file is marked as new, the same or replacing yours, and what can run commands is not ticked">

You see what is new, the same or different before anything changes. What gets replaced is saved first, and *Undo last* brings it back. Paths inside your files move to the new home folder.

A suitcase can come from someone else. So files that can run commands, such as `.zshrc` or `.gitconfig`, are never ticked for you, and neither are apps from outside Homebrew's own collection. *Look* shows what a file would change, line by line. Ticking a whole section leaves these out: each needs a tick of its own.

Homebrew does its part in a Terminal window, after showing you the list. On a Mac without Homebrew, get it from [brew.sh](https://brew.sh) first.

**Not tested yet:** a complete move to a second Mac. Packing was tested on a real Mac. Unpacking and undo were tested in a separate folder on the same one, with a stand-in for the macOS settings. Three steps have not been run for real: replacing files in your own home folder, changing macOS settings, and installing with Homebrew in Terminal. Not included: documents, projects, app data, licences and passwords.

## Install

    brew install xcodegen
    ./scripts/install.sh         # build, sign with your own certificate if you have one, install

For Windows, see [Valigia for Windows](docs/windows.md). It moves from one PC to another, not from a Mac.

## In scripts

    alias valigia=/Applications/Valigia.app/Contents/MacOS/Valigia
    valigia pack ~/Desktop/suitcase
    valigia show ~/Desktop/suitcase      # what would be new, the same or different here

## Privacy

No account, and Valigia itself never uses the network. Homebrew does, when you install with it. Backups and settings are in `~/Library/Application Support/Valigia`.

## Work on it

    ./scripts/test.sh
    xcodegen && open Valigia.xcodeproj

Set `VALIGIA_DATA=/some/folder` to unpack into that folder and leave your Mac alone, and `VALIGIA_HOME=/some/home` to pack another home folder.

`Sources/Core` holds the rules, the check for keys, packing, unpacking and undo, and is covered by `Tests`. To let another file travel, add it to `Rules.allowed`. The reasons behind it all are in [docs/design.md](docs/design.md).

Push a tag like `v1.0.0` and GitHub builds a release. `scripts/deploy-site.sh` then publishes `site/` with it. A build from `install.sh` contains the name on your certificate, so don't share it.

## Tests

GitHub runs the tests on every push. Core coverage is the share of lines in `Sources/Core`, the app's logic, that they run. Windows and calls to macOS are left out of that number. The run fails if it drops below 100%.

GitHub also draws the main screens with invented data and compares them, pixel by pixel, with the pictures in `Tests/Screens`. After a change you want, let GitHub draw the new ones, take them with `swift -O scripts/screens.swift accept`, look at them and commit them.

## License

[MIT](LICENSE).
