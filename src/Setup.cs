// Instalator "PrawoKlik dla Claude Code". Kompilowany wbudowanym w Windows csc.exe (C# 5, .NET Framework 4.8).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("PrawoKlik dla Claude Code")]
[assembly: AssemblyProduct("PrawoKlik dla Claude Code")]
[assembly: AssemblyCompany("Łukasz Walczyński")]
[assembly: AssemblyCopyright("© 2026 Łukasz Walczyński")]
[assembly: AssemblyVersion(Core.AppVersion + ".0")]

static class Core
{
    public const string AppVersion = "1.1.0";
    // Tryb bez pytań o zgodę. Trafia do polecenia w menu, a nie do ustawień Claude Code, więc nie obejmuje innych sesji.
    public const string FullAccess = "bypassPermissions";
    const string Clsid = "{E3A94C52-61D7-4B8E-A0F5-2C97B1D8640F}";
    const string ClsidKey = @"Software\Classes\CLSID\" + Clsid;
    const string HandlerKey = @"Software\Classes\Directory\Background\shellex\ContextMenuHandlers\ClaudeCode";
    const string SettingsKey = @"Software\ClaudeCodeMenu";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaudeCodeMenu";

    class Package { public string Version, Url, Sha256; }

    // Pobieramy najnowsze stabilne wydanie z GitHuba. Wersje wpisane tutaj są zapasem, gdyby GitHub nie podał listy wydań.
    // Od wersji 7.7 PowerShell nie ma pliku MSI, więc wybieramy najnowsze wydanie, które go ma.
    static Package LatestPwsh()
    {
        return Latest("PowerShell/PowerShell", @"^PowerShell-[\d.]+-win-x64\.msi$") ?? new Package
        {
            Version = "7.6.11",
            Url = "https://github.com/PowerShell/PowerShell/releases/download/v7.6.11/PowerShell-7.6.11-win-x64.msi",
            Sha256 = "630c66f5d33cc658b30a3d1df597da9a02324a8704f4a912d20a99a09ab9db87"
        };
    }

    // Noctty to Ghostty dla Windows. Windows Terminal nie umie pokazać obrazów w Claude Code, a Noctty pokazuje ich podgląd.
    // Ta wersja jest dołączona do instalatora (build.ps1 czyta stąd adres i sumę) na wypadek, gdyby projekt zniknął z sieci.
    static readonly Package BundledTerminal = new Package
    {
        Version = "1.4.102",
        Url = "https://github.com/amanthanvi/noctty/releases/download/v1.4.102/noctty-1.4.102-windows-x64-portable.zip",
        Sha256 = "032ed470ea6291ba8eadf87a1c27e856c111f62e4dddd0f1c850cef814532945"
    };

