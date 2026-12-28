# Zapisuje wybory z kreatora w ustawieniach Claude Code. Wartość "keep" zostawia obecne ustawienie.
param(
    [string]$Language = 'keep',
    [string]$Model = 'keep',
    [string]$Voice = 'keep',
    [string]$Mode = 'keep',
    [string]$Theme = 'keep',
    [switch]$Onboarded
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

function New-JsonObject { , [System.Text.Json.Nodes.JsonObject]::new() }
function ConvertTo-Node($value) { , [System.Text.Json.Nodes.JsonNode]::Parse((ConvertTo-Json $value -Compress)) }

function Edit-Json([string]$Path, [scriptblock]$Change) {
    $item = Get-Item -LiteralPath $Path -ErrorAction Ignore
    if ($item.LinkType) { $Path = $item.ResolveLinkTarget($true).FullName }
    $text = if ([IO.File]::Exists($Path)) { [IO.File]::ReadAllText($Path) } else { '' }
    # Bez "$json = if ...": PowerShell rozbiłby wtedy obiekt na pojedyncze wpisy.
    if (-not $text.Trim()) { $text = '{}' }
    try { $json = [System.Text.Json.Nodes.JsonNode]::Parse($text) }
    catch { throw "Plik $Path zawiera błąd i nie został zmieniony." }
    & $Change $json
    $options = [System.Text.Json.JsonSerializerOptions]::new()
    $options.WriteIndented = $true
    $options.Encoder = [System.Text.Encodings.Web.JavaScriptEncoder]::UnsafeRelaxedJsonEscaping
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    $temp = "$Path.$PID.tmp"
    [IO.File]::WriteAllText($temp, $json.ToJsonString($options))
    [IO.File]::Move($temp, $Path, $true)
}

try {
    $custom = $env:CLAUDE_CONFIG_DIR
    if ($Onboarded) {
        # Motyw i logowanie są już za nami, więc Claude nie musi o nie pytać przy pierwszym starcie.
        $state = Join-Path ($custom ? $custom : $HOME) '.claude.json'
        Edit-Json $state {
            param($j)
            $j['hasCompletedOnboarding'] = ConvertTo-Node $true
            # Strzałka w lewo przy pustym polu przenosi rozmowę w tło, a ta dalej blokuje folder. Wyłączamy ją, chyba że ktoś sam wybrał inaczej.
            if (-not $j.ContainsKey('leftArrowOpensAgents')) { $j['leftArrowOpensAgents'] = ConvertTo-Node $false }
        }
        exit 0
    }

    $settings = Join-Path ($custom ? $custom : (Join-Path $HOME '.claude')) 'settings.json'
    if ([IO.File]::Exists($settings)) { [IO.File]::Copy($settings, "$settings.bak", $true) }
    Edit-Json $settings {
        param($j)
        if ($Language -ne 'keep') { $j['language'] = ConvertTo-Node $Language }
        if ($Theme -ne 'keep') { $j['theme'] = ConvertTo-Node $Theme }
        if ($Model -eq 'default') { [void]$j.Remove('model') }
        elseif ($Model -ne 'keep') { $j['model'] = ConvertTo-Node $Model }
        if ($Mode -ne 'keep') {
            if ($null -eq $j['permissions']) { $j['permissions'] = New-JsonObject }
            $j['permissions']['defaultMode'] = ConvertTo-Node $Mode
        }
        if ($Voice -ne 'keep') {
            if ($null -eq $j['voice']) { $j['voice'] = New-JsonObject }
            $j['voice']['enabled'] = ConvertTo-Node ($Voice -ne 'off')
            if ($Voice -ne 'off') {
                $j['voice']['mode'] = ConvertTo-Node ($Voice -eq 'tap' ? 'tap' : 'hold')
                $j['voice']['autoSubmit'] = ConvertTo-Node ($Voice -eq 'hold-send')
            }
            # Starszy zapis tego samego ustawienia nie może mówić czegoś innego.
            if ($j.ContainsKey('voiceEnabled')) { $j['voiceEnabled'] = ConvertTo-Node ($Voice -ne 'off') }
        }
    }

    # Na Windowsie Claude wkleja obrazy przez Alt+V. Dodajemy zwykłe Ctrl+V, które wkleja i obrazy, i tekst.
    Edit-Json (Join-Path ([IO.Path]::GetDirectoryName($settings)) 'keybindings.json') {
        param($j)
        if ($null -eq $j['bindings']) { $j['bindings'] = [System.Text.Json.Nodes.JsonArray]::new() }
        $chat = $null
        foreach ($block in $j['bindings']) { if ("$($block['context'])" -eq 'Chat') { $chat = $block; break } }
        if ($null -eq $chat) {
            $chat = [System.Text.Json.Nodes.JsonNode]::Parse('{"context":"Chat","bindings":{}}')
            $j['bindings'].Add($chat)
        }
        if (-not $chat['bindings'].ContainsKey('ctrl+v')) { $chat['bindings']['ctrl+v'] = ConvertTo-Node 'chat:imagePaste' }
    }
}
catch { [Console]::Out.WriteLine($_.Exception.Message); exit 1 }
