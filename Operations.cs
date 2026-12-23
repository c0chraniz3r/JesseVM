namespace JesseVM;

partial class LibraryWindow
{
    async Task Start(GuestViewModel v, bool software = false)
    {
        if (v.Live != null || busy) return;
        var m = v.Data;
        bool hardware = !software && (m.Mode == "Hardware" || (m.Mode == "Automatic" && Engine.Whpx()));
        try
        {
            await Work("Launch", async () =>
            {
                v.State = "Starting"; Draw();
                if (hardware && !(await Engine.Run(engine.SystemTool(m.Arch), "-accel", "help")).Contains("whpx"))
                    throw new Exception("This engine does not support WHPX.");
                var session = new Session(engine, m, v.Dir, hardware);
                try
                {
                    await session.Connect();
                    var state = await session.Status();
                    v.State = state == "running" ? "Running" : state;
                    v.Detail = hardware ? "WHPX hardware acceleration" : "TCG software emulation";
                    v.Live = session;
                }
                catch { session.Dispose(); throw; }
                try { v.Save(m with { Last = DateTime.UtcNow }); }
                catch { v.Detail += " · Could not save launch date."; }
                engine.Log(v.Data.Name + " started " + v.Detail);
            });
        }
        catch (Exception ex)
        {
            v.State = "Error"; v.Detail = ex.Message; Draw();
            if (hardware && await Notice(this, "Hardware launch failed", "Check Windows Hypervisor Platform and the disk paths. Retry this launch with slower software emulation?\n\n" + ex.Message, "Use software")) await Start(v, true);
            else if (!hardware) throw;
        }
    }
    async Task Pause(GuestViewModel v)
    {
        if (v.Live is not { } s) return;
        var resume = await s.Status() == "paused";
        await s.Command(resume ? "cont" : "stop");
        v.State = resume ? "Running" : "Paused"; Draw();
    }
    async Task Stop(GuestViewModel v)
    {
        var w = Dialog("Power controls", 480, 310);
        w.Content = Body(Stack(T("Stop " + v.Data.Name, 21, true), T("Ask the guest to shut down safely. A paused guest must resume first. Force power off can damage files."),
            B("Request shutdown", () => { w.Close(1); return Task.CompletedTask; }, true),
            B("Force power off…", () => { w.Close(2); return Task.CompletedTask; })));
        var result = await w.ShowDialog<int>(this);
        if (result == 1 && v.Live is { } s)
        {
            if (await s.Status() == "paused") await s.Command("cont");
            await s.Command("system_powerdown"); v.State = "Shutdown requested"; Draw();
        }
        if (result == 2 && await Notice(this, "Force power off?", "The virtual computer will lose unsaved data.", "Power off") && v.Live is { } live)
        {
            try { await live.Command("quit"); } catch { live.Kill(); }
        }
    }
    async Task Poll()
    {
        if (polling || busy) return;
        polling = true;
        try
        {
            foreach (var v in library.ToArray())
            {
                if (v.Live is not { } s) continue;
                var old = v.State;
                try
                {
                    if (s.Exited)
                    {
                        var err = await s.Errors;
                        v.State = s.ExitCode == 0 ? "Powered off" : "Error";
                        v.Detail = DateTime.Now.ToString("t") + "   ·   " + v.State + "\n" + err;
                        engine.Log(v.Data.Name + " " + v.Detail);
                        v.Live = null; s.Dispose();
                    }
                    else
                    {
                        v.State = (await s.Status()) switch
                        {
                            "running" when old == "Shutdown requested" => old,
                            "running" => "Running",
                            "paused" => "Paused",
                            "shutdown" => "Shutting down",
                            var other => other
                        };
                    }
                }
                catch (Exception e) { v.State = "Control unavailable"; v.Detail = e.Message; }
                if (v.State != old) Draw();
            }
        }
        finally { polling = false; }
    }
    async Task Inspect(GuestViewModel v)
    {
        using var guard = Engine.Lock(v.Dir);
        var file = Engine.Disk(v.Dir); Engine.Check(file);
        var text = await engine.Img("info", "-f", "qcow2", file);
        await Notice(this, "Disk information", text);
    }
    async Task Snapshots(GuestViewModel v)
    {
        using var guard = Engine.Lock(v.Dir);
        var file = Engine.Disk(v.Dir); Engine.Check(file);
        var w = Dialog("Snapshots", 570, 520);
        var rows = Stack();
        async Task Reload()
        {
            using var data = JsonDocument.Parse(await engine.Img("info", "-f", "qcow2", "--output=json", file));
            rows.Children.Clear();
            if (!data.RootElement.TryGetProperty("snapshots", out var snaps)) { rows.Children.Add(T("No snapshots yet.")); return; }
            foreach (var snap in snaps.EnumerateArray())
            {
                var name = snap.GetProperty("name").GetString()!;
                var date = DateTimeOffset.FromUnixTimeSeconds(snap.GetProperty("date-sec").GetInt64()).LocalDateTime;
                var id = snap.GetProperty("id").GetString()!;
                async Task Change(bool restore)
                {
                    if (!await Notice(w, (restore ? "Restore " : "Delete ") + name + "?", restore ? "All changes since the snapshot will be discarded." : "This snapshot will be permanently removed.", "Confirm")) return;
                    await engine.Img("snapshot", restore ? "-a" : "-d", id, file); await Reload();
                }
                rows.Children.Add(Card(Split(Stack(T(name, 15, true), T(date.ToString("g"), 12)), Row(B("Restore", () => Change(true)), B("Delete", () => Change(false))))));
            }
        }
        await Reload();
        var entry = new TextBox { Watermark = "Snapshot name", MaxLength = 64 };
        w.Content = Body(Stack(T("Disk snapshots", 23, true), T("Snapshots share the virtual disk. Keep an independent backup."),
            Split(entry, B("Create", async () =>
            {
                var name = entry.Text?.Trim() ?? "";
                if (name.Length == 0 || !char.IsLetter(name[0]) || name.Any(char.IsControl)) throw new Exception("Start the snapshot name with a letter.");
                await engine.Img("snapshot", "-c", name, file); entry.Text = ""; await Reload();
            }, true)), rows));
        await w.ShowDialog(this);
    }
    async Task EnginePanel()
    {
        var w = Dialog("Engine & appearance", 600, 610);
        var path = new TextBox { Text = engine.Bin };
        var theme = Choice(["System", "Light", "Dark"], prefs.Theme);
        var report = T("Choose a trusted QEMU folder. It must contain both system executables, qemu-img and share/ with PC firmware.");
        async Task Probe()
        {
            var e = new Engine(root, path.Text ?? "");
            foreach (var file in new[] { "bios-256k.bin", "vgabios-stdvga.bin" })
                if (!File.Exists(Path.Combine(e.Bin, "share", file))) throw new Exception("Missing firmware " + file);
            await Engine.Run(e.SystemTool("x86"), "-version"); await e.Img("--version");
            var exe = e.SystemTool("x64");
            var lines = new List<string>();
            foreach (var flag in new[] { "-machine", "-cpu", "-device", "-display", "-accel" })
            {
                var output = await Engine.Run(exe, flag, "help");
                lines.Add(flag + "\n" + output);
            }
            var fileName = Path.Combine(root, "config", "capabilities.txt");
            await File.WriteAllLinesAsync(fileName, lines);
            report.Text = (await Engine.Run(exe, "-version")).Split('\n')[0] + "\n" + lines.Last() + "\nHost WHPX " + (Engine.Whpx() ? "available" : "unavailable") + "\nFull report saved in config/capabilities.txt";
        }
        w.Content = Body(Stack(T("Engine & appearance", 24, true), Field("Theme", theme), Field("QEMU directory", Split(path, B("Browse", async () => path.Text = await Folder(w) ?? path.Text))),
            report, Row(B("Check engine", Probe), B("Save", async () =>
            {
                if (path.Text != engine.Bin) await Probe();
                if (Active && path.Text != engine.Bin) throw new Exception("Power off all machines before changing engines.");
                var value = new Preferences((string)theme.SelectedItem!, engine.Stored(Path.GetFullPath(path.Text!)));
                Engine.Save(Config, value); prefs = value; ApplyAppearance(); engine = new(root, Path.GetFullPath(value.EnginePath, root)); w.Close();
            }, true))));
        await w.ShowDialog(this);
    }
    async Task About()
    {
        string ver;
        try { ver = (await Engine.Run(engine.SystemTool("x64"), "-version")).Split('\n')[0]; } catch { ver = "QEMU unavailable"; }
        await Notice(this, "JesseVM   /   0.1.0", "A simpler way to experience virtualization.\n\nCreated by Jesse Cochran\nPowered by QEMU.\nFree and open-source virtualization software.\n\nMake virtualization simple. Make emulation accessible.\n\n" + ver + "\n" + Environment.OSVersion + "   ·   " + Environment.ProcessorCount + " logical CPUs\nJesseVM · MIT   /   Avalonia · MIT   /   QEMU · GPL\nSee THIRD-PARTY.md for credits and licenses.");
    }
}
