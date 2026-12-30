. "$PSScriptRoot/kit.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]; $T = [System.Windows.Automation.ControlType]; $Below = [System.Windows.Automation.TreeScope]::Descendants

# What is in the app's window, as a screen reader sees it.
function Window-Of($p) { $h = [Win]::Of($p.Id) | Where-Object { [Win]::Title($_) -eq 'Valigia' } | Select-Object -First 1; if ($h) { $A::FromHandle($h) } }
# Everything of one kind in the window. While the list is being redrawn, Windows can answer with an error: then it asks again.
function All-Of($w, $condition) { for ($i = 0; ; $i++) { try { return $w.FindAll($Below, $condition) } catch { if ($i -ge 9) { throw }; Start-Sleep -Milliseconds 300 } } }
function Find($p, $type, $name) { $w = Window-Of $p; if ($w) { All-Of $w ([System.Windows.Automation.PropertyCondition]::new($A::ControlTypeProperty, $type)) | Where-Object { $_.Current.Name -like $name } | Select-Object -First 1 } }
function Words($p) { $w = Window-Of $p; if ($w) { (All-Of $w ([System.Windows.Automation.PropertyCondition]::new($A::ControlTypeProperty, $T::Text)) | ForEach-Object { $_.Current.Name }) -join "`n" } }
# A real click where it can be seen, otherwise what a screen reader does.
function Press($p, $type, $name) {
  $script:hit = $null; Until 20 { $script:hit = Find $p $type $name; $script:hit -and $script:hit.Current.IsEnabled } | Out-Null; $e = $script:hit
  if (-not $e) { throw "There is no $name" }
  $w = (Window-Of $p).Current.BoundingRectangle; $r = $e.Current.BoundingRectangle; $y = $r.Y + $r.Height / 2
  if (-not $e.Current.IsOffscreen -and $y -gt $w.Y + 110 -and ($y -lt $w.Bottom - 80 -or ($r.Y -gt $w.Bottom - 65 -and $y -lt $w.Bottom - 8))) { [Win]::Click([int]($r.X + [math]::Min($r.Width / 2, 14)), [int]$y) }
  elseif ($type -eq $T::CheckBox) { $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() } else { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
  Start-Sleep -Milliseconds 700
}
function Ticked($p, $name) { "$((Find $p $T::CheckBox $name).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState)" }
function Put($file, $text, $encoding = [Text.UTF8Encoding]::new($false)) { New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null; [IO.File]::WriteAllText($file, $text, $encoding) }
function Get-Text($file) { if (Test-Path $file) { [IO.File]::ReadAllText($file) } }
# How often a text is in the files of a folder, as UTF-8 or as UTF-16.
function Hits($folder, $text) {
  $n = 0; foreach ($f in Get-ChildItem $folder -Recurse -File -Force) { $b = [Convert]::ToHexString([IO.File]::ReadAllBytes($f.FullName)); foreach ($e in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) { if ($b.Contains([Convert]::ToHexString($e.GetBytes($text)))) { $n++ } } }; return $n
}
$Explorer = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; $Theme = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; $Keyboard = 'HKCU:\Control Panel\Keyboard'
function Setting($key, $name) { $k = Get-Item $key; if ($k.GetValueNames() -contains $name) { "$($k.GetValue($name)) $($k.GetValueKind($name))" } else { 'none' } }

foreach ($look in 'light', 'dark') { foreach ($show in 'pack', 'unpack', 'results', 'empty', 'nowinget', 'web', 'look') { Snapshot "$show-$look" '{}' @{ VALIGIA_LOOK = $look; VALIGIA_SHOW = $show } } }

# Two invented people on two invented PCs. Fake keys are put together here, so that no tool takes this file for a leak.
$ann = 'C:\valigia-test\ann'; $bob = 'C:\valigia-test\bob'; $bags = 'C:\valigia-test\bags'; New-Item -ItemType Directory -Force $bags | Out-Null
$key = 'ghp_' + ('Q7' * 18); $pass = 'correct-horse' + '-battery'; $private = '-----BEGIN OPENSSH ' + 'PRIVATE KEY-----'
Put "$ann\Documents\PowerShell\profile.ps1" "Set-Location $ann\work`r`n# marker-lighthouse`r`n"
Put "$ann\Documents\WindowsPowerShell\profile.ps1" "`$env:MY_PASSWORD = '$pass'`r`n" ([Text.Encoding]::Unicode)
Put "$ann\.gitconfig" "[user]`n`tname = Ann Example`n"; Put "$ann\.vimrc" "set number`n"; Put "$ann\.bashrc" "alias ll='ls -l'`nexport GITHUB_TOKEN=$key`n"
Put "$ann\.ssh\config" "Host box`n  HostName box.example.com`n"; Put "$ann\.ssh\id_ed25519" "$private`n$key`n"; Put "$ann\.env" "API=$key"; Put "$ann\AppData\Roaming\GitHub CLI\hosts.yml" "oauth_token: $key"
Put "$ann\AppData\Roaming\Microsoft\Windows\PowerShell\PSReadLine\ConsoleHost_history.txt" "login $key"
Put "$ann\AppData\Roaming\Code\User\settings.json" "{ `"terminal.cwd`": `"$($ann.Replace('\', '\\'))\\work`" }"; Put "$ann\AppData\Roaming\Code\User\keybindings.json" '[]'
Put "$ann\.vscode\extensions\extensions.json" '[{"identifier":{"id":"example.lantern-theme"}}]'
Set-ItemProperty $Explorer HideFileExt 0 -Type DWord; Set-ItemProperty $Explorer TaskbarAl 0 -Type DWord; Set-ItemProperty $Theme AppsUseLightTheme 0 -Type DWord; Set-ItemProperty $Keyboard KeyboardSpeed '20' -Type String
$tide = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\TideTables'; New-Item $tide -Force | Out-Null; Set-ItemProperty $tide DisplayName 'Tide Tables'; Set-ItemProperty $tide UninstallString 'cmd /c exit'

