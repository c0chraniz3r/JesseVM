namespace JesseVM;

partial class LibraryWindow
{
    async Task CopyMachine(GuestViewModel? guest)
    {
        var restoring = guest == null;
        string from;
        Machine data;
        if (restoring)
        {
            var folder = await Folder(this);
            if (folder == null) return;
            from = folder;
            var json = Path.Combine(folder, "machine.json");
            if (!File.Exists(json)) throw new Exception("Choose a backup directory containing machine.json and system.qcow2.");
            data = JsonSerializer.Deserialize<Machine>(await File.ReadAllTextAsync(json)) ?? throw new Exception("Invalid backup.");
            data.Validate();
            data = data with { Name = data.Name.Length > 68 ? "Restored machine" : data.Name + " (restored)", Last = null, Media = "", Forward = 0, Guest = 0 };
        }
        else
        {
            from = guest!.Dir;
            data = guest.Data;
        }
        var to = restoring ? engine.Library : Path.Combine(root, "backups");
        var dest = Path.Combine(to, Guid.NewGuid().ToString("N"));
        if (!await Notice(this, restoring ? "Restore an independent copy?" : "Back up " + data.Name + "?",
            "Copy the disk, snapshots and settings to\n" + dest + "\n\nExternal installation media is excluded. Restoring clears external media and forwarded ports.", restoring ? "Restore" : "Back up")) return;
        await Work(restoring ? "Restore" : "Backup", async () =>
        {
            using var guard = restoring ? null : Engine.Lock(from);
            var file = Engine.Disk(from);
            Directory.CreateDirectory(dest);
            await using (var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, true))
            {
                Engine.Check(file);
                if (new DriveInfo(Path.GetPathRoot(dest)!).AvailableFreeSpace < source.Length)
                    throw new Exception("Not enough storage for a complete copy.");
                await using var target = new FileStream(Engine.Disk(dest), FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true);
                await source.CopyToAsync(target);
            }
            await engine.Img("check", "-f", "qcow2", Engine.Disk(dest));
            Engine.Save(Path.Combine(dest, "machine.json"), data);
            if (restoring) { selected = new(dest, data); library.Add(selected); }
            else guest!.Detail = "Backup saved to " + dest;
        });
    }
}