    // Najwyższa stabilna wersja, która ma pasujący plik i sumę kontrolną. Null, gdy nie udało się jej ustalić.
    static Package Latest(string repo, string file)
    {
        try
        {
            string text;
            using (var web = new WebClient { Encoding = System.Text.Encoding.UTF8 })
            {
                web.Headers[HttpRequestHeader.UserAgent] = "Setup";
                text = web.DownloadString("https://api.github.com/repos/" + repo + "/releases?per_page=50");
            }
            Package best = null;
            foreach (Dictionary<string, object> release in (object[])new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text))
            {
                Version version;
                if (true.Equals(release["prerelease"]) || true.Equals(release["draft"]) || !Version.TryParse(((string)release["tag_name"]).TrimStart('v'), out version)) continue;
                if (best != null && version <= Version.Parse(best.Version)) continue;
                foreach (Dictionary<string, object> asset in (object[])release["assets"])
                {
                    object digest;
                    if (!Regex.IsMatch((string)asset["name"], file) || !asset.TryGetValue("digest", out digest)) continue;
                    var sum = Regex.Match(digest as string ?? "", "^sha256:([0-9a-f]{64})$");
                    if (sum.Success) best = new Package { Version = version.ToString(), Url = (string)asset["browser_download_url"], Sha256 = sum.Groups[1].Value };
                }
            }
            return best;
        }
        catch (WebException) { return null; }
        catch (ArgumentException) { return null; }
        catch (InvalidCastException) { return null; }
        catch (KeyNotFoundException) { return null; }
    }

    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static readonly string Dir = Path.Combine(Local, @"Programs\ClaudeCodeMenu");
    static readonly string Terminal = Path.Combine(Dir, @"Terminal\noctty.exe");
    static readonly string Pwsh = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files", @"PowerShell\7\pwsh.exe");

    public static bool HasTerminal { get { return File.Exists(Terminal); } }
    public static bool HasPwsh { get { return File.Exists(Pwsh); } }

    public static string FindClaude()
    {
        var dirs = new List<string> { Path.Combine(Home, @".local\bin") };
        // PATH zapisany w systemie, a nie PATH procesu: ten drugi bywa zmieniony przez program, który nas uruchomił.
        foreach (var target in new[] { EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine })
            dirs.AddRange((Environment.GetEnvironmentVariable("Path", target) ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
        foreach (var dir in dirs)
            foreach (var name in new[] { "claude.exe", "claude.cmd" })
            {
                string path;
                try { path = Path.Combine(dir.Trim().Trim('"'), name); } catch (ArgumentException) { continue; }
                if (File.Exists(path)) return path;
            }
        return null;
    }

    static int Run(string file, string args, bool hidden, bool elevate = false)
    {
        var info = new ProcessStartInfo(file, args) { UseShellExecute = !hidden, CreateNoWindow = hidden };
        if (elevate) info.Verb = "runas";
        using (var p = Process.Start(info)) { p.WaitForExit(); return p.ExitCode; }
    }

    static Version TerminalVersion
    {
        get
        {
            if (!HasTerminal) return new Version(0, 0, 0);
            var v = FileVersionInfo.GetVersionInfo(Terminal);
            return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart);
        }
    }

    // Instaluje najnowszą wersję z sieci, a gdy się nie da, tę z instalatora. Nigdy nie cofa do starszej.
    public static void InstallTerminal(Action<string> status)
    {
        status("sprawdzanie wersji…");
        var latest = Latest("amanthanvi/noctty", @"^noctty-[\d.]+-windows-x64-portable\.zip$");
        Version bundled = Version.Parse(BundledTerminal.Version), installed = TerminalVersion;
        if (latest != null && Version.Parse(latest.Version) > bundled)
        {
            if (Version.Parse(latest.Version) <= installed) return;
            try
            {
                WithTempDir(dir =>
                {
                    string zip = Path.Combine(dir, "terminal.zip");
                    Download(latest, zip, status);
                    using (var file = OpenVerified(zip, latest.Sha256, "Noctty")) UnpackTerminal(file, status);
                });
                return;
            }
            catch (Exception) { } // sieć zawiodła albo plik jest uszkodzony: zostaje wersja z instalatora
        }
        if (bundled <= installed) return;
        using (var file = new MemoryStream(Resource("terminal.zip"))) UnpackTerminal(file, status);
        if (!HasTerminal) throw new Exception("Terminal Noctty nie został zainstalowany.");
    }

    static void UnpackTerminal(Stream zip, Action<string> status)
    {
        status("instalowanie…");
        string unpacked = Path.Combine(Dir, "Terminal.tmp"), target = Path.GetDirectoryName(Terminal), old = Path.Combine(Dir, "Terminal.old");
        foreach (var path in new[] { unpacked, old }) if (Directory.Exists(path)) Directory.Delete(path, true);
        using (var archive = new ZipArchive(zip)) archive.ExtractToDirectory(unpacked);
        string fresh = Directory.GetDirectories(unpacked).Single();
        if (!File.Exists(Path.Combine(fresh, Path.GetFileName(Terminal)))) throw new Exception("W paczce Noctty brakuje programu.");
        if (Directory.Exists(target))
        {
            string config = Path.Combine(target, "config.ghostty");
            if (File.Exists(config)) File.Copy(config, Path.Combine(fresh, "config.ghostty"), true);
            // Otwartego terminala nie da się podmienić. Zostaje wtedy działająca, starsza wersja.
            try { Directory.Move(target, old); }
            catch (IOException) { Directory.Delete(unpacked, true); if (HasTerminal) return; throw; }
        }
        Directory.Move(fresh, target);
        foreach (var path in new[] { unpacked, old }) if (Directory.Exists(path)) Directory.Delete(path, true);
    }

    // Plik noctty.portable sprawia, że terminal trzyma ustawienia u siebie. Zmienne obowiązują wyłącznie w tym terminalu:
    // włączają tryb pełnoekranowy i nasz dodatek, który pokazuje obrazy obok siebie zamiast wbudowanych, ułożonych jeden pod drugim.
    static void ConfigureTerminal()
    {
        string dir = Path.GetDirectoryName(Terminal), config = Path.Combine(dir, "config.ghostty");
        File.WriteAllText(Path.Combine(dir, "noctty.portable"), "");
        string plugin = Path.Combine(Dir, "obrazy");
        foreach (string file in new[] { @".claude-plugin\plugin.json", @"hooks\hooks.json", @"hooks\register.tsx", @"types\index.d.ts" })
        {
            string path = Path.Combine(plugin, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, Resource(Path.GetFileName(file)));
        }
        if (File.Exists(config)) return;
        File.WriteAllText(config, string.Join("\n", "window-width = 120", "window-height = 36", "confirm-close-surface = false", "window-save-state = never",
            "env = CLAUDE_CODE_NO_FLICKER=1", "env = CLAUDE_CODE_IMAGE_THUMBNAILS=0", "env = CLAUDE_CODE_PLUGIN_DIRS=" + plugin, ""));
    }

    public static void InstallPwsh(Action<string> status)
    {
        WithTempDir(dir =>
        {
            string msi = Path.Combine(dir, "PowerShell.msi");
            var package = LatestPwsh();
            Download(package, msi, status);
            using (OpenVerified(msi, package.Sha256, "PowerShell"))
            {
                status("instalowanie…");
                int code = Run("msiexec.exe", "/i \"" + msi + "\" /passive /norestart", false, true);
                if (code != 0 && code != 3010) throw new Exception("Instalator PowerShell zwrócił kod " + code + ".");
            }
        });
        if (!HasPwsh) throw new Exception("PowerShell 7 nie został zainstalowany.");
    }

    static void WithTempDir(Action<string> action)
    {
        string dir = Path.Combine(Path.GetTempPath(), "ClaudeCodeMenu-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try { action(dir); }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    static void Download(Package package, string path, Action<string> status)
    {
        using (var web = new WebClient())
        {
            web.DownloadProgressChanged += (s, e) => status("pobieranie " + package.Version + " (" + e.ProgressPercentage + "%)");
            web.DownloadFileTaskAsync(package.Url, path).GetAwaiter().GetResult();
        }
    }

    // Plik pozostaje otwarty, dopóki go używamy, żeby nikt nie podmienił go po sprawdzeniu.
    static FileStream OpenVerified(string path, string sha256, string name)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using (var sha = SHA256.Create())
            if (Hex(sha.ComputeHash(file)) != sha256) { file.Dispose(); throw new Exception("Pobrany plik " + name + " ma złą sumę kontrolną."); }
        file.Position = 0;
        return file;
    }

    public static void InstallClaude()
    {
        Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"irm https://claude.ai/install.ps1 | iex\"", false);
        if (FindClaude() == null) throw new Exception("Claude Code nie został zainstalowany.");
    }

    static string Hex(byte[] b) { return string.Concat(b.Select(x => x.ToString("x2"))); }

    static bool UacOff
    {
        get { return 0.Equals(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 1)); }
    }

    static byte[] Resource(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
    }

    static string Quote(string s) { return "'" + s.Replace("'", "''") + "'"; }

    // Zwraca true, gdy Eksplorator nadal używa starej biblioteki i trzeba go zrestartować.
    public static bool InstallMenu(string trust, string mode)
    {
        string claude = FindClaude();
        Directory.CreateDirectory(Dir);
        ConfigureTerminal();

        // Nazwa zależy od zawartości: Eksplorator blokuje wczytaną bibliotekę, więc nowej wersji nie da się zapisać na jej miejscu.
        byte[] data = Resource("menu.dll");
        string dll;
        using (var sha = SHA256.Create()) dll = Path.Combine(Dir, "menu-" + Hex(sha.ComputeHash(data)).Substring(0, 8) + ".dll");
        if (!File.Exists(dll) || !File.ReadAllBytes(dll).SequenceEqual(data)) File.WriteAllBytes(dll, data);
        bool oldInUse = false;
        foreach (var old in Directory.GetFiles(Dir, "menu-*.dll").Where(f => f != dll))
            try { File.Delete(old); } catch (UnauthorizedAccessException) { oldInUse = true; } catch (IOException) { oldInUse = true; }

        string self = Application.ExecutablePath, setup = Path.Combine(Dir, "Setup.exe");
        if (!self.Equals(setup, StringComparison.OrdinalIgnoreCase)) File.Copy(self, setup, true);

        string start = Path.Combine(Dir, "start.ps1");
        File.WriteAllBytes(start, Resource("start.ps1"));

        using (var k = Registry.CurrentUser.CreateSubKey(SettingsKey))
        {
            // Skrypt wczytujemy jako tekst, żeby działał przy każdej ExecutionPolicy.
            string args = "--single-instance=false --working-directory=inherit -e \"" + Pwsh + "\" -NoLogo -NoExit -Command \"& ([scriptblock]::Create((Get-Content -Raw -LiteralPath " + Quote(start) + "))) " + Quote(claude) + " " + trust + (mode == FullAccess ? " " + mode : "") + "\"";
            k.SetValue("Program", Terminal);
            k.SetValue("Trust", trust);
            k.SetValue("Mode", mode == FullAccess ? mode : "");
            k.SetValue("Arguments", args);
            k.SetValue("Icon", claude.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? claude : setup);
        }
        // Przy wyłączonym UAC Eksplorator działa jako administrator i pomija klasy zapisane tylko dla użytkownika.
        foreach (var root in UacOff ? new[] { Registry.CurrentUser, Registry.LocalMachine } : new[] { Registry.CurrentUser })
        {
            using (var k = root.CreateSubKey(ClsidKey)) k.SetValue("", "PrawoKlik dla Claude Code");
            using (var k = root.CreateSubKey(ClsidKey + @"\InprocServer32"))
            {
                k.SetValue("", dll);
                k.SetValue("ThreadingModel", "Apartment");
            }
        }
        using (var k = Registry.CurrentUser.CreateSubKey(HandlerKey)) k.SetValue("", Clsid);
        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", "PrawoKlik dla Claude Code");
            k.SetValue("DisplayVersion", AppVersion);
            k.SetValue("Publisher", "Łukasz Walczyński");
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("EstimatedSize", (int)(new DirectoryInfo(Dir).GetFiles("*", SearchOption.AllDirectories).Sum(x => x.Length) / 1024), RegistryValueKind.DWord); // w KB
            k.SetValue("DisplayIcon", setup);
            k.SetValue("InstallLocation", Dir);
            k.SetValue("UninstallString", "\"" + setup + "\" /uninstall");
            k.SetValue("NoModify", 1);
            k.SetValue("NoRepair", 1);
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        return oldInUse;
    }

    // Folder ustawień zapisany w systemie. Program, który nas uruchomił, mógł podstawić własny.
    public static void UseSavedConfigDir()
    {
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR",
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR", EnvironmentVariableTarget.User) ??
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR", EnvironmentVariableTarget.Machine));
    }

    // Obecne ustawienia, żeby kreator podpowiadał to, co już jest wybrane.
    public static Dictionary<string, string> CurrentAnswers()
    {
        var result = new Dictionary<string, string>();
        bool fullAccess = false;
        using (var k = Registry.CurrentUser.OpenSubKey(SettingsKey))
            if (k != null)
            {
                if (k.GetValue("Trust") != null) result["Trust"] = k.GetValue("Trust").ToString();
                fullAccess = FullAccess.Equals(k.GetValue("Mode"));
                if (fullAccess) result["Mode"] = FullAccess;
            }
        string file = Path.Combine(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") ?? Path.Combine(Home, ".claude"), "settings.json");
        Dictionary<string, object> json = null;
        try { if (File.Exists(file)) json = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file)) as Dictionary<string, object>; }
        catch (ArgumentException) { } // uszkodzony plik zgłosi dopiero zapis
        if (json == null) return result;

        Func<Dictionary<string, object>, string, object> get = (d, key) => { object v; return d != null && d.TryGetValue(key, out v) ? v : null; };
        Action<string, object> add = (key, v) => { if (v is string) result[key] = (string)v; };
        add("Language", get(json, "language"));
        add("Model", get(json, "model"));
        add("Theme", get(json, "theme"));
        object mode = get(get(json, "permissions") as Dictionary<string, object>, "defaultMode");
        if (!fullAccess) add("Mode", "manual".Equals(mode) ? "default" : mode);
        var voice = get(json, "voice") as Dictionary<string, object>;
        object enabled = get(voice, "enabled") ?? get(json, "voiceEnabled");
        if (enabled is bool)
            result["Voice"] = !(bool)enabled ? "off" : "tap".Equals(get(voice, "mode")) ? "tap" : true.Equals(get(voice, "autoSubmit")) ? "hold-send" : "hold";
        return result;
    }

    static void Configure(string args)
    {
        Directory.CreateDirectory(Dir);
        string script = Path.Combine(Dir, "configure.ps1");
        File.WriteAllBytes(script, Resource("configure.ps1"));
        var info = new ProcessStartInfo(Pwsh, "-NoLogo -NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" " + args)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        using (var p = Process.Start(info))
        {
            string output = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            if (p.ExitCode != 0) throw new Exception("Nie udało się zapisać ustawień. " + output);
        }
    }

    public static void SaveSettings(Dictionary<string, string> answers)
    {
        Configure(string.Join(" ", new[] { "Language", "Model", "Voice", "Mode", "Theme" }.Select(k => "-" + k + " " + (answers[k] == FullAccess ? "keep" : answers[k]))));
    }

    public static void FinishOnboarding() { Configure("-Onboarded"); }

    static string Cmd(string claude, string args, out string file)
    {
        bool batch = claude.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase);
        file = batch ? "cmd.exe" : claude;
        return batch ? "/c \"\"" + claude + "\" " + args + "\"" : args;
    }

    public static bool LoggedIn()
    {
        string file, args = Cmd(FindClaude(), "auth status", out file);
        return Run(file, args, true) == 0;
    }

    // Logowanie prowadzi sam Claude Code w przeglądarce. Instalator nie widzi hasła.
    public static void Login()
    {
        string file, args = Cmd(FindClaude(), "auth login", out file);
        // Na świeżym Windowsie Claude Code nie otwiera sam przeglądarki, więc wskazujemy mu domyślną.
        string before = Environment.GetEnvironmentVariable("BROWSER"), browser = DefaultBrowser();
        if (before == null && browser != null) Environment.SetEnvironmentVariable("BROWSER", browser);
        try { Run(file, args, false); }
        finally { Environment.SetEnvironmentVariable("BROWSER", before); }
        if (!LoggedIn()) throw new Exception("Logowanie nie zostało ukończone. Uruchom instalator jeszcze raz, żeby spróbować ponownie.");
    }

    public static bool Installed { get { using (var k = Registry.CurrentUser.OpenSubKey(HandlerKey)) return k != null; } }

    public static void Uninstall(bool restartExplorer)
    {
        foreach (var key in new[] { HandlerKey, ClsidKey, SettingsKey, UninstallKey })
            Registry.CurrentUser.DeleteSubKeyTree(key, false);
        if (UacOff) Registry.LocalMachine.DeleteSubKeyTree(ClsidKey, false);
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        if (restartExplorer) RestartExplorer();
        // Setup.exe nie może usunąć samego siebie, więc folder sprząta cmd po naszym zamknięciu.
        if (Directory.Exists(Dir))
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 4 127.0.0.1 >nul & rmdir /s /q \"" + Dir + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }

    public static void RestartExplorer()
    {
        int session = Process.GetCurrentProcess().SessionId;
        Func<Process[]> mine = () => Process.GetProcessesByName("explorer").Where(p => p.SessionId == session).ToArray();
        foreach (var p in mine()) try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { }
        // Windows zwykle sam wznawia powłokę. Uruchamiamy ją tylko wtedy, gdy tego nie zrobił.
        for (int i = 0; i < 15 && mine().Length == 0; i++) Thread.Sleep(200);
        if (mine().Length == 0) Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
    }

    static string DefaultBrowser()
    {
        var path = new System.Text.StringBuilder(1024);
        uint length = (uint)path.Capacity;
        if (AssocQueryString(0, 2, "https", "open", path, ref length) != 0) return null;
        string exe = path.ToString();
        // LaunchWinApp.exe to pośrednik aplikacji ze Sklepu, a nie przeglądarka.
        return File.Exists(exe) && !exe.EndsWith("LaunchWinApp.exe", StringComparison.OrdinalIgnoreCase) ? exe : null;
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int AssocQueryString(int flags, int what, string assoc, string verb, System.Text.StringBuilder path, ref uint length);
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
}
