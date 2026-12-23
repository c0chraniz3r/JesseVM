namespace JesseVM;

record Plan(Machine Data, bool Start, bool Full);

class Wizard : Window
{
    static readonly string[] Systems = ["Windows 11","Windows 10","Windows 8.1","Windows 8","Windows 7",
        "Windows Vista","Windows XP","Windows 2000","Windows NT","Windows ME","Windows 98","Windows 95",
        "Windows 3.1","MS-DOS","FreeDOS","Ubuntu","Debian","Fedora","Linux Mint","Arch Linux","openSUSE",
        "Other Linux","FreeBSD","OpenBSD","NetBSD","Haiku","Other"];
    public Wizard(Engine engine, Machine? current, string import)
    {
        bool edit = current != null;
        var m = current ?? new Machine(import == "" ? "" : Path.GetFileNameWithoutExtension(import),
            import == "" ? "Ubuntu" : "Other", "x64", 2048, 2, 32);
        Title = edit ? "Machine settings" : import == "" ? "New virtual machine" : "Import a disk";
        Icon = Logo(); Width = 615; Height = 720; MinWidth = 520; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var name = new TextBox { Text = m.Name, MaxLength = 80, Watermark = "e.g. Studio Linux" };
        var os = Choice(Systems, m.OS);
        var arch = Choice(["x64", "x86"], m.Arch);
        var group = new TextBox { Text = m.Folder, Watermark = "Optional library group" };
        var notes = new TextBox { Text = m.Notes, AcceptsReturn = true, MaxHeight = 88 };
        var media = new TextBox { Text = m.Media, Watermark = "Optional ISO, IMG or IMA" };
        var first = new CheckBox { Content = "Boot from this image on start", IsChecked = m.BootMedia };
        var start = new CheckBox { Content = "Start virtual machine after creation.", IsChecked = false, IsVisible = !edit };
        var full = new CheckBox { Content = "Reserve all disk space now", IsVisible = !edit && import == "" };
        var nat = new CheckBox { Content = "Enable NAT networking", IsChecked = m.Nat };
        var mode = Choice(["Automatic", "Hardware", "Software"], m.Mode);
        NumericUpDown Num(int v, int min, int max) => new() { Minimum = min, Maximum = max, Value = v, FormatString = "0", Increment = 1 };
        var ram = Num(m.Ram, 4, 1048576); var cpu = Num(m.Cores, 1, 256); var size = Num(m.Size, 1, 65536);
        var host = Num(m.Forward, 0, 65535); var guest = Num(m.Guest, 0, 65535);
        Control Range(string label, NumericUpDown n, int max)
        {
            var slider = new Slider { Minimum = (double)n.Minimum, Maximum = max, Value = (double)n.Value!, TickFrequency = 1, IsSnapToTickEnabled = true };
            slider.ValueChanged += (_, _) => { if (slider.IsPointerOver || slider.IsKeyboardFocusWithin) n.Value = (decimal)Math.Round(slider.Value); };
            n.ValueChanged += (_, _) => slider.Value = (double)(n.Value ?? n.Minimum);
            return Field(label, Split(slider, n, "*,130"));
        }
        var hint = T("", 13, false, .8);
        void Preset(bool set)
        {
            var i = os.SelectedIndex;
            var (r, c, d) = i switch
            {
                0 => (4096, 2, 80),
                1 or 2 or 3 => (4096, 2, 64),
                6 => (512, 1, 12),
                7 or 8 => (128, 1, 4),
                >= 9 and <= 11 => (64, 1, 2),
                >= 12 and <= 14 => (16, 1, 1),
                _ => (2048, 2, 32)
            };
            hint.Text = $"Suggested   {r} MB  /  {c} cores  /  {d} GiB\n" +
                (i == 0 ? "Windows 11 requirements include TPM and UEFI, unavailable here." : i >= 7 && i <= 14 ?
                "Legacy BIOS and IDE. Timing-sensitive programs may behave differently." : "Presets are starting points. Compatibility varies.");
            if (!set) return;
            ram.Value = r; cpu.Value = c; size.Value = d; arch.SelectedItem = i >= 5 && i <= 14 ? "x86" : "x64";
            mode.SelectedItem = i >= 6 && i <= 14 ? "Software" : "Automatic";
        }
        Preset(false);
        os.SelectionChanged += (_, _) => Preset(!edit);
        var suggestion = T("");
        void Suggest()
        {
            var s = Path.GetFileNameWithoutExtension(media.Text ?? "");
            var match = Systems.FirstOrDefault(x => s.Contains(x.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
            suggestion.Text = match == null ? "" : "Filename suggests " + match + ". Check the selected preset.";
        }
        media.TextChanged += (_, _) => Suggest();
        DragDrop.SetAllowDrop(media, true);
        media.AddHandler(DragDrop.DragOverEvent, (_, e) => { e.DragEffects = DragDropEffects.Copy; e.Handled = true; });
        media.AddHandler(DragDrop.DropEvent, (_, e) => { media.Text = e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath(); e.Handled = true; });
        var browse = B("Browse…", async () => media.Text = await Pick(this, "Installation media", "iso", "img", "ima") ?? media.Text);
        var summary = T("", 15);
        var pages = new List<Control>{
            Stack(Field("Machine name",name),Field("Operating system preset",os),Field("Processor",arch),
                Field("Folder",group),Field("Description",notes),hint),
            Stack(T("Choose a local installer, drop an image into the box, or leave it blank."),Split(media,browse),first,suggestion,
              T(import==""?"The image stays in its original location. Clear this field after installation to detach it.":
              "Import copies this disk to a new QCOW2 file. Only disk contents transfer. Recheck drivers and boot mode.\n"+import)),
            Stack(Range("Memory · MB",ram,Math.Max(512,(int)(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes>>20))),
                Range("Virtual processors",cpu,Math.Max(2,Environment.ProcessorCount)),
                Field("Acceleration",mode),T("Automatic tries WHPX when available. Software emulation is slower and works on more hosts.",13,false,.8)),
            Stack(T(edit||import!=""?"Managed QCOW2 disk":"Dynamically allocated QCOW2 on IDE",16,true),
                edit||import!=""?T(edit?$"{m.Size} GiB":"Capacity follows the source disk."):Range("Capacity · GiB",size,512),
                full,T(engine.Library,12,false,.75),nat,T("Optional TCP forwarding · localhost only. Leave both at zero to disable."),
                Split(Field("Host port",host),Field("Guest port",guest),"*,*")),
            Stack(summary,start)
        };
        string[] titles = ["Identity", "Installation media", "Hardware", "Disk & network", "Review"];
        var title = T("", 25, true); var step = T("", 12, true, .65); var error = T(""); error.Foreground = Brush.Parse("#db684a");
        var panel = new ContentControl();
        int index = 0;
        Machine Read()
        {
            int Val(NumericUpDown n) => n.Value is decimal v && v == Math.Truncate(v) ? (int)v : throw new Exception("Enter whole numbers.");
            var path = media.Text?.Trim() ?? "";
            if (path != "")
            {
                path = engine.Resolve(path);
                if (!File.Exists(path) || Path.GetExtension(path).ToLowerInvariant() is not (".iso" or ".ima" or ".img"))
                    throw new Exception("Choose an existing ISO, IMG or IMA file, or clear the media field.");
                path = engine.Stored(path);
            }
            var value = m with
            {
                Name = name.Text?.Trim() ?? "",
                OS = (string)os.SelectedItem!,
                Arch = (string)arch.SelectedItem!,
                Ram = Val(ram),
                Cores = Val(cpu),
                Size = Val(size),
                Media = path,
                Mode = (string)mode.SelectedItem!,
                Nat = nat.IsChecked == true,
                Notes = notes.Text ?? "",
                Folder = group.Text ?? "",
                BootMedia = first.IsChecked == true,
                Forward = Val(host),
                Guest = Val(guest)
            };
            value.Validate(); return value;
        }
        Button back = null!, next = null!; back = B("Back", () => { index--; ShowPage(); return Task.CompletedTask; });
        next = B("Continue", async () =>
        {
            try
            {
                if (index == 0 && string.IsNullOrWhiteSpace(name.Text)) { name.Focus(); throw new Exception("Enter a machine name."); }
                if (index == 2 && (ram.Value > GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1048576 * .75m || cpu.Value > Environment.ProcessorCount)
                   && !await Notice(this, "High resource allocation", "This may leave too little memory or CPU time for Windows.", "Continue")) return;
                if (index >= 3)
                {
                    var v = Read();
                    if (index == 4) { Close(new Plan(v, start.IsChecked == true, full.IsChecked == true)); return; }
                    summary.Text = $"{v.Name}   ·   {v.OS}   ·   {v.Arch}\n\n{v.Ram} MB RAM   ·   {v.Cores} CPU   ·   {v.Mode}\n\n" +
                        (import == "" ? $"{v.Size} GiB QCOW2" : import) + "\n\n" + (v.Media == "" ? "No installation media" : v.Media) + "\n\n" +
                        (v.Nat ? "NAT" : "Disconnected") + (v.Nat && v.Forward > 0 ? $"   localhost:{v.Forward} → {v.Guest}" : "");
                }
                index++; ShowPage();
            }
            catch (Exception ex) { error.Text = ex.Message; }
        }, true);
        void ShowPage()
        {
            step.Text = $"{Title.ToUpperInvariant()}    /    {index + 1} OF 5";
            title.Text = titles[index]; panel.Content = pages[index]; back.IsEnabled = index > 0;
            next.Content = index == 4 ? edit ? "Save changes" : import == "" ? "Create machine" : "Import disk" : "Continue"; error.Text = "";
        }
        ShowPage();
        Content = Body(Stack(step, title, panel, error, Split(back, next)));
    }
}
