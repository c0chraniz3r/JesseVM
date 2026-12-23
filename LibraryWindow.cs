using Avalonia.Threading;
namespace JesseVM;

record Preferences(string Theme = "System", string EnginePath = "qemu");
partial class LibraryWindow : Window
{
    readonly string root = AppContext.BaseDirectory;
    string Config => Path.Combine(root, "config", "preferences.json");
    Preferences prefs = new();
    Engine engine = null!;
    readonly List<GuestViewModel> library = [];
    GuestViewModel? selected;
    readonly StackPanel list = Stack();
    readonly TextBox search = new() { Watermark = "Search machines" };
    readonly ComboBox sort = Choice(["Favorites first", "Name", "Last launched", "Folder"], "Favorites first");
    readonly ContentControl detail = new();
    readonly TextBlock status = T("", 13, false, .8);
    readonly TextBlock count = T("", 13, true, .75);
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    bool busy, polling;
    bool Active => library.Any(x => x.Live != null);
    public LibraryWindow()
    {
        Title = "JesseVM"; Icon = Logo(); Width = 1120; Height = 760; MinWidth = 945; MinHeight = 610;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Config)!);
            if (File.Exists(Config)) prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Config)) ?? new();
        }
        catch { status.Text = "Unable to read preferences. Using defaults."; }
        engine = new(root, Path.GetFullPath(prefs.EnginePath, root));
        ApplyAppearance();
        var brand = Row(new Image
        {
            Width = 38,
            Height = 38,
            Source = new Avalonia.Media.Imaging.Bitmap(
            Avalonia.Platform.AssetLoader.Open(new Uri("avares://JesseVM/assets/JesseVM.png")))
        }, T("JesseVM", 23, true));
        var header = Split(brand, Row(B("Restore", () => CopyMachine(null)), B("Engine", EnginePanel), B("About", About), B("Import", Import), B("＋  New", () => Setup(), true)));
        var left = new DockPanel { Margin = new Thickness(0, 0, 22, 0) };
        var filters = Stack(count, search, sort); filters.Margin = new Thickness(0, 0, 0, 14);
        DockPanel.SetDock(filters, Dock.Top); left.Children.Add(filters); left.Children.Add(new ScrollViewer { Content = list });
        var layout = new DockPanel { Margin = new Thickness(24) };
        header.Margin = new Thickness(0, 0, 0, 24); DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header);
        status.Margin = new Thickness(0, 16, 0, 0); DockPanel.SetDock(status, Dock.Bottom); layout.Children.Add(status);
        layout.Children.Add(Split(left, new ScrollViewer { Content = detail }, "302,*"));
        Content = layout;
        search.TextChanged += (_, _) => Draw(); sort.SelectionChanged += (_, _) => Draw();
        KeyDown += async (_, k) =>
        {
            if (busy || !IsEnabled) return;
            var v = selected;
            try
            {
                if (k.KeyModifiers == KeyModifiers.Control)
                {
                    if (k.Key == Key.N) await Setup();
                    if (k.Key == Key.I) await Import();
                    if (k.Key == Key.Enter && v != null && v.Live == null) await Start(v);
                    if (k.Key == Key.P && v?.Live != null) await Pause(v);
                }
                else if (k.Key == Key.F5 && !Active) Load();
                else if (v != null && v.Live == null)
                {
                    if (k.Key == Key.F2) await Setup(v);
                    if (k.Key == Key.Delete && !search.IsFocused) await Remove(v);
                    if (k.Key == Key.S && k.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)) await Snapshots(v);
                }
            }
            catch (Exception ex) { await Notice(this, "Unable to complete action", ex.Message); }
        };
        Closing += (_, ev) => { if (Active || busy) { ev.Cancel = true; status.Text = "Finish disk operations and power off all guests before closing JesseVM."; } };
        timer.Tick += async (_, _) => await Poll();
        Opened += async (_, _) =>
        {
            Load(); timer.Start();
            try
            {
                var ver = await Engine.Run(engine.SystemTool("x64"), "-version");
                if (status.Text == "") status.Text = ver.Split('\n')[0] + "    ·    " + (Engine.Whpx() ? "WHPX detected" : "Software emulation available");
            }
            catch (Exception e) { status.Text = e.Message; }
        };
    }
    void ApplyAppearance() => RequestedThemeVariant = prefs.Theme switch { "Dark" => ThemeVariant.Dark, "Light" => ThemeVariant.Light, _ => ThemeVariant.Default };
    void Load(string? target = null)
    {
        if (Active) return;
        target ??= selected?.Dir;
        library.Clear();
        try
        {
            Directory.CreateDirectory(engine.Library);
            foreach (var dir in Directory.GetDirectories(engine.Library))
            {
                var file = Path.Combine(dir, "machine.json");
                if (!File.Exists(file)) continue;
                try
                {
                    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) throw new Exception("Linked folder");
                    var m = JsonSerializer.Deserialize<Machine>(File.ReadAllText(file))!;
                    m.Validate(); library.Add(new(dir, m));
                }
                catch (Exception ex) { status.Text = "Skipped invalid configuration • " + file; engine.Log(file + " " + ex.Message); }
            }
        }
        catch (Exception e) { status.Text = "Extract JesseVM to a writable directory. " + e.Message; }
        selected = library.Find(x => x.Dir == target) ?? library.FirstOrDefault(); Draw();
    }
    void Draw()
    {
        count.Text = $"LIBRARY    /    {library.Count}";
        list.Children.Clear();
        var items = library.Where(x => (x.Data.Name + " " + x.Data.OS + " " + x.Data.Folder).Contains(search.Text ?? "", StringComparison.OrdinalIgnoreCase));
        var sorted = sort.SelectedIndex switch
        {
            2 => items.OrderByDescending(x => x.Data.Last),
            3 => items.OrderBy(x => x.Data.Folder),
            1 => items.OrderBy(x => x.Data.Name),
            _ => items.OrderByDescending(x => x.Data.Star)
        };
        foreach (var x in sorted.ThenBy(x => x.Data.Name))
        {
            var btn = B("", () => { selected = x; Draw(); return Task.CompletedTask; }, selected == x, true, x.Data.Name);
            btn.HorizontalAlignment = HorizontalAlignment.Stretch;
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            btn.Content = Stack(T((x.Data.Star ? "★  " : "") + x.Data.Name, 16, true), T(x.State + "   /   " + x.Data.OS, 13), T(x.Specs, 12, false, .85),
                T((x.Data.Folder == "" ? "" : x.Data.Folder + "  ·  ") + (x.Data.Last?.ToLocalTime().ToString("g") ?? "Never launched"), 12, false, .75));
            list.Children.Add(btn);
        }
        if (selected is not { } v)
        {
            var intro = Stack(T("YOUR FIRST MACHINE", 12, true, .7), T("Welcome to JesseVM", 31, true),
                T("A simpler way to experience virtualization.", 17),
                T("Create a computer from an installation image or bring an existing virtual disk. Your machines stay on this drive."),
                Row(B("＋  Create a machine", () => Setup(), true), B("Import a disk", Import)));
            detail.Content = Stack(Card(intro, 32), Card(Stack(T("Before you begin", 17, true),
                T("Have an ISO or bootable floppy image ready. Choose Software for older guests. You can change memory and processors later in Settings."))));
            return;
        }
        var m = v.Data;
        bool off = v.Live == null;
        var actions = new WrapPanel();
        void Add(string label, Func<Task> run, bool enabled = true, bool primary = false)
        {
            var b = B(label, run, primary, enabled); b.Margin = new Thickness(0, 0, 7, 7); actions.Children.Add(b);
        }
        Add("▶  Start", () => Start(v), off, true);
        Add(v.State == "Paused" ? "Resume" : "Pause", () => Pause(v), !off);
        Add("Stop", () => Stop(v), !off);
        Add("Settings", () => Setup(v), off);
        Add("Snapshots", () => Snapshots(v), off);
        Add("Clone", () => Clone(v), off);
        Add("Delete", () => Remove(v), off);
        if (!off)
        {
            Add("Restart", async () => { if (await Notice(this, "Restart now?", "Unsaved work will be lost.", "Restart")) await v.Live!.Command("system_reset"); });
            Add("Ctrl + Alt + Del", async () => await v.Live!.Command("send-key", new { keys = new[] { "ctrl", "alt", "delete" }.Select(x => new { type = "qcode", data = x }) }));
            Add("Mount ISO", async () => { var path = await Pick(this, "Mount ISO", "iso"); if (path != null) await v.Live!.Command("blockdev-change-medium", new { id = "install", filename = path, format = "raw" }); });
            Add("Eject ISO", async () => await v.Live!.Command("eject", new { id = "install" }));
        }
        else { Add("Inspect disk", () => Inspect(v)); Add("Back up", () => CopyMachine(v)); }
        Control Line(string label, string value) => Split(T(label, 14, true, .7), T(value), "136,*");
        detail.Content = Stack(Card(Stack(Split(T(v.Symbol + "   " + m.Name, 25, true), B(m.Star ? "★ Favorite" : "☆ Favorite", () =>
        {
            v.Save(m with { Star = !m.Star }); Draw(); return Task.CompletedTask;
        })), T(v.State + "   ·   " + m.OS + "   ·   " + m.Arch, 16),
            actions)), Card(Stack(T("Configuration", 18, true), Line("System", v.Specs), Line("Processor", m.Mode + "   ·   PC / BIOS"),
            Line("Display", "Standard VGA   ·   QEMU SDL"), Line("Network", m.Nat ? "NAT" + (m.Forward == 0 ? "" : $"   ·   localhost:{m.Forward} → {m.Guest}") : "Disconnected"),
            Line("Storage", "IDE   ·   QCOW2   ·   " + Engine.Disk(v.Dir)), Line("Installer", m.Media == "" ? "None" : m.Media),
            Line("Audio / USB", "No sound card or host passthrough"), Line("Description", m.Notes == "" ? "—" : m.Notes))),
            Card(Stack(T("Activity", 17, true), T("Last launch   ·   " + (m.Last?.ToLocalTime().ToString("f") ?? "Never")), T(v.Detail))));
    }
    async Task Work(string task, Func<Task> action)
    {
        if (busy) return;
        busy = true; ContentControl view = (ContentControl)this;
        var layout = (Control)view.Content!; layout.IsEnabled = false; status.Text = task + "…";
        try { await action(); status.Text = task + " completed."; }
        catch (Exception ex) { status.Text = task + " failed. " + ex.Message.Split('\n')[0]; engine.Log(ex.Message); throw; }
        finally { layout.IsEnabled = true; busy = false; Draw(); }
    }
    async Task Import()
    {
        var path = await Pick(this, "Standalone disk", "qcow2", "vdi", "vhd", "vhdx", "raw", "img");
        if (path != null) await Setup(null, path);
    }
    async Task Setup(GuestViewModel? v = null, string source = "")
    {
        var plan = await new Wizard(engine, v?.Data, source).ShowDialog<Plan?>(this);
        if (plan == null) return;
        await Work(v != null ? "Save settings" : "Create machine", async () =>
        {
            if (v != null) { using var guard = Engine.Lock(v.Dir); v.Save(plan.Data); }
            else
            {
                var dir = await engine.Create(plan.Data, source, plan.Full);
                selected = new(dir, JsonSerializer.Deserialize<Machine>(File.ReadAllText(Path.Combine(dir, "machine.json")))!);
                library.Add(selected); search.Text = "";
            }
        });
        if (plan.Start) await Start(selected!);
    }
    async Task Clone(GuestViewModel v)
    {
        var wizard = new Wizard(engine, v.Data with { Name = v.Data.Name + " copy", Last = null, Star = false, Forward = 0, Guest = 0 }, "") { Title = "Clone machine" };
        var plan = await wizard.ShowDialog<Plan?>(this);
        if (plan == null) return;
        await Work("Clone disk", async () =>
        {
            using var guard = Engine.Lock(v.Dir);
            var dir = await engine.Create(plan.Data, Engine.Disk(v.Dir));
            selected = new(dir, plan.Data); library.Add(selected);
        });
    }
    async Task Remove(GuestViewModel v)
    {
        if (!await Notice(this, "Remove " + v.Data.Name + "?", "Move the entire machine to the local Trash folder? Disk space stays allocated until you empty that folder manually.", "Move to Trash")) return;
        using (Engine.Lock(v.Dir)) { }
        var trash = Directory.CreateDirectory(Path.Combine(root, "Trash"));
        Directory.Move(v.Dir, Path.Combine(trash.FullName, Path.GetFileName(v.Dir)));
        library.Remove(v); selected = library.FirstOrDefault(); Draw();
    }
}
