global using Avalonia;
global using Avalonia.Controls;
global using Avalonia.Media;
global using Avalonia.Layout;
global using Avalonia.Platform.Storage;
global using Avalonia.Input;
global using Avalonia.Styling;
global using System.Text.Json;
global using static JesseVM.UI;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace JesseVM;

class App : Application
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--test", var bin])
        {
            var tmp = Path.Combine(Path.GetTempPath(), "JesseVM-" + Guid.NewGuid());
            try
            {
                Checks.Run(tmp, bin).GetAwaiter().GetResult();
                File.Copy(Path.Combine(tmp, "test.log"), "test.log", true);
                return 0;
            }
            catch (Exception e) { File.WriteAllText("test.log", e.ToString()); return 1; }
        }
        try
        {
            AppBuilder.Configure<App>().UseWin32().UseSkia().StartWithClassicDesktopLifetime(args);
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "startup-error.txt"), ex.ToString());
            return 1;
        }
    }
    public override void Initialize() => Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted()
    {
        var lifetime = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
        var main = new LibraryWindow();
        lifetime.MainWindow = main;
        if (lifetime.Args is ["--smoke"]) main.Opened += async (_, _) =>
        {
            await Task.Delay(900);
            var wizard = new Wizard(new Engine(AppContext.BaseDirectory, "qemu"), null, "");
            wizard.Show(main);
            await Task.Delay(900);
            if (wizard.Content == null) throw new Exception("No wizard content");
            wizard.Close();
            main.Close();
        };
        base.OnFrameworkInitializationCompleted();
    }
}
static class UI
{
    public static readonly IBrush Indigo = Brush.Parse("#5147db");
    public static readonly IBrush Wash = Brush.Parse("#10818aaa");
    public static WindowIcon Logo() => new(Avalonia.Platform.AssetLoader.Open(new Uri("avares://JesseVM/assets/JesseVM.ico")));
    public static TextBlock T(string text, double size = 14, bool bold = false, double opacity = 1) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        Opacity = opacity,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center
    };
    public static StackPanel Stack(params Control[] controls)
    {
        var p = new StackPanel { Spacing = 12 }; foreach (var c in controls) p.Children.Add(c); return p;
    }
    public static StackPanel Row(params Control[] controls)
    {
        var p = Stack(controls); p.Orientation = Orientation.Horizontal; p.Spacing = 8; return p;
    }
    public static Grid Split(Control left, Control right, string cols = "*,Auto")
    {
        var g = new Grid { ColumnDefinitions = new(cols) }; Grid.SetColumn(right, 1);
        g.Children.Add(left); g.Children.Add(right); return g;
    }
    public static Border Card(Control content, int pad = 18) => new()
    {
        Child = content,
        Background = Wash,
        Padding = new Thickness(pad),
        CornerRadius = new CornerRadius(12)
    };
    public static Button B(string name, Func<Task> click, bool primary = false, bool enabled = true, string tip = "")
    {
        var b = new Button { Content = name, CornerRadius = new CornerRadius(7), Padding = new Thickness(13, 9), IsEnabled = enabled };
        if (primary) { b.Background = Indigo; b.Foreground = Brushes.White; }
        ToolTip.SetTip(b, tip == "" ? name : tip);
        b.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(b) is not Window w) return;
            b.IsEnabled = false;
            try { await click(); }
            catch (Exception e) { if (w.IsVisible) await Notice(w, "Operation failed", e.Message); }
            finally { b.IsEnabled = enabled; }
        };
        return b;
    }
    public static Window Dialog(string title, double width = 520, double height = 400) => new()
    {
        Title = title + "   •   JesseVM",
        Icon = Logo(),
        Width = width,
        Height = height,
        MinWidth = 420,
        MinHeight = 260,
        WindowStartupLocation = WindowStartupLocation.CenterOwner
    };
    public static Control Body(Control content) => new ScrollViewer { Content = new Border { Padding = new Thickness(26), Child = content } };
    public static async Task<bool> Notice(Window owner, string title, string text, string? yes = null)
    {
        var w = Dialog(title, 540, 360);
        var buttons = Row(B(yes == null ? "Close" : "Cancel", () => { w.Close(false); return Task.CompletedTask; }));
        if (yes != null) buttons.Children.Add(B(yes, () => { w.Close(true); return Task.CompletedTask; }, true));
        w.Content = Body(Stack(T(title, 22, true), new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            buttons));
        return await w.ShowDialog<bool>(owner);
    }
    public static ComboBox Choice(IEnumerable<string> items, string current) => new()
    {
        ItemsSource = items.ToArray(),
        SelectedItem = current,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };
    public static Control Field(string title, Control control)
    {
        var s = Stack(T(title, 13, true, .75), control); s.Spacing = 5; return s;
    }
    public static async Task<string?> Pick(Window w, string title, params string[] extensions)
    {
        var files = await w.StorageProvider.OpenFilePickerAsync(new()
        {
            Title = title,
            FileTypeFilter = [new(title) { Patterns = extensions.Select(x => "*." + x).ToArray() }]
        });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }
    public static async Task<string?> Folder(Window w)
    {
        var folders = await w.StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose a folder" });
        return folders.FirstOrDefault()?.TryGetLocalPath();
    }
}

class GuestViewModel(string dir, Machine machine)
{
    public string Dir => dir;
    public Machine Data { get; private set; } = machine;
    public Session? Live;
    public string State = "Powered off";
    public string Detail = "";
    public void Save(Machine m)
    {
        m.Validate();
        Engine.Save(Path.Combine(Dir, "machine.json"), m);
        Data = m;
    }
    public string Specs => $"{Data.Ram:N0} MB   ·   {Data.Cores} vCPU   ·   {Data.Size} GiB   ·   {Data.Arch}";
    public string Symbol => Data.OS.StartsWith("Windows") ? "⊞" : Data.OS.Contains("DOS") ? ">_" : "◇";
}
