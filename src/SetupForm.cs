using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

class Option
{
    public readonly string Value, Label, Info;
    public Option(string value, string label, string info) { Value = value; Label = label; Info = info; }
}

class Question
{
    public readonly string Key, Title, Hint;
    public readonly List<Option> Options;
    public Question(string key, string title, string hint, params Option[] options) { Key = key; Title = title; Hint = hint; Options = options.ToList(); }

    public static List<Question> All()
    {
        return new List<Question>
        {
            new Question("Language", "Język", "W tym języku Claude odpowiada i rozumie dyktowanie.",
                new Option("polish", "Polski", ""),
                new Option("english", "English", ""),
                new Option("german", "Deutsch", ""),
                new Option("spanish", "Español", ""),
                new Option("french", "Français", "")),
            new Question("Model", "Model", "Zmienisz go w każdej chwili poleceniem /model.",
                new Option("default", "Domyślny (polecany)", "Zawsze aktualny model zalecany dla Twojego konta"),
                new Option("opus", "Opus", "Do trudniejszych, wieloetapowych zadań"),
                new Option("sonnet", "Sonnet", "Do lżejszych, dobrze opisanych zadań"),
                new Option("haiku", "Haiku", "Szybki, do prostych zadań"),
                new Option("opusplan", "Opus + Sonnet", "Opus planuje, Sonnet wykonuje"),
                new Option("fable", "Fable", "Do najtrudniejszych zadań; może być płatny poza abonamentem")),
            new Question("Voice", "Dyktowanie głosem", "Nagranie jest zamieniane na tekst na serwerach Anthropic.",
                new Option("hold", "Przytrzymaj spację", "Po puszczeniu sprawdzasz tekst i naciskasz Enter"),
                new Option("hold-send", "Przytrzymaj spację i wyślij", "Po puszczeniu tekst wysyła się sam"),
                new Option("tap", "Naciśnij spację", "Pierwsze naciśnięcie zaczyna, drugie kończy i wysyła"),
                new Option("off", "Wyłączone", "")),
            new Question("Mode", "Tryb pracy", "Ile Claude może zrobić sam. Przełączysz to przez Shift+Tab.",
                new Option("auto", "Automatyczny", "Działa bez pytania, a ryzykowne działania ocenia osobne zabezpieczenie"),
                new Option("acceptEdits", "Edycja bez pytania", "Pliki zmienia sam, o inne polecenia pyta"),
                new Option("default", "Pytaj", "Pyta przed zmianami i poleceniami"),
                new Option("plan", "Najpierw plan", "Czyta i proponuje plan, zanim coś zmieni"),
                new Option(Core.FullAccess, "Pełny dostęp", "O nic nie pyta. Działa tylko w oknach otwartych z menu folderu")),
            new Question("Theme", "Wygląd", "Kolory tekstu w terminalu.",
                new Option("dark", "Ciemny", ""),
                new Option("light", "Jasny", ""),
                new Option("dark-daltonized", "Ciemny dla daltonistów", ""),
                new Option("light-daltonized", "Jasny dla daltonistów", "")),
            new Question("Trust", "Zaufanie do folderów", "Pliki w zaufanym folderze mogą same uruchamiać polecenia.",
                new Option("1", "Ufaj folderowi, w którym klikam", "Bez pytania. Nie klikaj w pobranych, nieznanych projektach"),
                new Option("0", "Pytaj w każdym nowym folderze", "Bezpieczniejsze, jeśli często pobierasz cudze projekty")),
        };
    }
}

class SetupForm : Form
{
    static readonly Color Back = Color.FromArgb(31, 30, 29), Fore = Color.FromArgb(240, 238, 230), Muted = Color.FromArgb(160, 157, 148),
        Accent = Color.FromArgb(217, 119, 87), Good = Color.FromArgb(130, 190, 120), Bad = Color.FromArgb(230, 100, 90);
    static readonly string[] Names = { "Terminal Noctty", "PowerShell 7", "Claude Code", "Twoje ustawienia", "Menu w folderach", "Logowanie do Claude" };

    readonly Panel status = new Panel(), wizard = new Panel();
    readonly Label[] states = new Label[Names.Length];
    readonly Label message;
    readonly Button next, second, close;
    readonly List<Question> questions = Question.All();
    readonly Dictionary<string, string> answers = Core.CurrentAnswers();
    int page = -1; // -1 = ekran główny
    bool busy;

