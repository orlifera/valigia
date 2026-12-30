using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Kit;
using Valigia.Core;

namespace Valigia;

/// An invented PC, for pictures. VALIGIA_SHOW picks the screen: pack, unpack, empty, nowinget, results, web or look.
static class Sample
{
    static readonly string[] Terminal = ["AppData/Local/Packages/Microsoft.WindowsTerminal_8wekyb3d8bbwe/LocalState/settings.json"];
    public static UIElement Look()
    {
        var g = Preview.Content(new Item("", "profile.ps1", @"Documents\PowerShell"), Diff.Of("Import-Module posh-git\nSet-Alias ll Get-ChildItem\n$env:EDITOR = 'notepad'\n"u8.ToArray(), "Import-Module posh-git\nSet-Alias ll Get-ChildItem\n$env:EDITOR = 'code --wait'\nfunction gs { git status --short }\n"u8.ToArray())); g.Height = 420; return g;
    }
    public static void Fill(Engine e, MainWindow w)
    {
        var show = Host.Env("SHOW") ?? "pack";
        const string advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", theme = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        var m = new Manifest
        {
            Winget = show != "nowinget", Programs = show == "nowinget" ? [] : ["7zip.7zip", "Git.Git", "Microsoft.PowerShell", "Microsoft.VisualStudioCode", "Notepad++.Notepad++", "OpenJS.NodeJS.LTS"], Extensions = ["dbaeumer.vscode-eslint", "esbenp.prettier-vscode", "ms-vscode.powershell"],
            ByHand = [new("Harbour Radio", "Microsoft Store", "0000Example.HarbourRadio_abcdefghjkmnp"), new("Tide Tables")],
            Settings = [new(theme, "AppsUseLightTheme", 0), new(theme, "SystemUsesLightTheme", 0), new(advanced, "HideFileExt", 0), new(advanced, "TaskbarAl", 0)],
        };
        List<Candidate> files = [new("Documents/PowerShell/profile.ps1", Group.Shell, 812, []), new("Documents/PowerShell/Microsoft.PowerShell_profile.ps1", Group.Shell, 2210, [new(14, "a password or key")]), new(".config/starship.toml", Group.Shell, 640, []),
            new(".gitconfig", Group.Git, 410, []), new(".ssh/config", Group.Ssh, 220, []), new(Terminal[0], Group.Terminal, 3900, []), new("AppData/Roaming/Code/User/settings.json", Group.Editor, 1800, []), new("AppData/Roaming/Code/User/keybindings.json", Group.Editor, 300, [])];
        if (show is "pack" or "nowinget") { w.OpenSections(Lists.Programs, Group.Shell.Title(), show == "pack" ? Group.Ssh.Title() : ""); e.Show(m, files); return; }
        w.Unpacking = true; if (show == "empty") return;
        var changes = new Queue<Change>([Change.Different, Change.New, Change.Same, Change.Different, Change.New, Change.New, Change.Same, Change.New]);
        w.OpenSections(show == "results" ? [Lists.Programs, Lists.ByHand] : [Group.Shell.Title(), Lists.Windows]);
        var here = new Manifest { Programs = show == "results" ? ["7zip.7zip", "Git.Git", "Microsoft.PowerShell", "Microsoft.VisualStudioCode", "Notepad++.Notepad++"] : ["7zip.7zip"], Extensions = m.Extensions };
        if (show == "results") e.Pretend("program:OpenJS.NodeJS.LTS", "The download was not what winget expected", "Installed 4 programs. 1 failed: OpenJS.NodeJS.LTS. The list says why.");
        e.Receive(m, [.. files.Select(f => new Arrival(f.Path, f.Group, changes.Dequeue()))], here, "", show == "web");
    }
}
