using System.Diagnostics;
using System.Text.Json;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace JesseVM;

public record Machine(string Name, string OS, string Arch, int Ram, int Cores, int Size,
    string Media = "", string Mode = "Automatic", bool Nat = true, bool Star = false, DateTime? Last = null,
    string Notes = "", string Folder = "", bool BootMedia = true, int Forward = 0, int Guest = 0)
{
    public void Validate()
    {
        if (OS == null || Notes == null || Folder == null || Media == null || string.IsNullOrWhiteSpace(Name) || Name.Length > 80 || Name.Any(char.IsControl)
           || Arch is not ("x86" or "x64") || Mode is not ("Automatic" or "Software" or "Hardware")
           || Ram is < 4 or > 1048576 || Cores is < 1 or > 256 || Size is < 1 or > 65536
           || Forward is < 0 or > 65535 || Guest is < 0 or > 65535 || (Forward == 0) != (Guest == 0))
            throw new Exception("Check the name, hardware values and both TCP ports. Use 0 in both port fields to disable forwarding.");
    }
}

public class Engine(string root, string bin)
{
    public readonly string Root = Path.GetFullPath(root);
    public readonly string Bin = Path.GetFullPath(bin);
    public string Library => Path.Combine(Root, "virtual-machines");
    public string ImageTool => Path.Combine(Bin, "qemu-img.exe");
    public string SystemTool(string arch) => Path.Combine(Bin, arch == "x64" ? "qemu-system-x86_64.exe" : "qemu-system-i386.exe");
    public string Resolve(string path) => Path.GetFullPath(path, Root);
    public string Stored(string path)
    {
        var rel = Path.GetRelativePath(Root, path);
        return rel.StartsWith("..") ? path : rel;
    }
    public static void Save(string file, object value)
    {
        var tmp = file + "." + Guid.NewGuid() + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, file, true);
    }
    public void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(Root, "logs"));
            File.AppendAllText(Path.Combine(Root, "logs", "activity.jsonl"),
                JsonSerializer.Serialize(new { time = DateTime.Now, message }) + Environment.NewLine);
        }
        catch (IOException) { }
    }
    public static Process Launch(string file, IEnumerable<string> args)
    {
        if (!File.Exists(file)) throw new Exception("Missing engine component. Select the QEMU directory in Engine.\n" + file);
        var info = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            WorkingDirectory = Path.GetDirectoryName(file)!
        };
        foreach (var a in args) info.ArgumentList.Add(a);
        return Process.Start(info)!;
    }
    public static async Task<string> Run(string file, params string[] args)
    {
        using var p = Launch(file, args);
        var output = p.StandardOutput.ReadToEndAsync();
        var err = p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        if (p.ExitCode != 0) throw new Exception("QEMU could not complete this operation. Check free space, permissions and file use.\n" + await err);
        return await output;
    }
    public Task<string> Img(params string[] args) => Run(ImageTool, args);
    public static string Disk(string dir) => Path.Combine(dir, "system.qcow2");
    public static FileStream Lock(string dir) => File.Open(Path.Combine(dir, "session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    public static void Check(string path, string format = "qcow2")
    {
        if (!File.Exists(path)) throw new Exception("Disk missing. Reconnect its drive or restore a backup.\n" + path);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new Exception("Linked files are unsupported.");
        if (format != "qcow2") return;
        using var f = File.OpenRead(path);
        Span<byte> h = stackalloc byte[104];
        f.ReadExactly(h);
        if (BinaryPrimitives.ReadUInt32BigEndian(h) != 0x514649fb ||
           BinaryPrimitives.ReadUInt64BigEndian(h[8..]) != 0 ||
           BinaryPrimitives.ReadUInt32BigEndian(h[16..]) != 0 ||
           (BinaryPrimitives.ReadUInt32BigEndian(h[4..]) >= 3 && (h[79] & 4) != 0))
            throw new Exception("Use a standalone QCOW2 image without backing files or external data.");
    }
    public static string Format(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".vdi" => "vdi",
        ".vhd" => "vpc",
        ".vhdx" => "vhdx",
        ".qcow2" => "qcow2",
        ".raw" or ".img" => "raw",
        _ => throw new Exception("Choose a standalone VDI, VHD, VHDX, RAW, IMG or QCOW2 file.")
    };
    public async Task<string> Create(Machine m, string source = "", bool full = false)
    {
        m.Validate();
        var dir = Path.Combine(Library, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        using var guard = Lock(dir);
        var target = Disk(dir);
        if (source == "")
        {
            await Img("create", "-f", "qcow2", "-o", "preallocation=" + (full ? "full" : "off"), target, m.Size + "G");
        }
        else
        {
            var fmt = Format(source);
            Check(source, fmt);
            await Img("convert", "-f", fmt, "-O", "qcow2", source, target);
            using var data = JsonDocument.Parse(await Img("info", "-f", "qcow2", "--output=json", target));
            m = m with { Size = (int)Math.Ceiling(data.RootElement.GetProperty("virtual-size").GetInt64() / 1073741824d) };
            m.Validate();
        }
        Check(target);
        Save(Path.Combine(dir, "machine.json"), m);
        Log("Created " + m.Name);
        return dir;
    }
    [DllImport("WinHvPlatform.dll")]
    static extern int WHvGetCapability(uint code, out int present, uint bytes, out uint written);
    public static bool Whpx()
    {
        try { return WHvGetCapability(0, out var on, 4, out _) == 0 && on != 0; } catch { return false; }
    }
    static string Escape(string s) => s.Replace(",", ",,");
    public string[] Arguments(Machine m, string dir, bool hardware, bool headless = false)
    {
        m.Validate();
        var mac = string.Join(":", System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(dir))).Take(3).Select(b => b.ToString("x2")));
        var args = new List<string>{"-name",Escape(m.Name),"-L",Path.Combine(Bin,"share"),"-machine","pc",
            "-accel",hardware?"whpx":"tcg","-m",m.Ram.ToString(),"-smp",m.Cores.ToString(),
            "-qmp","stdio","-monitor","none","-serial","none","-display",headless?"none":"sdl",
            "-drive","file="+Escape(Disk(dir))+",format=qcow2,if=ide,index=0",
            "-nic",m.Nat?"user,model=e1000,mac=52:54:00:"+mac+(m.Forward>0?$",hostfwd=tcp:127.0.0.1:{m.Forward}-:{m.Guest}":""):"none"};
        if (!hardware && m.Arch == "x64") args.AddRange(["-cpu", "max"]);
        var cd = "if=none,media=cdrom,id=optical,readonly=on";
        if (m.Media != "")
        {
            var path = Resolve(m.Media);
            var iso = Path.GetExtension(path).Equals(".iso", StringComparison.OrdinalIgnoreCase);
            if (!File.Exists(path) || path.StartsWith(@"\\") || !char.IsAsciiLetter(path[0]))
                throw new Exception("Installation media unavailable. Select a local image or clear it in Settings.");
            if (iso) cd += ",format=raw,file=" + Escape(path);
            else args.AddRange(["-drive", "if=floppy,format=raw,readonly=on,file=" + Escape(path)]);
            if (m.BootMedia) args.AddRange(["-boot", iso ? "order=c,once=d" : "order=c,once=a"]);
        }
        args.AddRange(["-drive", cd, "-device", "ide-cd,bus=ide.1,unit=0,drive=optical,id=install"]);
        return args.ToArray();
    }
}