    public SetupForm()
    {
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "PrawoKlik dla Claude Code";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(480, 440);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Back; ForeColor = Fore;
        Font = new Font("Segoe UI", 10);

        status.Bounds = wizard.Bounds = new Rectangle(0, 0, 480, 376);
        wizard.Visible = false;
        Controls.Add(status);
        Controls.Add(wizard);

        Put(status, "PrawoKlik dla Claude Code", 24, 18, 430, 38, Fore, 18);
        Put(status, "pod prawym przyciskiem myszy w każdym folderze", 26, 56, 430, 24, Muted);
        for (int i = 0; i < Names.Length; i++)
        {
            Put(status, Names[i], 26, 98 + i * 30, 200, 24, Fore);
            states[i] = Put(status, "", 230, 98 + i * 30, 224, 24, Muted);
            states[i].TextAlign = ContentAlignment.TopRight;
        }
        message = Put(status, "", 26, 290, 428, 76, Muted);

        next = MakeButton(26, Accent, Color.White);
        second = MakeButton(171, Color.FromArgb(55, 53, 50), Fore);
        close = MakeButton(316, Color.FromArgb(55, 53, 50), Fore);
        close.Text = "Zamknij";
        close.Click += (s, e) => Close();
        next.Click += async (s, e) => { if (page == questions.Count - 1) await InstallAll(); else Open(page + 1); };
        second.Click += (s, e) => { if (page >= 0) Open(page - 1); else if (Program.AskUninstall(this)) Close(); };
        AcceptButton = next;
        Shown += async (s, e) => await Check();
        FormClosing += (s, e) => { if (busy) e.Cancel = true; };

        // Wartości spoza listy (np. konkretny numer modelu) pokazujemy jako osobną pozycję, zamiast je gubić.
        foreach (var q in questions)
        {
            string now;
            if (answers.TryGetValue(q.Key, out now) && !q.Options.Any(o => o.Value.Equals(now, StringComparison.OrdinalIgnoreCase)))
            {
                q.Options.Insert(0, new Option("keep", "Zostaw obecne: " + now, ""));
                answers[q.Key] = "keep";
            }
            else answers[q.Key] = now == null ? q.Options[0].Value : q.Options.First(o => o.Value.Equals(now, StringComparison.OrdinalIgnoreCase)).Value;
        }
    }

    static Label Put(Control parent, string text, int x, int y, int w, int h, Color color, float size = 0)
    {
        var l = new Label { Text = text, Bounds = new Rectangle(x, y, w, h), ForeColor = color, UseMnemonic = false };
        if (size > 0) l.Font = new Font("Segoe UI Semibold", size);
        parent.Controls.Add(l);
        return l;
    }

    Button MakeButton(int x, Color back, Color fore)
    {
        var b = new Button { Bounds = new Rectangle(x, 384, 138, 38), FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore };
        b.FlatAppearance.BorderSize = 0;
        Controls.Add(b);
        return b;
    }

    void Open(int index)
    {
        page = index;
        status.Visible = page < 0;
        wizard.Visible = page >= 0;
        if (page >= 0) ShowQuestion(questions[page]);
        UpdateButtons();
    }

    void ShowQuestion(Question q)
    {
        float k = CurrentAutoScaleDimensions.Width / 96f; // kontrolki dodane po starcie nie skalują się same
        wizard.SuspendLayout();
        foreach (var c in wizard.Controls.Cast<Control>().ToArray()) c.Dispose();
        Put(wizard, "Krok " + (page + 1) + " z " + questions.Count, 26, 16, 428, 20, Muted);
        Put(wizard, q.Title, 24, 36, 430, 34, Fore, 16);
        Put(wizard, q.Hint, 26, 72, 440, 22, Muted);
        int y = 104;
        foreach (var o in q.Options)
        {
            var option = o;
            var radio = new RadioButton { Text = o.Label, Bounds = new Rectangle(28, y, 430, 24), Checked = answers[q.Key] == o.Value, UseMnemonic = false };
            radio.CheckedChanged += (s, e) => { if (radio.Checked) answers[q.Key] = option.Value; };
            wizard.Controls.Add(radio);
            y += 24;
            if (o.Info != "")
            {
                var info = Put(wizard, o.Info, 46, y, 428, 18, Muted);
                info.Font = new Font("Segoe UI", 8.5f);
                info.Click += (s, e) => radio.Checked = true;
                y += 18;
            }
            y += 2;
        }
        if (k != 1) foreach (Control c in wizard.Controls) c.Bounds = new Rectangle((int)(c.Left * k), (int)(c.Top * k), (int)(c.Width * k), (int)(c.Height * k));
        wizard.ResumeLayout();
        var selected = wizard.Controls.OfType<RadioButton>().FirstOrDefault(r => r.Checked);
        if (selected != null) selected.Select();
    }

