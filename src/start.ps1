# Uruchamiany w terminalu po kliknięciu "Claude Code": startuje Claude, a jeśli tak wybrano w kreatorze, najpierw oznacza folder jako zaufany.
param([string]$Claude, [string]$Trust = '0', [string]$Mode = '')

function Set-FolderTrust {
    $folder = (Get-Location).ProviderPath
    # Claude zapisuje zaufanie dla głównego folderu repozytorium, a poza repozytorium dla samego folderu.
    if (Get-Command git -ErrorAction Ignore) {
        $root = git rev-parse --show-toplevel 2>$null
        if ($LASTEXITCODE -eq 0 -and $root) { $folder = $root }
    }
    $folder = $folder.Replace('\', '/')
    # Zaufanie obejmuje podfoldery, więc cały dysk i folder domowy (oraz foldery nad nim) zostawiamy do ręcznego potwierdzenia.
    if ("$($HOME.Replace('\', '/'))/".StartsWith($folder.TrimEnd('/') + '/', 'OrdinalIgnoreCase') -or $folder -match '^[A-Za-z]:/?$') { return }

    $base = if ($env:CLAUDE_CONFIG_DIR) { $env:CLAUDE_CONFIG_DIR } else { $HOME }
    $config = Join-Path $base '.claude.json'
    if (-not [IO.File]::Exists($config)) { return }

    # Ta sama blokada, której używa Claude Code, żeby nie nadpisać zmian innej sesji.
    $lock = "$config.lock"
    for ($i = 0; ; $i++) {
        try { New-Item -ItemType Directory -Path $lock -ErrorAction Stop | Out-Null; break }
        catch { if ($i -ge 20) { return }; Start-Sleep -Milliseconds 100 }
    }
    $temp = "$config.$PID.tmp"
    try {
        # JsonNode zachowuje resztę pliku bez zmian (ConvertFrom-Json przerabia daty).
        $json = [System.Text.Json.Nodes.JsonNode]::Parse([IO.File]::ReadAllText($config))
        if ($null -eq $json['projects']) { $json['projects'] = [System.Text.Json.Nodes.JsonObject]::new() }
        $projects = $json['projects']
        if ($null -eq $projects[$folder]) { $projects[$folder] = [System.Text.Json.Nodes.JsonObject]::new() }
        $project = $projects[$folder]
        if ("$($project['hasTrustDialogAccepted'])" -eq 'true') { return }
        $project['hasTrustDialogAccepted'] = [System.Text.Json.Nodes.JsonNode]::Parse('true')
        $options = [System.Text.Json.JsonSerializerOptions]::new()
        $options.WriteIndented = $true
        $options.Encoder = [System.Text.Encodings.Web.JavaScriptEncoder]::UnsafeRelaxedJsonEscaping
        [IO.File]::WriteAllText($temp, $json.ToJsonString($options))
        [IO.File]::Move($temp, $config, $true)
    }
    finally {
        [IO.File]::Delete($temp)
        [IO.Directory]::Delete($lock)
    }
}

# Gdy zapis się nie uda, Claude po prostu zapyta o zaufanie jak zwykle.
try { if ($Trust -eq '1') { Set-FolderTrust } } catch { Write-Warning "Nie udało się zapisać zaufania: $($_.Exception.Message)" }

# Zasada pracy w tle dla okien otwartych z menu. Bez cudzysłowów, żeby przeszła też przez claude.cmd.
$background = 'The user keeps using this computer while you work. Work in the background: prefer command-line tools, direct file edits, web search and headless browsers. ' +
    'Do not move the mouse, send keystrokes, use the clipboard or open windows that take focus. If a task cannot be done without that, explain why and ask first. ' +
    'Opening a window is fine when the user asks to see or run something.'
$options = @('--append-system-prompt', $background)
if ($Mode) { $options += '--permission-mode', $Mode }
& $Claude @options
