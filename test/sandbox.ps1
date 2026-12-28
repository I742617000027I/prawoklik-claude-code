# Otwiera instalator w Windows Sandbox: zwykłe okno z czystym Windowsem, który znika po zamknięciu okna.
# Z przełącznikiem -Demo sam instaluje wszystko i otwiera Claude Code bez logowania (patrz demo.ps1).
param([switch]$Demo)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not (Test-Path "$root\dist\PrawoKlik-Claude-Code-Setup.exe")) { throw 'Najpierw uruchom build.ps1' }
if (-not (Test-Path "$env:WINDIR\System32\WindowsSandbox.exe")) { throw 'Windows Sandbox nie jest włączony' }
if (Get-Process WindowsSandboxClient -ErrorAction Ignore) { throw 'Sandbox już działa. Najpierw zamknij jego okno.' }
New-Item "$root\build" -ItemType Directory -Force | Out-Null
$command = if ($Demo) { 'powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Start-Process powershell.exe ''-NoProfile -ExecutionPolicy Bypass -File C:\Test\demo.ps1''"' }
    else { 'powershell.exe -NoProfile -WindowStyle Hidden -Command "Copy-Item C:\Instalator\PrawoKlik-Claude-Code-Setup.exe $HOME\Desktop; Start-Process $HOME\Desktop\PrawoKlik-Claude-Code-Setup.exe"' }
# Instalator uruchamiamy z kopii na pulpicie, żeby Sandbox nie blokował oryginału przy budowaniu.
@"
<Configuration>
  <VGpu>Enable</VGpu>
  <MemoryInMB>8192</MemoryInMB>
  <MappedFolders><MappedFolder><HostFolder>$([Security.SecurityElement]::Escape("$root\dist"))</HostFolder><SandboxFolder>C:\Instalator</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder><MappedFolder><HostFolder>$([Security.SecurityElement]::Escape($PSScriptRoot))</HostFolder><SandboxFolder>C:\Test</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder></MappedFolders>
  <LogonCommand><Command>$command</Command></LogonCommand>
</Configuration>
"@ | Set-Content "$root\build\test.wsb" -Encoding utf8
Start-Process "$root\build\test.wsb"

# Sandbox otwiera się na 80% monitora. Ustawiamy pulpit 1200x900 (4:3) z prawej strony ekranu i wysyłamy sygnał końca przeciągania krawędzi,
# bo dopiero po nim zmienia się rozdzielczość w środku. Ponawiamy, dopóki pulpit nie jest gotowy na zmianę.
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing @"
using System; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;
public static class Win {
    struct Rect { public int L, T, R, B; }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32")] static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h, out Rect r);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, int flags);
    [DllImport("user32")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    // Rozmiar pulpitu w środku; pusty, dopóki Sandbox się nie połączy.
    public static string Desktop(IntPtr h) {
        string size = "";
        EnumChildWindows(h, (c, l) => {
            var name = new StringBuilder(64); GetClassName(c, name, 64);
            if (name.ToString() != "OPWindowClass") return true;
            Rect r; GetWindowRect(c, out r); size = (r.R - r.L) + "x" + (r.B - r.T); return false;
        }, IntPtr.Zero);
        return size;
    }
    public static void Resize(IntPtr h, int width, int height) {
        Rect o, c; GetWindowRect(h, out o); GetClientRect(h, out c);
        int w = o.R - o.L - c.R + width, t = o.B - o.T - c.B + height;
        var area = Screen.FromHandle(h).WorkingArea;
        PostMessage(h, 0x231, IntPtr.Zero, IntPtr.Zero); // WM_ENTERSIZEMOVE
        SetWindowPos(h, IntPtr.Zero, Math.Max(area.X, Math.Min(1981, area.Right - w)), Math.Max(area.Y, Math.Min(235, area.Bottom - t)), w, t, 0x14);
        PostMessage(h, 0x232, IntPtr.Zero, IntPtr.Zero); // WM_EXITSIZEMOVE
    }
}
"@
for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep 1
    $window = Get-Process WindowsSandboxClient -ErrorAction Ignore | ForEach-Object MainWindowHandle | Select-Object -First 1
    if (-not $window) { continue }
    $size = [Win]::Desktop($window)
    if ($size -eq '1200x900') { return }
    if ($size) { [Win]::Resize($window, 1200, 900) }
}
throw 'Sandbox działa, ale nie udało się ustawić rozmiaru okna.'
