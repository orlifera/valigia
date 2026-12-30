. "$PSScriptRoot/kit.ps1"
$f = "$Out/probe.txt"
function Try-It($name, [scriptblock]$what) { "=== $name" >> $f; try { & $what *>&1 | Out-String -Width 400 >> $f } catch { "threw: $_" >> $f }; "exit $LASTEXITCODE" >> $f }
Try-It 'who' { whoami; [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole('Administrators'); $env:USERPROFILE; [Environment]::GetFolderPath('MyDocuments'); $PSVersionTable.PSVersion }
Try-It 'where' { Get-Command winget, code, scoop, choco -All -ErrorAction SilentlyContinue | Format-List Name, Source }
Try-It 'version' { winget --version }
Try-It 'alias' { [IO.File]::Exists("$env:LOCALAPPDATA\Microsoft\WindowsApps\winget.exe"); Get-Item "$env:LOCALAPPDATA\Microsoft\WindowsApps\winget.exe" | Format-List * }
Try-It 'planted' { $k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\TideTables'; New-Item $k -Force | Out-Null; Set-ItemProperty $k DisplayName 'Tide Tables'; Set-ItemProperty $k UninstallString 'cmd /c exit'; Set-ItemProperty $k DisplayVersion '1.0' }
Try-It 'export' { winget export -o "$Out/export.json" --source winget --accept-source-agreements --disable-interactivity }
Try-It 'export file' { Get-Content "$Out/export.json" }
Try-It 'list' { winget list --source winget --accept-source-agreements --disable-interactivity }
foreach ($id in 'jqlang.jq', 'sharkdp.hyperfine') { Try-It "install $id" { winget install --id $id --exact --source winget --silent --no-upgrade --accept-package-agreements --accept-source-agreements --disable-interactivity } }
Try-It 'again' { winget install --id jqlang.jq --exact --source winget --silent --no-upgrade --accept-package-agreements --accept-source-agreements --disable-interactivity }
Try-It 'unknown' { winget install --id No.Such.Thing --exact --source winget --silent --no-upgrade --accept-package-agreements --accept-source-agreements --disable-interactivity }
Try-It 'uia' { Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes; [System.Windows.Automation.AutomationElement]::RootElement.Current.Name }
Try-It 'registry' { foreach ($p in 'Software\Microsoft\Windows\CurrentVersion\Themes\Personalize', 'Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced', 'Software\Microsoft\Windows\CurrentVersion\Search', 'Control Panel\Keyboard', 'Control Panel\Mouse', 'Control Panel\Desktop') { $p; $k = Get-Item "HKCU:\$p"; $k.GetValueNames() | ForEach-Object { "  $_ = $($k.GetValue($_)) ($($k.GetValueKind($_)))" } } }
Finish