    void UpdateButtons()
    {
        bool home = page < 0, installed = Core.Installed;
        next.Text = !home ? (page == questions.Count - 1 ? "Zainstaluj" : "Dalej") : installed ? "Zmień ustawienia" : "Zaczynamy";
        second.Text = home ? "Odinstaluj" : "Wstecz";
        next.Enabled = !busy;
        second.Enabled = close.Enabled = !busy;
        second.Visible = !home || installed;
    }

    void Set(int i, string text, Color color)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => Set(i, text, color))); return; }
        states[i].Text = text; states[i].ForeColor = color;
    }

    async Task Check()
    {
        busy = true;
        UpdateButtons();
        bool claude = Core.FindClaude() != null, installed = Core.Installed;
        var have = new[] { Core.HasTerminal, Core.HasPwsh, claude, installed, installed };
        for (int i = 0; i < have.Length; i++) Set(i, have[i] ? "✓ gotowe" : i == 3 ? "do wybrania" : "do zainstalowania", have[i] ? Good : Accent);
        Set(5, "sprawdzanie…", Muted);
        try
        {
            bool logged = claude && await Task.Run(() => Core.LoggedIn());
            Set(5, logged ? "✓ zalogowano" : "wymagane", logged ? Good : Accent);
        }
        catch (Exception ex) { Set(5, "nie sprawdzono", Accent); message.Text = ex.Message; }
        if (!installed) message.Text = "Najpierw kilka krótkich pytań, potem wszystko zainstaluje się samo.";
        busy = false;
        UpdateButtons();
    }

    async Task InstallAll()
    {
        busy = true;
        Open(-1);
        message.ForeColor = Muted;
        message.Text = "";
        int step = 0;
        bool restart = false;
        try
        {
            var actions = new Action[]
            {
                () => Core.InstallTerminal(t => Set(0, t, Accent)),
                () => { if (!Core.HasPwsh) Core.InstallPwsh(t => Set(1, t, Accent)); },
                () => { if (Core.FindClaude() == null) Core.InstallClaude(); },
                () => Core.SaveSettings(answers),
                () => restart = Core.InstallMenu(answers["Trust"], answers["Mode"]),
                () =>
                {
                    if (!Core.LoggedIn()) { Set(5, "dokończ w przeglądarce…", Accent); Core.Login(); }
                    Core.FinishOnboarding();
                },
            };
            for (int i = 0; i < actions.Length; i++) Set(i, "czeka", Muted);
            for (; step < actions.Length; step++)
            {
                Set(step, "w toku…", Accent);
                await Task.Run(actions[step]);
                Set(step, step == 5 ? "✓ zalogowano" : "✓ gotowe", Good);
            }
            if (restart && MessageBox.Show(this, "Eksplorator nadal używa poprzedniej wersji menu. Zrestartować go teraz?\nZamknie to otwarte okna folderów.",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) await Task.Run(() => Core.RestartExplorer());
            message.ForeColor = Fore;
            message.Text = "Gotowe. Wejdź do dowolnego folderu, kliknij prawym przyciskiem puste miejsce i wybierz „Claude Code”.";
        }
        catch (Exception ex)
        {
            Set(step, "✕ błąd", Bad);
            message.ForeColor = Bad;
            message.Text = ex.Message;
        }
        busy = false;
        UpdateButtons();
        Activate();
    }
}

static class Program
{
    public static bool AskUninstall(IWin32Window owner)
    {
        var r = MessageBox.Show(owner,
            "Usunąć „Claude Code” z menu folderów?\n" + "PowerShell i Claude Code zostaną. Zniknie tylko terminal Noctty dodany przez ten instalator,\nwięc najpierw zamknij otwarte w nim okna Claude Code.\n\n" +
            "Tak – usuń i zrestartuj Eksplorator (zamknie otwarte okna folderów)\n" +
            "Nie – usuń bez restartu (plik biblioteki może zostać na dysku)",
            "PrawoKlik dla Claude Code", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        Core.Uninstall(r == DialogResult.Yes);
        return true;
    }

    [STAThread]
    static void Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Core.UseSavedConfigDir();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Contains("/uninstall")) AskUninstall(null);
        else Application.Run(new SetupForm());
    }
}
