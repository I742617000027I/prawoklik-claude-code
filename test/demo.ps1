# Działa w Sandboxie: instaluje wszystko bez pytań i otwiera Claude Code bez logowania.
# Klucz jest atrapą. Można obejrzeć okno i wklejać obrazy, ale Claude nie odpowie.
$ErrorActionPreference = 'Stop'
trap { Write-Host "Nie udało się: $_" -ForegroundColor Red; Read-Host 'Enter zamyka okno'; exit 1 }
$ProgressPreference = 'SilentlyContinue'
$Host.UI.RawUI.WindowTitle = 'Przygotowanie Claude Code'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$exe = "$HOME\Desktop\PrawoKlik-Claude-Code-Setup.exe"
Copy-Item C:\Instalator\PrawoKlik-Claude-Code-Setup.exe $exe
$core = [Reflection.Assembly]::LoadFile($exe).GetType('Core')
function Invoke-Core([string]$Name, [object[]]$Arguments = @()) {
    # PowerShell opakowuje obiekty, a zwykła metoda .NET potrzebuje ich bez opakowania.
    for ($i = 0; $i -lt $Arguments.Count; $i++) { $Arguments[$i] = $Arguments[$i].psobject.BaseObject }
    [void]$core.GetMethod($Name).Invoke($null, $Arguments)
}
# Postęp przychodzi z innego wątku, a na nim PowerShell nie może wykonać swojego bloku.
Add-Type 'public static class Quiet { public static readonly System.Action<string> Status = delegate { }; }'
$quiet = [Quiet]::Status

Write-Host 'Terminal Noctty...'; Invoke-Core InstallTerminal @($quiet)
Write-Host 'PowerShell 7...'; Invoke-Core InstallPwsh @($quiet)
Write-Host 'Claude Code...'; Invoke-Core InstallClaude
Write-Host 'Ustawienia i menu...'
$answers = New-Object 'Collections.Generic.Dictionary[string,string]'
@{ Language = 'polish'; Model = 'default'; Voice = 'off'; Mode = 'default'; Theme = 'dark' }.GetEnumerator() | ForEach-Object { $answers[$_.Key] = $_.Value }
Invoke-Core SaveSettings @(, $answers)
Invoke-Core InstallMenu @('1', 'default')
Copy-Item $exe "$env:LOCALAPPDATA\Programs\ClaudeCodeMenu\Setup.exe" -Force # instalator zapisał tam program, który go wywołał, czyli PowerShell

$suffix = '0' * 20
$file = "$HOME\.claude.json"
$state = if (Test-Path $file) { Get-Content $file -Raw | ConvertFrom-Json } else { New-Object psobject }
$state | Add-Member hasCompletedOnboarding $true -Force
$state | Add-Member customApiKeyResponses @{ approved = @($suffix); rejected = @() } -Force
[IO.File]::WriteAllText($file, ($state | ConvertTo-Json -Depth 20))
$env:ANTHROPIC_API_KEY = "sk-ant-api03-atrapa-$suffix"
[Environment]::SetEnvironmentVariable('ANTHROPIC_API_KEY', $env:ANTHROPIC_API_KEY, 'User') # także dla kliknięć w menu

New-Item "$HOME\Desktop\Projekt" -ItemType Directory -Force | Out-Null
$menu = Get-ItemProperty HKCU:\Software\ClaudeCodeMenu
Start-Process $menu.Program $menu.Arguments -WorkingDirectory "$HOME\Desktop\Projekt"