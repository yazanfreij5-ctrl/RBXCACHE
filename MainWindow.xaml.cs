using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace RBXCache;

public partial class MainWindow : Window
{
    private readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RBXCache");
    private string FlagsPath => Path.Combine(root, "flags.json");
    private readonly ObservableCollection<FlagItem> flags = new();
    private readonly ObservableCollection<PackItem> packs = new();

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "TexturePacks"));
        Directory.CreateDirectory(Path.Combine(root, "CustomSkies"));
        LoadFlags();
        ShowOverview();
    }

    private void SetPage(string title, string subtitle)
    {
        PageTitle.Text = title;
        PageSubtitle.Text = subtitle;
        PageContent.Children.Clear();
    }
    private TextBlock Heading(string text) => new() { Text = text, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 10) };
    private TextBlock Muted(string text) => new() { Text = text, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) };
    private Border Card(UIElement child)
    {
        var b = new Border { Background = (Brush)FindResource("PanelBrush"), BorderBrush = new SolidColorBrush(Color.FromRgb(55,43,70)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(17), Margin = new Thickness(0,0,0,12), Child = child };
        return b;
    }
    private Button Btn(string text, RoutedEventHandler click)
    {
        var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left };
        b.Click += click; return b;
    }
    private void ShowOverview()
    {
        SetPage("Overview", "Your local Roblox customization workspace");
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "Welcome to RBXCACHE", FontSize = 23, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("PurpleLightBrush") });
        stack.Children.Add(Muted("Manage your local configuration and keep your customization files organized."));
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0,14,0,0) };
        grid.Children.Add(Card(new StackPanel { Children = { new TextBlock { Text = "FFLAGS", Foreground = (Brush)FindResource("PurpleLightBrush"), FontWeight = FontWeights.Bold }, new TextBlock { Text = $"{flags.Count} configured flags", FontSize = 20, Margin = new Thickness(0,8,0,0) }, Muted("Manual ON/OFF editor") } }));
        grid.Children.Add(Card(new StackPanel { Children = { new TextBlock { Text = "PACK LIBRARY", Foreground = (Brush)FindResource("PurpleLightBrush"), FontWeight = FontWeights.Bold }, new TextBlock { Text = $"{packs.Count} imported packs", FontSize = 20, Margin = new Thickness(0,8,0,0) }, Muted("Local texture and sky folders") } }));
        stack.Children.Add(grid);
        stack.Children.Add(Card(new StackPanel { Children = { Heading("Quick start"), Muted("Open FFlags Editor to add and toggle flags. Use Texture Packs or Custom Skies to import and organize your own files. All data stays on this PC.") } }));
        PageContent.Children.Add(stack);
    }

    private void LoadFlags()
    {
        try
        {
            if (File.Exists(FlagsPath))
            {
                var loaded = JsonSerializer.Deserialize<List<FlagItem>>(File.ReadAllText(FlagsPath));
                flags.Clear();
                foreach (var f in loaded ?? new()) flags.Add(f);
            }
        }
        catch { StatusText.Text = "Could not read flags.json • Starting with an empty list"; }
    }
    private void SaveFlags()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(FlagsPath, JsonSerializer.Serialize(flags.ToList(), new JsonSerializerOptions { WriteIndented = true }));
        StatusText.Text = $"Saved {flags.Count} flags locally";
    }

    private void ShowFlags()
    {
        SetPage("FFlags Editor", "Add flags manually and switch each one ON or OFF");
        var top = new StackPanel();
        top.Children.Add(Card(new StackPanel { Children = { Heading("Manual Flag Editor"), Muted("This editor stores a local JSON list. It does not inject into Roblox or guarantee that a flag is supported by the current Roblox client.") } }));
        var nameBox = new TextBox { Margin = new Thickness(0,4,0,6), ToolTip = "Flag name, e.g. DFIntExample" };
        var valueBox = new TextBox { Text = "true", Margin = new Thickness(0,4,0,6), ToolTip = "Value: true, false, number, or text" };
        var addPanel = new StackPanel();
        addPanel.Children.Add(new TextBlock { Text = "Flag name", Foreground = (Brush)FindResource("MutedBrush") }); addPanel.Children.Add(nameBox);
        addPanel.Children.Add(new TextBlock { Text = "Flag value", Foreground = (Brush)FindResource("MutedBrush"), Margin = new Thickness(0,7,0,0) }); addPanel.Children.Add(valueBox);
        var addButton = Btn("+ Add flag", (_,_) =>
        {
            var n = nameBox.Text.Trim();
            if (n.Length == 0) { StatusText.Text = "Enter a flag name first"; return; }
            if (flags.Any(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) { StatusText.Text = "That flag already exists"; return; }
            flags.Add(new FlagItem { Name=n, Value=valueBox.Text.Trim(), Enabled=true });
            nameBox.Clear(); valueBox.Text="true"; SaveFlags(); ShowFlags();
        });
        addPanel.Children.Add(addButton);
        top.Children.Add(Card(addPanel));

        var listPanel = new StackPanel();
        listPanel.Children.Add(Heading($"Your flags ({flags.Count})"));
        if (flags.Count == 0) listPanel.Children.Add(Muted("No flags yet. Add your first flag above."));
        foreach (var flag in flags.ToList())
        {
            var row = new Grid { Margin = new Thickness(0,4,0,4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var labels = new StackPanel();
            labels.Children.Add(new TextBlock { Text=flag.Name, FontWeight=FontWeights.SemiBold });
            labels.Children.Add(new TextBlock { Text="Value: "+flag.Value, Foreground=(Brush)FindResource("MutedBrush"), FontSize=11 });
            row.Children.Add(labels);
            var toggle = new CheckBox { Content = flag.Enabled ? "ON" : "OFF", IsChecked=flag.Enabled, Foreground=Brushes.White, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(12,0,12,0) };
            toggle.Checked += (_,_) => { flag.Enabled=true; toggle.Content="ON"; SaveFlags(); };
            toggle.Unchecked += (_,_) => { flag.Enabled=false; toggle.Content="OFF"; SaveFlags(); };
            Grid.SetColumn(toggle,1); row.Children.Add(toggle);
            var del = Btn("Delete", (_,_) => { flags.Remove(flag); SaveFlags(); ShowFlags(); });
            Grid.SetColumn(del,2); row.Children.Add(del);
            listPanel.Children.Add(Card(row));
        }
        top.Children.Add(listPanel);
        var actions = new WrapPanel { Margin = new Thickness(0,8,0,0) };
        actions.Children.Add(Btn("Save", (_,_) => SaveFlags()));
        actions.Children.Add(Btn("Backup", (_,_) => BackupFlags()));
        actions.Children.Add(Btn("Import JSON", (_,_) => ImportFlags()));
        actions.Children.Add(Btn("Export JSON", (_,_) => ExportFlags()));
        actions.Children.Add(Btn("Reset", (_,_) => { if (MessageBox.Show("Remove all locally saved flags?", "Confirm reset", MessageBoxButton.YesNo, MessageBoxImage.Warning)==MessageBoxResult.Yes) { flags.Clear(); SaveFlags(); ShowFlags(); } }));
        top.Children.Add(actions);
        PageContent.Children.Add(top);
    }
    private void BackupFlags()
    {
        if (!File.Exists(FlagsPath)) SaveFlags();
        var dest = Path.Combine(root, "flags-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
        File.Copy(FlagsPath, dest, true); StatusText.Text = "Backup created: " + Path.GetFileName(dest);
    }
    private void ImportFlags()
    {
        var d = new OpenFileDialog { Filter="JSON files (*.json)|*.json|All files (*.*)|*.*" };
        if (d.ShowDialog()!=true) return;
        try {
            var imported = JsonSerializer.Deserialize<List<FlagItem>>(File.ReadAllText(d.FileName)) ?? new();
            flags.Clear(); foreach(var f in imported) flags.Add(f);
            SaveFlags(); ShowFlags();
        } catch(Exception ex) { MessageBox.Show("Could not import JSON: "+ex.Message, "Import error", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private void ExportFlags()
    {
        var d = new SaveFileDialog { Filter="JSON files (*.json)|*.json", FileName="rbxcache-flags.json" };
        if(d.ShowDialog()!=true) return;
        File.WriteAllText(d.FileName, JsonSerializer.Serialize(flags.ToList(), new JsonSerializerOptions { WriteIndented=true }));
        StatusText.Text="JSON exported";
    }

    private void ShowPacks(string kind)
    {
        SetPage(kind == "Texture" ? "Texture Packs" : "Custom Skies", "Import and organize local customization files");
        var folder = Path.Combine(root, kind == "Texture" ? "TexturePacks" : "CustomSkies");
        Directory.CreateDirectory(folder);
        var stack = new StackPanel();
        stack.Children.Add(Card(new StackPanel { Children = { Heading("Local library"), Muted($"Imported folders are copied into: {folder}"), Btn("Import " + (kind=="Texture"?"texture pack":"sky pack"), (_,_) => ImportPack(folder,kind)) } }));
        var dirs = Directory.GetDirectories(folder);
        stack.Children.Add(Heading($"Available {kind.ToLowerInvariant()} packs ({dirs.Length})"));
        if (dirs.Length==0) stack.Children.Add(Muted("Nothing imported yet. Use the Import button to add a folder. Files are organized locally; this starter version does not modify Roblox installation files."));
        foreach(var dir in dirs)
        {
            var row = new DockPanel { LastChildFill=true };
            row.Children.Add(Btn("Open folder", (_,_) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true})));
            row.Children.Add(new TextBlock { Text=Path.GetFileName(dir), FontWeight=FontWeights.SemiBold, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(8,0,0,0) });
            stack.Children.Add(Card(row));
        }
        PageContent.Children.Add(stack);
    }
    private void ImportPack(string target,string kind)
    {
        var d = new OpenFileDialog { Title="Select a file from the pack to import", Filter="All files (*.*)|*.*" };
        d.CheckFileExists=true;
        if(d.ShowDialog()!=true) return;
        var folderName = Path.GetFileNameWithoutExtension(d.FileName);
        var dest=Path.Combine(target,folderName);
        Directory.CreateDirectory(dest);
        File.Copy(d.FileName,Path.Combine(dest,Path.GetFileName(d.FileName)),true);
        StatusText.Text=kind+" file imported into local library";
        ShowPacks(kind);
    }

    private void ShowGuide()
    {
        SetPage("Guide", "A quick guide to using RBXCACHE");
        var s = new StackPanel();
        s.Children.Add(Card(new StackPanel { Children = { Heading("1. FFlags Editor"), Muted("Enter a flag name and value, then press Add flag. Use the ON/OFF checkbox to enable or disable it in your local JSON configuration. Changes save automatically.") } }));
        s.Children.Add(Card(new StackPanel { Children = { Heading("2. Texture Packs and Custom Skies"), Muted("Import a file from your pack. RBXCACHE keeps it in its own local library folder. This version is a pack organizer, not an installer for Roblox client modifications.") } }));
        s.Children.Add(Card(new StackPanel { Children = { Heading("3. Backups and JSON"), Muted("Use Backup before making major edits. Export JSON to share a configuration, or Import JSON to load one.") } }));
        PageContent.Children.Add(s);
    }
    private void ShowSettings()
    {
        SetPage("Settings", "Local app storage and information");
        var s = new StackPanel();
        s.Children.Add(Card(new StackPanel { Children = { Heading("Storage location"), Muted(root), Btn("Open RBXCACHE data folder", (_,_) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(root){UseShellExecute=true})) } }));
        s.Children.Add(Card(new StackPanel { Children = { Heading("About"), Muted("RBXCACHE v0.1.0 • Windows desktop starter. FFlags and pack data are stored locally. Roblox may ignore unsupported flags; this app does not bypass client restrictions.") } }));
        PageContent.Children.Add(s);
    }

    private void Overview_Click(object sender, RoutedEventArgs e) => ShowOverview();
    private void Flags_Click(object sender, RoutedEventArgs e) => ShowFlags();
    private void Textures_Click(object sender, RoutedEventArgs e) => ShowPacks("Texture");
    private void Skies_Click(object sender, RoutedEventArgs e) => ShowPacks("Sky");
    private void Guide_Click(object sender, RoutedEventArgs e) => ShowGuide();
    private void Settings_Click(object sender, RoutedEventArgs e) => ShowSettings();
}
