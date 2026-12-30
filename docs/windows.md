# Valigia for Windows

The Windows version, in beta. It needs Windows 11. It moves from one PC to another: a suitcase from a Mac is recognised, and can't be unpacked here.

**What has been tested:** GitHub's Windows machine (Windows Server 2025, one display at 100%) builds it on every change. There it packs an invented home folder, and the test looks for the planted keys in the suitcase and finds none. Then it unpacks into another folder and checks the files, the copies of what was replaced and the values in the registry, and undoes it all. It also installs one small program with the real winget, and sees another one fail.

**What hasn't:** nobody has used it on a real PC, or moved from one PC to a second one. Scaling above 100%, several displays, Documents in OneDrive on a real PC, installers that ask for permission, apps from the Microsoft Store, and the Arm build are untested. So are the dialogs for adding a file and for choosing where a suitcase goes. VS Code was replaced by a stand-in that writes down what it is asked. The settings were checked in the registry, not by looking at whether Windows 11 follows each of them.

## Install

1. Download [x64 or Arm64](https://github.com/orlifera/valigia/releases), from the newest release named *Valigia for Windows*, and unzip it where you want to keep it.
2. Open `Valigia.exe`. It isn't signed, so Windows may warn: **More info**, then **Run anyway**.

To remove it, delete its folder and `%APPDATA%\Valigia`. The copies of files it replaced are in there too, in `Backups`.

## What comes along

- **Programs that winget knows,** by name. winget is part of Windows 11. Without it, Valigia says so and packs the rest.
- **VS Code extensions,** by name
- **Settings files** from [a list](../windows/src/Core/Rules.cs): PowerShell, Git, Git Bash, Windows Terminal, VS Code, Cursor, Zed, Neovim, Claude Code and others
- **Windows settings:** 25 named values, such as dark mode, file extensions, the taskbar and the keyboard. Never a whole branch of the registry.
- **A reminder** of the programs that winget doesn't know, and of those from Scoop and the Microsoft Store
- **Wallpapers** in `Pictures\Wallpapers`, the settings of my other apps, and *your own additions*

## What stays home

The rules are those of the Mac app, and stricter in places. Keys, `.env` files, histories, the logins of tools, the password stores of Windows and the Startup folder never travel, in either direction, not even when you add them by hand. A file with a line that looks like a password is held back, also in the ways PowerShell writes them. Files are checked again at the moment of packing. If you tick such a file anyway, that goes for its content of that moment. When it changes, it is held back again.

One thing is looser than on the Mac: `.ssh\config`, that one file, can travel. It is never ticked by itself, neither when you pack nor when you unpack. Nothing else in `.ssh` can.

## How it differs from the Mac app

| Mac | Windows |
|---|---|
| Homebrew, in a Terminal window | winget, one program at a time inside Valigia, after a question. What fails is listed with the reason. It accepts the licences of the programs for you, and says so first |
| `Brewfile` | `winget.json`, which `winget import` can read without Valigia |
| `valigia.json` | `valigia-windows.json`, so that neither app takes the other's suitcase for its own |
| Fonts | Left out: on Windows a font also has to be registered, and one in use can't be replaced |
| Ticking a section ticks all of it | It leaves out what was held back when you pack, and what can run commands when you unpack. Those take a tick of their own |
| What is new or different is ticked when you unpack | Only settings, programs and files that are plain data. *Look* shows the content of a file, or the difference |

As on the Mac, documents, projects, licences and passwords are not included.

A suitcase made elsewhere is not trusted: files have to match their checksum and stay in your user folder, and only plain names reach winget. Files that can run commands, such as a PowerShell profile or a Git configuration, wait for your tick, and so do files off the list.

If Windows has marked the suitcase as coming from the internet, Valigia says so and ticks no programs. It puts the same mark on the files that can run commands. PowerShell may then refuse to run such a profile until you choose *Unblock* in its properties.

## In scripts

    & .\Valigia.exe pack C:\somewhere\suitcase | Out-Host
    & .\Valigia.exe show C:\somewhere\suitcase | Out-Host

## Privacy

No account, and Valigia itself never uses the network. winget does: when Valigia asks it which programs it knows, and when you install. Settings, copies and `log.txt` are in `%APPDATA%\Valigia`.

## Build it

Needs the .NET 10 SDK, on Windows, macOS or Linux.

    dotnet test windows/tests/Core.Tests
    scripts/build-windows.sh            # or: scripts/build-windows.sh win-arm64

`windows/src/Core` has the logic, `windows/src/App` the app, and `windows/src/Kit` what it shares with my other apps for Windows. `windows/tests/live/live.ps1` is the test on a real desktop. A tag like `windows-v0.1.0` makes a pre-release.

Set `VALIGIA_DATA=C:\some\folder` to unpack into that folder and leave your PC alone, and `VALIGIA_HOME` to use another home folder.