# One tiny program, always the same version, through the real winget.
$winget = "$env:LOCALAPPDATA\Microsoft\WindowsApps\winget.exe"; $jq = "$env:LOCALAPPDATA\Microsoft\WinGet\Links\jq.exe"; $pin = '1.8.2'
& $winget install --id jqlang.jq --version $pin --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity | Out-Null
Check 'winget works on this machine, and jq is there to be packed' (Test-Path $jq)

$app = StartApp 'pack' '{}' @{ VALIGIA_LOOK = 'light'; VALIGIA_HOME = $ann; VALIGIA_REGISTRY = '1'; VALIGIA_PACK_TO = $bags }
Check 'the window opens' (Until 20 { Window-Of $app }); Start-Sleep 1; Picture 'looking' | Out-Null
Check 'it lists what is here' (Until 240 { $b = Find $app $T::Button 'Pack * *'; $b -and $b.Current.IsEnabled })
Front ([Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq 'Valigia' } | Select-Object -First 1); Picture 'pack-window' | Out-Null
Check 'two files are held back' ((Words $app) -match '2 held back')
Press $app $T::Button 'Show Shell'; $w = Words $app; Check 'and it says which line, but not what is in it' ($w -match 'Line 2 looks like it holds' -and $w -match 'Line 1 looks like it holds a password or key' -and $w -notmatch $key -and $w -notmatch $pass) $w
Picture 'pack-shell' | Out-Null
Press $app $T::Button 'Pack * *'; Check 'it says that it packed' (Until 60 { (Words $app) -match 'Packed 5 files' }) (Words $app)
$first = @(Get-ChildItem $bags -Directory -Force); Check 'there is one suitcase, and nothing half done' ($first.Count -eq 1 -and $first[0].Name -match '^Valigia \d{4}-\d\d-\d\d$') "$first"
$bag = $first[0].FullName; $files = @(Get-ChildItem "$bag\files" -Recurse -File -Force | ForEach-Object { $_.FullName.Substring("$bag\files\".Length) } | Sort-Object)
Check 'exactly the right files are in it' (($files -join '|') -eq (@('.gitconfig', '.vimrc', 'AppData\Roaming\Code\User\keybindings.json', 'AppData\Roaming\Code\User\settings.json', 'Documents\PowerShell\profile.ps1' | Sort-Object) -join '|')) "$files"
Check 'the search of the suitcase finds a harmless marker' ((Hits $bag 'marker-lighthouse') -eq 1)
Check 'and none of the planted secrets' ((Hits $bag $key) -eq 0 -and (Hits $bag $pass) -eq 0 -and (Hits $bag 'PRIVATE KEY') -eq 0 -and (Hits $bag 'box.example.com') -eq 0)
$list = Get-Content "$bag\valigia-windows.json" -Raw | ConvertFrom-Json
Check 'programs by their winget names' ($list.programs -contains 'jqlang.jq' -and $list.programs -contains 'Git.Git' -and $list.programs -notcontains 'Microsoft.AppInstaller') "$($list.programs)"
Check 'a program that winget does not know is on the other list' (($list.byHand.name -contains 'Tide Tables') -and ($list.byHand.name -notcontains 'Git')) "$($list.byHand.name)"
Check 'the extension' (($list.extensions -join ',') -eq 'example.lantern-theme')
function Packed($name) { ($list.settings | Where-Object name -eq $name).value }
Check 'the Windows settings' ((Packed 'HideFileExt') -eq 0 -and (Packed 'TaskbarAl') -eq 0 -and (Packed 'AppsUseLightTheme') -eq 0 -and (Packed 'KeyboardSpeed') -eq 20)
Check 'and nothing else from the registry' (-not ($list.settings | Where-Object { $_.name -notin 'AppsUseLightTheme', 'SystemUsesLightTheme', 'EnableTransparency', 'ColorPrevalence', 'TaskbarAl', 'ShowTaskViewButton', 'SearchboxTaskbarMode', 'TaskbarGlomLevel', 'ShowSecondsInSystemClock', 'TaskbarEndTask', 'HideFileExt', 'Hidden', 'UseCompactMode', 'LaunchTo', 'NavPaneExpandToCurrentFolder', 'ShowRecent', 'ShowFrequent', 'SnapAssist', 'MultiTaskingAltTabFilter', 'KeyboardSpeed', 'KeyboardDelay', 'PrintScreenKeyForSnippingEnabled', 'MouseSensitivity', 'SwapMouseButtons', 'WheelScrollLines' }))
# A yes to a file with a key is for what is in it now, and for nothing that comes later.
Press $app $T::CheckBox '.bashrc'; Check 'a held back file can be ticked' ((Ticked $app '.bashrc') -eq 'On'); $state = Get-Text "$($app.Data)/state.json"
Check 'the settings remember that without the key' ($state -match 'despite' -and $state -notmatch $key -and $state -notmatch (Get-FileHash "$ann\.bashrc").Hash)
[Win]::Keys(0x74); Start-Sleep 2; Until 240 { $b = Find $app $T::Button 'Pack * *'; $b -and $b.Current.IsEnabled } | Out-Null; Check 'the yes stays while the file stays' ((Ticked $app '.bashrc') -eq 'On')
$second = 'ghp_' + ('K3' * 18); Put "$ann\.bashrc" "alias ll='ls -l'`nexport GITHUB_TOKEN=$second`n"
Press $app $T::Button 'Pack * *'; Check 'a file that changed is not packed on the old yes' ((Until 60 { (Words $app) -match 'Nothing was packed. .bashrc has changed' }) -and @(Get-ChildItem $bags -Directory -Force).Count -eq 1) (Words $app)
[Win]::Keys(0x74); Start-Sleep 2; Until 240 { $b = Find $app $T::Button 'Pack * *'; $b -and $b.Current.IsEnabled } | Out-Null; Check 'and it is off again, and shown again' ((Ticked $app '.bashrc') -eq 'Off' -and (Words $app) -match '2 held back'); Picture 'consent-gone' | Out-Null
Press $app $T::Button 'Show SSH addresses'; Check 'SSH is not ticked by itself' ((Ticked $app 'config') -eq 'Off'); Press $app $T::CheckBox 'config'; Check 'and is after a click' ((Ticked $app 'config') -eq 'On')
Press $app $T::Button 'Pack * *'; Check 'a second suitcase goes next to the first' (Until 60 { (Test-Path "$bag (2)") -and (Words $app) -match 'Packed 6 files' }); $bag = "$bag (2)"
Check 'with .ssh\config, and no key' ((Hits $bag 'box.example.com') -eq 1 -and (Hits $bag $key) -eq 0 -and (Hits $bag $second) -eq 0 -and -not (Test-Path "$bag\files\.ssh\id_ed25519"))
(Window-Of $app).GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close(); Check 'closing the window ends the app' ($app.WaitForExit(10000))

# The command, with every program but jq switched off. winget itself reads the list it writes.
$off = @($list.programs | Where-Object { $_ -ne 'jqlang.jq' } | ForEach-Object { "program:$_" }); $data = "$Out/data-command"; Put "$data/state.json" (@{ off = $off } | ConvertTo-Json)
$env:VALIGIA_DATA = $data; $env:VALIGIA_HOME = $ann; $said = & $Exe pack "$bags\command" | Out-String; $shown = & $Exe show "$bags\command" | Out-String; $wrong = & $Exe show $ann 2>&1 | Out-String; Remove-Item env:VALIGIA_DATA, env:VALIGIA_HOME
Check 'the pack command' ($said -match 'Packed 5 files, 1 programs' -and $said -match 'Held back \.bashrc: line 2' -and (Hits "$bags\command" $key) -eq 0) $said
Check 'the show command' ($shown -match "same\t\.gitconfig" -and $wrong -match 'not a suitcase') "$shown $wrong"
$said = & $winget import --import-file "$bags\command\winget.json" --no-upgrade --accept-package-agreements --accept-source-agreements --disable-interactivity | Out-String
Check 'winget can read the list without Valigia' ($said -match 'already installed') $said

# The other PC: some things are different, one is the same, jq is gone.
$said = & $winget uninstall --id jqlang.jq --exact --source winget --silent --accept-source-agreements --disable-interactivity 2>&1 | Out-String; Check 'jq is gone' (-not (Test-Path $jq)) "$LASTEXITCODE $said"
Put "$bob\.gitconfig" "[user]`n`tname = Bob Example`n"; Put "$bob\AppData\Roaming\Code\User\keybindings.json" '[]'; Put "$bob\.vimrc" "set ruler`n"
Set-ItemProperty $Explorer HideFileExt 1 -Type DWord; Remove-ItemProperty $Explorer TaskbarAl; Set-ItemProperty $Theme AppsUseLightTheme 1 -Type DWord; Set-ItemProperty $Keyboard KeyboardSpeed '31' -Type String
$m = Get-Content "$bag\valigia-windows.json" -Raw | ConvertFrom-Json; $m.programs += 'No.SuchThing'; Put "$bag\valigia-windows.json" ($m | ConvertTo-Json -Depth 5)
# There is no VS Code here: this stands in for it, in a folder with awkward characters, and writes down what it is asked.
$code = 'C:\valigia-test\VS Code & more\code.cmd'; Put $code "@echo %*>>`"%~dp0asked.txt`"`r`n"

$app = StartApp 'unpack' '{}' @{ VALIGIA_LOOK = 'dark'; VALIGIA_HOME = $bob; VALIGIA_REGISTRY = '1'; VALIGIA_OPEN = $bag; VALIGIA_CODE = $code; VALIGIA_VERSION = $pin }
Check 'the suitcase opens' (Until 240 { $b = Find $app $T::Button 'Put * in place'; $b -and $b.Current.IsEnabled }) (Words $app)
Front ([Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq 'Valigia' } | Select-Object -First 1)
Check 'looking changes nothing' ((Get-Text "$bob\.gitconfig") -match 'Bob' -and -not (Test-Path "$bob\Documents") -and (Setting $Explorer 'HideFileExt') -eq '1 DWord' -and -not (Test-Path "$($app.Data)/Backups"))
Check 'only settings and programs are ticked' ([bool](Find $app $T::Button 'Put 4 in place'))
foreach ($s in 'Shell', 'Git', 'Command line tools', 'Editors', 'Windows settings') { Press $app $T::Button "Show $s" }
$w = Words $app; Check 'it shows what will change' ($w -match 'Replaces yours' -and $w -match 'New' -and $w -match 'Light → Dark' -and $w -match 'Default → Left' -and $w -match 'Hidden → Shown') $w
Check 'files that can run commands say so, and wait' ($w -match 'can run commands on this PC' -and (Ticked $app 'profile.ps1') -eq 'Off' -and (Ticked $app '.gitconfig') -eq 'Off' -and (Ticked $app '.vimrc') -eq 'Off')
Press $app $T::CheckBox 'Git'; Check 'the box of a section does not tick them' ((Ticked $app '.gitconfig') -eq 'Off')
(Find $app $T::Button 'Look at .gitconfig').SetFocus(); [Win]::Keys(0x0D); Start-Sleep 2; Picture 'look' | Out-Null
$h = [Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq '.gitconfig' }; $seen = if ($h) { ($A::FromHandle($h).FindAll($Below, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join "`n" }
Check 'the difference can be seen first' ($seen -match '\+ .*Ann Example' -and $seen -match '− .*Bob Example') $seen
[Win]::Keys(0x1B); Start-Sleep 1; Check 'and closed with Escape' (-not ([Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq '.gitconfig' }))
foreach ($f in 'profile.ps1', '.gitconfig', 'settings.json') { Press $app $T::CheckBox $f }; Picture 'unpack-window' | Out-Null
Check 'SSH waits for a tick here too' ((Find $app $T::CheckBox 'SSH addresses').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'Off')
Press $app $T::Button 'Put * in place'; Check 'it says what it did' (Until 240 { (Words $app) -match 'Put 7 things in place' -and (Find $app $T::Button 'Put 0 in place') }) (Words $app); Picture 'unpacked' | Out-Null
Check 'the profile is there, with the new home folder' ((Get-Text "$bob\Documents\PowerShell\profile.ps1") -eq "Set-Location $bob\work`r`n# marker-lighthouse`r`n")
Check 'in JSON too' ((Get-Text "$bob\AppData\Roaming\Code\User\settings.json" | ConvertFrom-Json).'terminal.cwd' -eq "$bob\work")
Check 'Git is replaced' ((Get-Text "$bob\.gitconfig") -match 'Ann'); Check 'what was not ticked is not' ((Get-Text "$bob\.vimrc") -eq "set ruler`n"); Check 'nor is SSH put there' (-not (Test-Path "$bob\.ssh"))
$copies = @(Get-ChildItem "$($app.Data)/Backups" -Directory); Check 'a copy of the replaced file, and only of that' ($copies.Count -eq 1 -and (Get-Text "$($copies[0].FullName)\files\.gitconfig") -match 'Bob' -and @(Get-ChildItem "$($copies[0].FullName)\files" -Recurse -File -Force).Count -eq 1)
Check 'the registry has the new values, of the right kind' ((Setting $Explorer 'HideFileExt') -eq '0 DWord' -and (Setting $Explorer 'TaskbarAl') -eq '0 DWord' -and (Setting $Theme 'AppsUseLightTheme') -eq '0 DWord' -and (Setting $Keyboard 'KeyboardSpeed') -eq '20 String')
Check 'a second time there is nothing to do' (-not (Find $app $T::Button 'Put 0 in place').Current.IsEnabled)

Press $app $T::Button 'Install 3…'; Start-Sleep 2; Picture 'install-question' | Out-Null
Check 'it asks before it installs' ((Words $app) -match 'Install these 3 programs now' -and -not (Test-Path $jq)) (Words $app)
Press $app $T::Button 'Install'; Check 'it installs one by one' (Until 60 { (Words $app) -match 'Installing \d of 3' })
Check 'and lists what failed' (Until 400 { (Words $app) -match 'Installed 2 programs. 1 failed: No.SuchThing' }) (Words $app)
Until 200 { Find $app $T::Button 'Install 2…' } | Out-Null; Press $app $T::Button 'Show Programs from winget'; Check 'with the reason' ((Words $app) -match 'have it any more'); Picture 'installed' | Out-Null
Check 'jq is really there' ((Test-Path $jq) -and (& $jq --version) -eq "jq-$pin")
Check 'VS Code (a stand-in) was asked for the extension' ((Get-Text 'C:\valigia-test\VS Code & more\asked.txt') -match '^--install-extension example\.lantern-theme\s*$')

Press $app $T::Button 'Undo last'; Check 'undo says what it did' (Until 240 { (Words $app) -match 'Brought back 7 things' }) (Words $app)
Check 'and everything is as before' ((Get-Text "$bob\.gitconfig") -match 'Bob' -and -not (Test-Path "$bob\Documents\PowerShell\profile.ps1") -and (Setting $Explorer 'HideFileExt') -eq '1 DWord' -and (Setting $Explorer 'TaskbarAl') -eq 'none' -and (Setting $Theme 'AppsUseLightTheme') -eq '1 DWord' -and (Setting $Keyboard 'KeyboardSpeed') -eq '31 String')
StopApp $app

# The same suitcase, as if it had been downloaded.
Set-Content "$bag\files\.gitconfig" -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3"
$app = StartApp 'web' '{}' @{ VALIGIA_LOOK = 'light'; VALIGIA_HOME = $bob; VALIGIA_WINGET = 'none'; VALIGIA_OPEN = $bag }
Check 'a suitcase from the internet says so' (Until 60 { (Words $app) -match 'came from the internet' }) (Words $app); Front ([Win]::Of($app.Id) | Select-Object -First 1); Press $app $T::Button 'Show Git'; Press $app $T::CheckBox '.gitconfig'; Picture 'from-the-web' | Out-Null
Press $app $T::Button 'Put * in place'; Check 'and Windows knows it of the file too' ((Until 60 { (Get-Text "$bob\.gitconfig") -match 'Ann' }) -and (Until 5 { "$(Get-Content "$bob\.gitconfig" -Stream Zone.Identifier -ErrorAction Ignore)" -match 'ZoneId=3' })); StopApp $app

# A suitcase from a Mac, chosen in the real folder dialog. And a PC without winget.
$mac = 'C:\valigia-test\from-a-mac'; Put "$mac\valigia.json" ('{"version":1,"made":"2026-01-31T10:00:00Z","home":"' + '/Us' + 'ers/ann","casks":["ghostty"],"files":[]}')
$app = StartApp 'mac' '{}' @{ VALIGIA_LOOK = 'light'; VALIGIA_HOME = $ann; VALIGIA_WINGET = 'none'; VALIGIA_PACK_TO = "$bags" }
Check 'without winget it says so' (Until 60 { $b = Find $app $T::Button 'Pack * *'; $b -and $b.Current.IsEnabled }); Front ([Win]::Of($app.Id) | Select-Object -First 1); Press $app $T::Button 'Show Programs from winget'; Check 'in plain words' ((Words $app) -match 'winget isn.t on this PC'); Picture 'no-winget' | Out-Null
Press $app $T::Button 'Pack * *'; Check 'and packs the rest' (Until 60 { (Words $app) -match 'Packed 5 files and the names of 0 programs' }) (Words $app)
Press $app $T::Button 'Unpack'; Press $app $T::Button 'Choose…'; Start-Sleep 3; Picture 'folder-dialog' | Out-Null
[System.Windows.Forms.SendKeys]::SendWait($mac); Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 2
if ([Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -like 'Choose a folder*' }) { [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 2 } # the first one only went to the folder
Check 'a suitcase from a Mac gets a kind word' (Until 20 { (Words $app) -match 'comes from a Mac' }) (Words $app); Picture 'from-a-mac' | Out-Null
StopApp $app
LikeAPerson
Finish