// One reader serializes replies and skips asynchronous events between them.
public sealed class Session : IDisposable
{
    readonly Process process;
    readonly Task<string> errors;
    readonly FileStream guard;
    readonly SemaphoreSlim gate = new(1);
    public int ExitCode => process.ExitCode; public bool Exited => process.HasExited;
    public Task<string> Errors => errors;
    public Session(Engine e, Machine m, string dir, bool hardware, bool headless = false)
    {
        guard = Engine.Lock(dir);
        try
        {
            Engine.Check(Engine.Disk(dir));
            process = Engine.Launch(e.SystemTool(m.Arch), e.Arguments(m, dir, hardware, headless));
            errors = process.StandardError.ReadToEndAsync();
        }
        catch { guard.Dispose(); throw; }
    }
    async Task<JsonElement> Receive(string field)
    {
        while (true)
        {
            var line = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15));
            if (line == null) throw new Exception("Guest process ended.\n" + await errors);
            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.TryGetProperty("error", out var err)) throw new InvalidOperationException(err.GetProperty("desc").GetString());
            if (doc.RootElement.TryGetProperty(field, out var result)) return result.Clone();
        }
    }
    public async Task Connect()
    {
        await Receive("QMP");
        await Command("qmp_capabilities");
    }
    public async Task<JsonElement> Command(string execute, object? args = null)
    {
        await gate.WaitAsync();
        try
        {
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { execute, arguments = args ?? new { } }));
            await process.StandardInput.FlushAsync();
            return await Receive("return");
        }
        finally { gate.Release(); }
    }
    public async Task<string> Status() => (await Command("query-status")).GetProperty("status").GetString()!;
    public async Task Finish()
    {
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
    }
    public void Kill() { if (!Exited) process.Kill(); }
    public void Dispose()
    {
        if (!Exited) { process.Kill(); process.WaitForExit(); }
        process.Dispose();
        guard.Dispose();
    }
}
