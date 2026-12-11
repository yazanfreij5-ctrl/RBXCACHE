using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RBXCache;

public partial class MainWindow : Window
{
    private readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RBXCache");
    private string FlagsPath => Path.Combine(root, "flags.json");
    private readonly List<FlagItem> flags = new();

    // Roblox's published local Player FastFlag allowlist. Roblox can change this list;
    // users should verify against the official Developer Forum announcement.
    private static readonly HashSet<string> AllowedPlayerFlags = new(StringComparer.Ordinal)
    {
        "DFIntCSGLevelOfDetailSwitchingDistance",
        "DFIntCSGLevelOfDetailSwitchingDistanceL12",
        "DFIntCSGLevelOfDetailSwitchingDistanceL23",
        "DFIntCSGLevelOfDetailSwitchingDistanceL34",
        "FFlagHandleAltEnterFullscreenManually",
        "DFFlagTextureQualityOverrideEnabled",
        "DFIntTextureQualityOverride",
        "FIntDebugForceMSAASamples",
        "DFFlagDisableDPIScale",
        "FFlagDebugGraphicsPreferD3D11",
        "FFlagDebugSkyGray",
        "DFFlagDebugPauseVoxelizer",
        "DFIntDebugFRMQualityLevelOverride",
        "FIntFRMMaxGrassDistance",
        "FIntFRMMinGrassDistance",
        "FFlagDebugGraphicsPreferVulkan",
        "FFlagDebugGraphicsPreferOpenGL",
        "FIntGrassMovementReducedMotionFactor"
    };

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
    private Border Card(UIElement child) => new()
    {
        Background = (Brush)FindResource("PanelBrush"),
        BorderBrush = new SolidColorBrush(Color.FromRgb(55, 43, 70)),
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
        Padding = new Thickness(17), Margin = new Thickness(0, 0, 0, 12), Child = child
    };
    private Button Btn(string text, RoutedEventHandler click)
    {
        var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left };
        b.Click += click;
        return b;
    }

    private string? FindRobloxVersionFolder()
    {
        var versions = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "Versions");
        if (!Directory.Exists(versions)) return null;
        return Directory.GetDirectories(versions)
            .Where(d => File.Exists(Path.Combine(d, "RobloxPlayerBeta.exe")))
            .OrderByDescending(Directory.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private void ShowOverview()
    {
        SetPage("Overview", "Your local Roblox customization workspace");
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "Welcome to RBXCACHE", FontSize = 23, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("PurpleLightBrush") });
        stack.Children.Add(Muted("Manage supported local settings and keep your own asset libraries organized."));
        var version = FindRobloxVersionFolder();
        stack.Children.Add(Card(new StackPanel { Children = {
            new TextBlock { Text = "ROBLOX PLAYER", Foreground = (Brush)FindResource("PurpleLightBrush"), FontWeight = FontWeights.Bold },
            new TextBlock { Text = version == null ? "Not detected" : "Official Player detected", FontSize = 20, Margin = new Thickness(0,8,0,0) },
            Muted(version ?? "Install or update Roblox from the official source, then reopen RBXCACHE.")
        }}));
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 4, 0, 0) };
        grid.Children.Add(Card(new StackPanel { Children = { new TextBlock { Text = "FFLAGS", Foreground = (Brush)FindResource("PurpleLightBrush"), FontWeight = FontWeights.Bold }, new TextBlock { Text = $"{flags.Count} saved flags", FontSize = 20, Margin = new Thickness(0,8,0,0) }, Muted($"{flags.Count(f => f.Enabled && AllowedPlayerFlags.Contains(f.Name))} enabled and allowlisted") } }));
        var packCount = Directory.GetDirectories(Path.Combine(root, "TexturePacks")).Length + Directory.GetDirectories(Path.Combine(root, "CustomSkies")).Length;
        grid.Children.Add(Card(new StackPanel { Children = { new TextBlock { Text = "PACK LIBRARY", Foreground = (Brush)FindResource("PurpleLightBrush"), FontWeight = FontWeights.Bold }, new TextBlock { Text = $"{packCount} imported packs", FontSize = 20, Margin = new Thickness(0,8,0,0) }, Muted("Local library and preview") } }));
        stack.Children.Add(grid);
        stack.Children.Add(Card(new StackPanel { Children = { Heading("Important compatibility note"), Muted("Roblox Player only honors FastFlags on its current official allowlist. RBXCACHE writes only those listed flags. Texture and sky packs are managed as local creator assets; this app does not replace Roblox Player files or inject custom visuals into live games.") } }));
        PageContent.Children.Add(stack);
    }

    private void LoadFlags()
    {
        try
        {
            if (!File.Exists(FlagsPath)) return;
            var loaded = JsonSerializer.Deserialize<List<FlagItem>>(File.ReadAllText(FlagsPath));
            flags.Clear();
            foreach (var f in loaded ?? new()) flags.Add(f);
        }
        catch (Exception ex) { StatusText.Text = "Could not read flags.json: " + ex.Message; }
    }
    private void SaveFlags()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(FlagsPath, JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true }));
        StatusText.Text = $"Saved {flags.Count} flags locally";
    }

    private void ShowFlags()
    {
        SetPage("FFlags Editor", "Manage locally saved flags and apply only Roblox-allowlisted Player flags");
        var top = new StackPanel();
        top.Children.Add(Card(new StackPanel { Children = {
            Heading("Roblox Player allowlist"),
            Muted($"RBXCACHE recognizes {AllowedPlayerFlags.Count} flag names from Roblox's published allowlist. Unknown or non-allowlisted entries remain in your local list but are never written to the Player config. Roblox may update its allowlist at any time.")
        }}));
        var nameBox = new TextBox { Margin = new Thickness(0,4,0,6), ToolTip = "Flag name, e.g. FFlagDebugSkyGray" };
        var valueBox = new TextBox { Text = "true", Margin = new Thickness(0,4,0,6), ToolTip = "Boolean or integer depending on flag prefix" };
        var flagPicker = new ComboBox { ItemsSource = AllowedPlayerFlags.OrderBy(x => x).ToList(), IsEditable = false, Margin = new Thickness(0,4,0,6), ToolTip = "Choose a flag from Roblox's published Player allowlist" };
        flagPicker.SelectionChanged += (_, _) =>
        {
            if (flagPicker.SelectedItem is string selected)
            {
                nameBox.Text = selected;
                valueBox.Text = selected.StartsWith("FFlag", StringComparison.Ordinal) || selected.StartsWith("DFFlag", StringComparison.Ordinal) ? "true" : "0";
            }
        };
        var addPanel = new StackPanel();
        addPanel.Children.Add(new TextBlock { Text = "Choose an allowlisted Roblox Player flag", Foreground = (Brush)FindResource("MutedBrush") });
        addPanel.Children.Add(flagPicker);
        addPanel.Children.Add(new TextBlock { Text = "Flag name", Foreground = (Brush)FindResource("MutedBrush") }); addPanel.Children.Add(nameBox);
        addPanel.Children.Add(new TextBlock { Text = "Flag value", Foreground = (Brush)FindResource("MutedBrush"), Margin = new Thickness(0,7,0,0) }); addPanel.Children.Add(valueBox);
        addPanel.Children.Add(Btn("+ Add flag", (_, _) =>
        {
            var n = nameBox.Text.Trim();
            if (n.Length == 0) { StatusText.Text = "Enter a flag name first"; return; }
            if (flags.Any(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) { StatusText.Text = "That flag already exists"; return; }
            flags.Add(new FlagItem { Name = n, Value = valueBox.Text.Trim(), Enabled = true });
            nameBox.Clear(); valueBox.Text = "true"; SaveFlags(); ShowFlags();
        }));
        top.Children.Add(Card(addPanel));

        var listPanel = new StackPanel();
        listPanel.Children.Add(Heading($"Your flags ({flags.Count})"));
        if (flags.Count == 0) listPanel.Children.Add(Muted("No flags yet. Add a flag from Roblox's allowlist."));
        foreach (var flag in flags.ToList())
        {
            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var labels = new StackPanel();
            labels.Children.Add(new TextBlock { Text = flag.Name, FontWeight = FontWeights.SemiBold });
            labels.Children.Add(new TextBlock { Text = "Value: " + flag.Value + (AllowedPlayerFlags.Contains(flag.Name) ? " • allowlisted" : " • not allowlisted; local only"), Foreground = (Brush)FindResource("MutedBrush"), FontSize = 11 });
            row.Children.Add(labels);
            var toggle = new CheckBox { Content = flag.Enabled ? "ON" : "OFF", IsChecked = flag.Enabled, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
            toggle.Checked += (_, _) => { flag.Enabled = true; toggle.Content = "ON"; SaveFlags(); };
            toggle.Unchecked += (_, _) => { flag.Enabled = false; toggle.Content = "OFF"; SaveFlags(); };
            Grid.SetColumn(toggle, 1); row.Children.Add(toggle);
            var del = Btn("Delete", (_, _) => { flags.Remove(flag); SaveFlags(); ShowFlags(); });
            Grid.SetColumn(del, 2); row.Children.Add(del);
            listPanel.Children.Add(Card(row));
        }
        top.Children.Add(listPanel);
        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        actions.Children.Add(Btn("Save local list", (_, _) => SaveFlags()));
        actions.Children.Add(Btn("Apply allowlisted flags to Roblox", (_, _) => ApplyFlagsToRoblox()));
        actions.Children.Add(Btn("Backup", (_, _) => BackupFlags()));
        actions.Children.Add(Btn("Import JSON", (_, _) => ImportFlags()));
        actions.Children.Add(Btn("Export JSON", (_, _) => ExportFlags()));
        actions.Children.Add(Btn("Reset", (_, _) => { if (MessageBox.Show("Remove all locally saved flags?", "Confirm reset", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes) { flags.Clear(); SaveFlags(); ShowFlags(); } }));
        top.Children.Add(actions);
        PageContent.Children.Add(top);
    }

    private JsonNode? ConvertFlagValue(FlagItem flag)
    {
        var value = flag.Value.Trim();
        if (flag.Name.StartsWith("FFlag", StringComparison.Ordinal) || flag.Name.StartsWith("DFFlag", StringComparison.Ordinal))
        {
            if (bool.TryParse(value, out var b)) return JsonValue.Create(b);
            throw new InvalidOperationException($"{flag.Name} needs true or false.");
        }
        if (flag.Name.StartsWith("FInt", StringComparison.Ordinal) || flag.Name.StartsWith("DFInt", StringComparison.Ordinal))
        {
            if (int.TryParse(value, out var i)) return JsonValue.Create(i);
            throw new InvalidOperationException($"{flag.Name} needs a whole-number value.");
        }
        throw new InvalidOperationException($"Unsupported flag type: {flag.Name}");
    }

    private void ApplyFlagsToRoblox()
    {
        var version = FindRobloxVersionFolder();
        if (version == null)
        {
            MessageBox.Show("RBXCACHE could not find an installed Roblox Player version. Install or update Roblox from the official website or Microsoft Store, then try again.", "Roblox not found", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (Process.GetProcessesByName("RobloxPlayerBeta").Length > 0)
        {
            MessageBox.Show("Close Roblox Player completely before applying settings. Then reopen RBXCACHE and try again.", "Close Roblox first", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var selected = flags.Where(f => f.Enabled && AllowedPlayerFlags.Contains(f.Name)).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("There are no enabled, allowlisted flags to apply. Non-allowlisted flags are deliberately excluded.", "Nothing to apply", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var configPath = Path.Combine(version, "ClientAppSettings.json");
            JsonObject config;
            if (File.Exists(configPath))
            {
                var parsed = JsonNode.Parse(File.ReadAllText(configPath));
                config = parsed as JsonObject ?? throw new InvalidDataException("Existing ClientAppSettings.json is not a JSON object. It was left unchanged.");
                var backup = configPath + ".rbxcache-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(configPath, backup, false);
            }
            else config = new JsonObject();

            foreach (var flag in flags.Where(f => AllowedPlayerFlags.Contains(f.Name)))
            {
                if (flag.Enabled) config[flag.Name] = ConvertFlagValue(flag);
                else config.Remove(flag.Name);
            }
            File.WriteAllText(configPath, config.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            StatusText.Text = $"Applied {selected.Count} allowlisted flags to Roblox Player settings";
            MessageBox.Show($"Applied {selected.Count} allowlisted flag(s) to:\n{configPath}\n\nA backup was made if a previous config existed. Roblox must be started normally for the settings to be read. Unlisted flags were not written.", "RBXCACHE settings applied", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not apply settings. No Roblox program files were modified. Details: " + ex.Message, "Apply failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BackupFlags()
    {
        if (!File.Exists(FlagsPath)) SaveFlags();
        var dest = Path.Combine(root, "flags-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
        File.Copy(FlagsPath, dest, true); StatusText.Text = "Backup created: " + Path.GetFileName(dest);
    }
    private void ImportFlags()
    {
        var d = new OpenFileDialog { Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*" };
        if (d.ShowDialog() != true) return;
        try
        {
            var imported = JsonSerializer.Deserialize<List<FlagItem>>(File.ReadAllText(d.FileName)) ?? new();
            flags.Clear(); foreach (var f in imported) flags.Add(f);
            SaveFlags(); ShowFlags();
        }
        catch (Exception ex) { MessageBox.Show("Could not import JSON: " + ex.Message, "Import error", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private void ExportFlags()
    {
        var d = new SaveFileDialog { Filter = "JSON files (*.json)|*.json", FileName = "rbxcache-flags.json" };
        if (d.ShowDialog() != true) return;
        File.WriteAllText(d.FileName, JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true }));
        StatusText.Text = "JSON exported";
    }

    private void ShowPacks(string kind)
    {
        var isSky = kind == "Sky";
        SetPage(isSky ? "Custom Skies" : "Texture Packs", isSky ? "Organize and preview your own sky assets" : "Organize and preview your own texture assets");
        var folder = Path.Combine(root, isSky ? "CustomSkies" : "TexturePacks");
        Directory.CreateDirectory(folder);
        var stack = new StackPanel();
        stack.Children.Add(Card(new StackPanel { Children = {
            Heading("Local asset library"),
            Muted($"Files are stored in: {folder}"),
            Muted("RBXCACHE does not replace Roblox Player files or inject custom visuals into live games. Use these assets in your own Roblox Studio projects through Studio's supported import workflow."),
            Btn("Import folder", (_, _) => ImportPackFolder(folder, kind))
        }}));
        var dirs = Directory.GetDirectories(folder);
        stack.Children.Add(Heading($"Available {kind.ToLowerInvariant()} packs ({dirs.Length})"));
        if (dirs.Length == 0) stack.Children.Add(Muted("No packs yet. Import a folder containing your own assets."));
        foreach (var dir in dirs)
        {
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
            var row = new DockPanel { LastChildFill = true };
            var open = Btn("Open folder", (_, _) => Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }));
            row.Children.Add(open);
            var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            title.Children.Add(new TextBlock { Text = Path.GetFileName(dir), FontWeight = FontWeights.SemiBold });
            title.Children.Add(Muted($"{files.Length} files • Stored locally"));
            row.Children.Add(title);
            var previewFile = files.FirstOrDefault(f => new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" }.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));
            if (previewFile != null)
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit(); bitmap.UriSource = new Uri(previewFile); bitmap.DecodePixelWidth = 150; bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.EndInit(); bitmap.Freeze();
                    var image = new Image { Source = bitmap, Width = 100, Height = 64, Stretch = Stretch.Uniform, Margin = new Thickness(12, 0, 0, 0) };
                    DockPanel.SetDock(image, Dock.Right); row.Children.Add(image);
                }
                catch { }
            }
            stack.Children.Add(Card(row));
        }
        PageContent.Children.Add(stack);
    }

    private void ImportPackFolder(string target, string kind)
    {
        var dialog = new OpenFolderDialog { Title = "Choose a folder containing your own pack assets", Multiselect = false };
        if (dialog.ShowDialog() != true) return;
        var source = dialog.FolderName;
        var folderName = Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(folderName)) folderName = kind + "Pack";
        var dest = Path.Combine(target, folderName);
        if (Directory.Exists(dest))
        {
            var answer = MessageBox.Show($"{folderName} already exists. Replace the library copy?", "Replace pack", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            Directory.Delete(dest, true);
        }
        try
        {
            CopyDirectory(source, dest);
            StatusText.Text = $"Imported {kind} pack: {folderName}";
            ShowPacks(kind);
        }
        catch (Exception ex) { MessageBox.Show("Could not import folder: " + ex.Message, "Import failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var dir in Directory.GetDirectories(source)) CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
    }

    private void ShowGuide()
    {
        SetPage("Guide", "How to use RBXCACHE safely");
        var s = new StackPanel();
        s.Children.Add(Card(new StackPanel { Children = { Heading("1. FFlags Editor"), Muted("Add a flag, set its value and enable it. Only flags in Roblox's published Player allowlist can be applied. Close Roblox Player before applying. RBXCACHE backs up an existing ClientAppSettings.json before changing it.") } }));
        s.Children.Add(Card(new StackPanel { Children = { Heading("2. Texture Packs and Custom Skies"), Muted("Import complete folders into your local library. RBXCACHE organizes your own assets for use in Roblox Studio. It does not replace Roblox Player textures, sky files, or other client assets.") } }));
        s.Children.Add(Card(new StackPanel { Children = { Heading("3. Backups and JSON"), Muted("Use Backup before editing. Export JSON to share a configuration, or Import JSON to load one. Always review imported flags before applying them.") } }));
        s.Children.Add(Card(new StackPanel { Children = { Heading("Official references"), Muted("Roblox FastFlag allowlist: https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569\nThird-party program rules: https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account") } }));
        PageContent.Children.Add(s);
    }

    private void ShowSettings()
    {
        SetPage("Settings", "Local app storage and Roblox detection");
        var s = new StackPanel();
        var version = FindRobloxVersionFolder();
        s.Children.Add(Card(new StackPanel { Children = {
            Heading("Roblox Player detection"),
            Muted(version ?? "Roblox Player was not detected in the standard local installation folder."),
            Btn("Refresh detection", (_, _) => ShowSettings()),
            Btn("Open detected Roblox folder", (_, _) => { if (version != null) Process.Start(new ProcessStartInfo(version) { UseShellExecute = true }); else MessageBox.Show("No standard Roblox Player installation was detected."); })
        }}));
        s.Children.Add(Card(new StackPanel { Children = { Heading("RBXCACHE storage"), Muted(root), Btn("Open RBXCACHE data folder", (_, _) => Process.Start(new ProcessStartInfo(root) { UseShellExecute = true })) } }));
        s.Children.Add(Card(new StackPanel { Children = { Heading("About"), Muted("RBXCACHE v0.2.0 • Local Windows desktop utility. Only Roblox-allowlisted Player flags are applied. Asset packs are organized locally for creator workflows; live Player client replacement is intentionally not supported.") } }));
        PageContent.Children.Add(s);
    }

    private void Overview_Click(object sender, RoutedEventArgs e) => ShowOverview();
    private void Flags_Click(object sender, RoutedEventArgs e) => ShowFlags();
    private void Textures_Click(object sender, RoutedEventArgs e) => ShowPacks("Texture");
    private void Skies_Click(object sender, RoutedEventArgs e) => ShowPacks("Sky");
    private void Guide_Click(object sender, RoutedEventArgs e) => ShowGuide();
    private void Settings_Click(object sender, RoutedEventArgs e) => ShowSettings();
}
