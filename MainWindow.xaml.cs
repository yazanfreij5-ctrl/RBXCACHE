using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RBXCache;

public sealed class CacheEntry
{
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "other";
    public string Category { get; set; } = "Roblox cache";
    public long Size { get; set; }
    public string SizeText => FormatSize(Size);
    public string HitsText => "—"; // Roblox does not expose cache hit counts in these files.
    public DateTime LastUsed { get; set; }
    public string LastUsedText => LastUsed == DateTime.MinValue ? "—" : LastUsed.ToString("yyyy-MM-dd HH:mm:ss");
    public string Id { get; set; } = "";
    public static string FormatSize(long n) => n >= 1024L*1024 ? (n/1024d/1024d).ToString("0.0")+" MB" : n >= 1024 ? (n/1024d).ToString("0.0")+" KB" : n+" B";
}

public sealed class ConfigProfile
{
    public string Name { get; set; } = "";
    public string FilePath { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string Json { get; set; } = "{}";
    public DateTime ImportedAt { get; set; } = DateTime.Now;
}

public partial class MainWindow : Window
{
    private readonly string appRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RBXCache");
    private readonly string robloxRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");
    private readonly ObservableCollection<CacheEntry> entries = new();
    private readonly ObservableCollection<ConfigProfile> configs = new();
    private readonly List<FileSystemWatcher> watchers = new();
    private readonly ObservableCollection<string> liveEvents = new();
    private bool watchEnabled = true;
    private string activeChip = "All";
    private readonly string[] categories = { "All", "Live", "Images", "Textures", "Meshes", "Models", "Sounds", "Fonts", "Video", "Text", "Other" };
    private static readonly HashSet<string> allowedFlags = new(StringComparer.Ordinal)
    {
        "DFIntCSGLevelOfDetailSwitchingDistance","DFIntCSGLevelOfDetailSwitchingDistanceL12","DFIntCSGLevelOfDetailSwitchingDistanceL23","DFIntCSGLevelOfDetailSwitchingDistanceL34",
        "FFlagHandleAltEnterFullscreenManually","DFFlagTextureQualityOverrideEnabled","DFIntTextureQualityOverride","FIntDebugForceMSAASamples","DFFlagDisableDPIScale",
        "FFlagDebugGraphicsPreferD3D11","FFlagDebugSkyGray","DFFlagDebugPauseVoxelizer","DFIntDebugFRMQualityLevelOverride","FIntFRMMaxGrassDistance","FIntFRMMinGrassDistance",
        "FFlagDebugGraphicsPreferVulkan","FFlagDebugGraphicsPreferOpenGL","FIntGrassMovementReducedMotionFactor"
    };

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(appRoot);
        Directory.CreateDirectory(Path.Combine(appRoot,"Configs"));
        Directory.CreateDirectory(Path.Combine(appRoot,"TexturePacks"));
        Directory.CreateDirectory(Path.Combine(appRoot,"CustomSkies"));
        CacheGrid.ItemsSource = entries;
        BuildCategoryChips();
        LoadConfigProfiles();
        UpdateRobloxStatus();
        Loaded += (_, _) => { ScanCache(); StartWatchers(); };
        Closing += (_, _) => { foreach (var w in watchers) { try { w.Dispose(); } catch { } } };
        PreviewBorder.Visibility = Visibility.Collapsed;
    }

    private void BuildCategoryChips()
    {
        CategoryChips.Children.Clear();
        foreach (var category in categories)
        {
            var count = category == "All" ? entries.Count : entries.Count(e => MatchesCategory(e, category));
            var b = new Button { Content = $"●  {category}  {count}", Padding = new Thickness(10,5,10,5), Margin = new Thickness(2,0,7,0), Background = category == activeChip ? System.Windows.Media.Brushes.DarkSlateBlue : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(22,15,32)), BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(75,53,101)) };
            b.Click += (_, _) => { activeChip = category; ApplyFilters(); BuildCategoryChips(); };
            CategoryChips.Children.Add(b);
        }
    }

    private static bool MatchesCategory(CacheEntry e, string category) => category switch
    {
        "All" => true, "Live" => e.LastUsed >= DateTime.Now.AddMinutes(-15), "Images" => e.Type == "png" || e.Type == "jpg" || e.Type == "jpeg" || e.Type == "webp" || e.Type == "bmp" || e.Type == "gif",
        "Textures" => e.Type is "png" or "jpg" or "jpeg" or "webp" or "dds" or "ktx" or "ktx2" or "astc" or "tga",
        "Meshes" => e.Type is "mesh" or "obj" or "fbx", "Models" => e.Type is "rbxm" or "rbxmx", "Sounds" => e.Type is "ogg" or "mp3" or "wav" or "flac", "Fonts" => e.Type is "ttf" or "otf" or "woff" or "woff2", "Video" => e.Type is "webm" or "mp4" or "mov", "Text" => e.Type is "txt" or "json" or "xml" or "lua", _ => !new[] {"png","jpg","jpeg","webp","bmp","gif","dds","ktx","ktx2","astc","tga","mesh","obj","fbx","rbxm","rbxmx","ogg","mp3","wav","flac","ttf","otf","woff","woff2","webm","mp4","mov","txt","json","xml","lua"}.Contains(e.Type)
    };

    private static string Classify(string ext)
    {
        ext = ext.TrimStart('.').ToLowerInvariant();
        return string.IsNullOrWhiteSpace(ext) ? "file" : ext;
    }

    private IEnumerable<string> CacheRoots()
    {
        if (!Directory.Exists(robloxRoot)) yield break;
        var names = new[] { "Downloads", "LocalStorage", "http", "Cache", "content", "logs" };
        foreach (var name in names)
        {
            var p = Path.Combine(robloxRoot, name);
            if (Directory.Exists(p)) yield return p;
        }
        // Roblox installations may put cache folders below version folders; scan only common cache-like subfolders.
        var versions = Path.Combine(robloxRoot, "Versions");
        if (Directory.Exists(versions))
            foreach (var v in Directory.GetDirectories(versions).Take(5))
                foreach (var n in new[] { "content", "LocalStorage", "Downloads" })
                { var p = Path.Combine(v,n); if (Directory.Exists(p)) yield return p; }
    }

    private void ScanCache()
    {
        entries.Clear();
        int added = 0;
        foreach (var root in CacheRoots())
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (!info.Exists) continue;
                        entries.Add(new CacheEntry { Path=file, Name=info.Name, Type=Classify(info.Extension), Size=info.Length, LastUsed=info.LastWriteTime, Id=Path.GetFileNameWithoutExtension(info.Name) });
                        if (++added >= 12000) break;
                    } catch { }
                }
            }
            catch { }
            if (added >= 12000) break;
        }
        // Also list locally imported creator packs as a separate, safe-to-manage library.
        foreach (var kind in new[] { "TexturePacks", "CustomSkies" })
        {
            var folder = Path.Combine(appRoot,kind);
            try { foreach (var file in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories).Take(Math.Max(0,12000-added)))
            { var i=new FileInfo(file); entries.Add(new CacheEntry { Path=file,Name=i.Name,Type=Classify(i.Extension),Size=i.Length,LastUsed=i.LastWriteTime,Id=Path.GetFileNameWithoutExtension(i.Name),Category="RBXCACHE library" }); added++; } } catch { }
        }
        ApplyFilters(); BuildCategoryChips();
        StatusText.Text = $"Indexed {entries.Count:N0} local files • cache is read-only";
    }

    private void ApplyFilters()
    {
        var q = SearchBox?.Text?.Trim() ?? "";
        var type = (TypeFilter?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All types";
        var category = (CategoryFilter?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All categories";
        var filtered = entries.Where(e =>
            (activeChip == "All" || (activeChip == "Live" ? false : MatchesCategory(e,activeChip))) &&
            (string.IsNullOrEmpty(q) || e.Name.Contains(q,StringComparison.OrdinalIgnoreCase) || e.Id.Contains(q,StringComparison.OrdinalIgnoreCase) || e.Type.Contains(q,StringComparison.OrdinalIgnoreCase) || e.Path.Contains(q,StringComparison.OrdinalIgnoreCase)) &&
            (type == "All types" || TypeMatchesFilter(e,type)) &&
            (category == "All categories" || (category == "Roblox cache" && e.Category=="Roblox cache") || (category == "RBXCACHE library" && e.Category=="RBXCACHE library"))).ToList();
        CacheGrid.ItemsSource = filtered;
        CountText.Text = $"{filtered.Count:N0} of {entries.Count:N0} shown • {CacheEntry.FormatSize(filtered.Sum(x=>x.Size))}";
    }

    private static bool TypeMatchesFilter(CacheEntry e,string f) => f switch
    { "Images" => MatchesCategory(e,"Images"), "Textures" => MatchesCategory(e,"Textures"), "Meshes" => MatchesCategory(e,"Meshes"), "Models" => MatchesCategory(e,"Models"), "Sounds" => MatchesCategory(e,"Sounds"), "Fonts" => MatchesCategory(e,"Fonts"), "Video" => MatchesCategory(e,"Video"), "Other" => MatchesCategory(e,"Other"), _ => true };

    private void CacheSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (CacheGrid.SelectedItem is not CacheEntry item) { DetailTitle.Text="Nothing selected"; DetailHint.Text="Select an entry to see its details and preview."; DetailInfo.Text=""; PreviewBorder.Visibility=Visibility.Collapsed; return; }
        DetailTitle.Text=item.Name; DetailHint.Text=$"{item.Type.ToUpperInvariant()} • {item.Category}";
        DetailInfo.Text=$"\nID\n{item.Id}\n\nSize\n{item.SizeText}\n\nLast modified\n{item.LastUsedText}\n\nLocation\n{item.Path}\n\nCache hit count is not provided by the local file metadata.";
        PreviewBorder.Visibility=Visibility.Collapsed;
        if (new[]{".png",".jpg",".jpeg",".bmp",".gif"}.Contains(Path.GetExtension(item.Path),StringComparer.OrdinalIgnoreCase))
        {
            try { var bmp=new BitmapImage(); bmp.BeginInit(); bmp.UriSource=new Uri(item.Path); bmp.CacheOption=BitmapCacheOption.OnLoad; bmp.DecodePixelWidth=500; bmp.EndInit(); bmp.Freeze(); PreviewImage.Source=bmp; PreviewBorder.Visibility=Visibility.Visible; } catch { }
        }
    }

    private void StartWatchers()
    {
        foreach(var root in CacheRoots()) try { var w=new FileSystemWatcher(root) { IncludeSubdirectories=true,EnableRaisingEvents=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size }; w.Created+=Watcher_Changed; w.Changed+=Watcher_Changed; watchers.Add(w); } catch { }
        WatchState.Text=watchEnabled && watchers.Count>0 ? "● Watching cache" : "● Cache watcher unavailable";
    }
    private void Watcher_Changed(object? sender,FileSystemEventArgs e)
    {
        if (!watchEnabled) return;
        Dispatcher.BeginInvoke(() => { liveEvents.Insert(0,$"{DateTime.Now:HH:mm:ss}  {e.ChangeType}  {Path.GetFileName(e.FullPath)}"); while(liveEvents.Count>200) liveEvents.RemoveAt(liveEvents.Count-1); StatusText.Text=$"Live cache event: {Path.GetFileName(e.FullPath)}"; });
    }

    private void UpdateRobloxStatus()
    {
        var p=Path.Combine(robloxRoot,"Versions");
        bool found=false; try { found=Directory.Exists(p)&&Directory.GetDirectories(p).Any(d=>File.Exists(Path.Combine(d,"RobloxPlayerBeta.exe"))); } catch { }
        bool running=Process.GetProcessesByName("RobloxPlayerBeta").Length>0;
        RobloxState.Text=running ? "● Roblox is open" : found ? "● Roblox is closed" : "● Roblox not detected";
        RobloxState.Foreground=new System.Windows.Media.SolidColorBrush(running?System.Windows.Media.Color.FromRgb(84,204,151):System.Windows.Media.Color.FromRgb(157,142,173));
    }

    private void LoadConfigProfiles()
    {
        configs.Clear(); var folder=Path.Combine(appRoot,"Configs");
        try { foreach(var f in Directory.GetFiles(folder,"*.json")) { try { var json=File.ReadAllText(f); using var doc=JsonDocument.Parse(json); configs.Add(new ConfigProfile{Name=Path.GetFileNameWithoutExtension(f),FilePath=f,Json=JsonNode.Parse(json)?.ToJsonString(new JsonSerializerOptions{WriteIndented=true})??json}); } catch { } } } catch { }
    }

    private void ShowConfigManager()
    {
        LoadConfigProfiles();
        var win=new Window { Title="RBXCACHE • Config Manager",Owner=this,Width=900,Height=620,MinWidth=700,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(13,9,19)),Foreground=System.Windows.Media.Brushes.White };
        var root=new DockPanel { Margin=new Thickness(16) };
        var heading=new StackPanel(); heading.Children.Add(new TextBlock{Text="Configs",FontSize=27,FontWeight=FontWeights.Bold,Foreground=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(199,164,255))}); heading.Children.Add(new TextBlock{Text="Import and organize JSON profiles. Imported configs are stored locally and are not blindly applied to Roblox.",Foreground=System.Windows.Media.Brushes.LightGray,Margin=new Thickness(0,5,0,12)});
        var actions=new WrapPanel();
        Button make(string label,Action action){var b=new Button{Content=label};b.Click+=(_,_)=>action();return b;}
        var list=new ListBox{Width=260,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(20,14,29)),Foreground=System.Windows.Media.Brushes.White,BorderBrush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(65,46,86)),DisplayMemberPath="Name"};
        var editor=new TextBox{AcceptsReturn=true,AcceptsTab=true,TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,FontFamily=new System.Windows.Media.FontFamily("Consolas"),FontSize=12};
        var selected=new TextBlock{Text="No config selected",Foreground=System.Windows.Media.Brushes.LightGray,Margin=new Thickness(5)};
        void choose(){ if(list.SelectedItem is ConfigProfile p){selected.Text=p.Name+" • JSON preview";editor.Text=p.Json;} }
        list.SelectionChanged+=(_,_)=>choose();
        actions.Children.Add(make("Import .json...",()=>{var d=new OpenFileDialog{Filter="JSON config (*.json)|*.json",Multiselect=true};if(d.ShowDialog(win)!=true)return;foreach(var file in d.FileNames){try{var json=File.ReadAllText(file);using var doc=JsonDocument.Parse(json);var safe=JsonNode.Parse(json)?.ToJsonString(new JsonSerializerOptions{WriteIndented=true})??"{}";var dest=Path.Combine(appRoot,"Configs",Path.GetFileName(file));if(File.Exists(dest))dest=Path.Combine(appRoot,"Configs",Path.GetFileNameWithoutExtension(file)+"-"+DateTime.Now.ToString("HHmmss")+".json");File.WriteAllText(dest,safe);}catch(Exception ex){MessageBox.Show(win,$"Skipped {Path.GetFileName(file)}: {ex.Message}","Invalid JSON",MessageBoxButton.OK,MessageBoxImage.Warning);}}LoadConfigProfiles();list.ItemsSource=configs;if(configs.Count>0)list.SelectedIndex=0;}));
        actions.Children.Add(make("Export copy...",()=>{if(list.SelectedItem is not ConfigProfile p)return;var d=new SaveFileDialog{Filter="JSON config (*.json)|*.json",FileName=p.Name+".json"};if(d.ShowDialog(win)==true)File.Copy(p.FilePath,d.FileName,true);}));
        actions.Children.Add(make("Delete",()=>{if(list.SelectedItem is not ConfigProfile p)return;if(MessageBox.Show(win,$"Delete local config '{p.Name}'?","Confirm",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;File.Delete(p.FilePath);LoadConfigProfiles();list.ItemsSource=configs;editor.Clear();}));
        actions.Children.Add(make("Import texture folder...",()=>ImportAssetFolder("TexturePacks",win)));
        actions.Children.Add(make("Import sky folder...",()=>ImportAssetFolder("CustomSkies",win)));
        actions.Children.Add(make("Open config folder",()=>Process.Start(new ProcessStartInfo(Path.Combine(appRoot,"Configs")){UseShellExecute=true})));
        actions.Children.Add(make("Open texture library",()=>Process.Start(new ProcessStartInfo(Path.Combine(appRoot,"TexturePacks")){UseShellExecute=true})));
        actions.Children.Add(make("Open sky library",()=>Process.Start(new ProcessStartInfo(Path.Combine(appRoot,"CustomSkies")){UseShellExecute=true})));
        DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);DockPanel.SetDock(actions,Dock.Top);root.Children.Add(actions);
        var body=new Grid{Margin=new Thickness(0,12,0,0)};body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(260)});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        Grid.SetColumnSpan(selected,2);body.Children.Add(selected);Grid.SetRow(list,1);body.Children.Add(list);Grid.SetColumn(editor,1);Grid.SetRow(editor,1);body.Children.Add(editor);root.Children.Add(body);win.Content=root;
        list.ItemsSource=configs;if(configs.Count>0)list.SelectedIndex=0;win.ShowDialog();
    }


    private void ImportAssetFolder(string libraryName, Window owner)
    {
        var dialog = new OpenFolderDialog { Title = "Choose a folder containing your own creator assets", Multiselect = false };
        if (dialog.ShowDialog(owner) != true) return;
        var source = dialog.FolderName;
        var name = Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(name)) name = "ImportedPack";
        var destination = Path.Combine(appRoot, libraryName, name);
        try
        {
            if (Directory.Exists(destination))
            {
                if (MessageBox.Show(owner, $"Replace the local library copy '{name}'?", "Replace pack", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                Directory.Delete(destination, true);
            }
            CopyFolder(source, destination);
            StatusText.Text = $"Imported {name} into {libraryName}";
            ScanCache();
        }
        catch (Exception ex) { MessageBox.Show(owner, ex.Message, "Import failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private static void CopyFolder(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var dir in Directory.GetDirectories(source)) CopyFolder(dir, Path.Combine(destination, Path.GetFileName(dir)));
    }

    private void Browse_Click(object s,RoutedEventArgs e){activeChip="All";ApplyFilters();BuildCategoryChips();StatusText.Text="Browse • read-only local cache explorer";}
    private void Manage_Click(object s,RoutedEventArgs e)=>ShowConfigManager();
    private void Flags_Click(object s,RoutedEventArgs e)=>ShowFlagsWindow();
    private void ShowFlagsWindow()
    {
        var path=Path.Combine(appRoot,"flags.json");List<FlagItem> flags=new();try{if(File.Exists(path))flags=JsonSerializer.Deserialize<List<FlagItem>>(File.ReadAllText(path))??new();}catch{}
        var win=new Window{Title="RBXCACHE • FFlags",Owner=this,Width=760,Height=600,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(13,9,19)),Foreground=System.Windows.Media.Brushes.White};var panel=new DockPanel{Margin=new Thickness(16)};var top=new StackPanel();top.Children.Add(new TextBlock{Text="FFlags",FontSize=26,FontWeight=FontWeights.Bold,Foreground=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(199,164,255))});top.Children.Add(new TextBlock{Text="Local flag profiles. Only Roblox-published allowlisted flags may be exported to Player settings.",Foreground=System.Windows.Media.Brushes.LightGray,Margin=new Thickness(0,5,0,10)});DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        var grid=new DataGrid{AutoGenerateColumns=false,ItemsSource=flags,CanUserAddRows=false};grid.Columns.Add(new DataGridCheckBoxColumn{Header="On",Binding=new System.Windows.Data.Binding("Enabled"){Mode=System.Windows.Data.BindingMode.TwoWay}});grid.Columns.Add(new DataGridTextColumn{Header="Flag",Binding=new System.Windows.Data.Binding("Name"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});grid.Columns.Add(new DataGridTextColumn{Header="Value",Binding=new System.Windows.Data.Binding("Value"),Width=120});panel.Children.Add(grid);
        var buttons=new WrapPanel();Button b(string t,Action a){var x=new Button{Content=t};x.Click+=(_,_)=>a();return x;}buttons.Children.Add(b("Import JSON",()=>{var d=new OpenFileDialog{Filter="JSON (*.json)|*.json"};if(d.ShowDialog(win)==true)try{var loaded=JsonSerializer.Deserialize<List<FlagItem>>(File.ReadAllText(d.FileName))??new();flags.Clear();flags.AddRange(loaded);grid.ItemsSource=null;grid.ItemsSource=flags;}catch(Exception ex){MessageBox.Show(win,ex.Message,"Import failed");}}));buttons.Children.Add(b("Export JSON",()=>{var d=new SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="rbxcache-flags.json"};if(d.ShowDialog(win)==true)File.WriteAllText(d.FileName,JsonSerializer.Serialize(flags,new JsonSerializerOptions{WriteIndented=true}));}));buttons.Children.Add(b("Save locally",()=>File.WriteAllText(path,JsonSerializer.Serialize(flags,new JsonSerializerOptions{WriteIndented=true}))));buttons.Children.Add(b("Apply allowlisted flags",()=>ApplyFlags(flags)));DockPanel.SetDock(buttons,Dock.Bottom);panel.Children.Add(buttons);win.Content=panel;win.ShowDialog();
    }
    private void ApplyFlags(List<FlagItem> flags)
    {
        var versionRoot=Path.Combine(robloxRoot,"Versions");string? version=null;try{version=Directory.Exists(versionRoot)?Directory.GetDirectories(versionRoot).Where(d=>File.Exists(Path.Combine(d,"RobloxPlayerBeta.exe"))).OrderByDescending(Directory.GetLastWriteTimeUtc).FirstOrDefault():null;}catch{}
        if(version==null){MessageBox.Show("Roblox Player was not detected in the standard installation folder.");return;}if(Process.GetProcessesByName("RobloxPlayerBeta").Length>0){MessageBox.Show("Close Roblox Player before applying settings.");return;}
        var configPath=Path.Combine(version,"ClientAppSettings.json");try{JsonObject obj=File.Exists(configPath)?JsonNode.Parse(File.ReadAllText(configPath)) as JsonObject??throw new InvalidDataException("Existing settings file is not a JSON object."):new JsonObject();if(File.Exists(configPath))File.Copy(configPath,configPath+".rbxcache-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),false);
            foreach(var f in flags.Where(f=>allowedFlags.Contains(f.Name))){JsonNode? val;if(f.Name.StartsWith("FFlag")||f.Name.StartsWith("DFFlag")){if(!bool.TryParse(f.Value,out var v))throw new InvalidDataException($"{f.Name} requires true/false");val=JsonValue.Create(v);}else if(f.Name.StartsWith("FInt")||f.Name.StartsWith("DFInt")){if(!int.TryParse(f.Value,out var v))throw new InvalidDataException($"{f.Name} requires an integer");val=JsonValue.Create(v);}else continue;if(f.Enabled)obj[f.Name]=val;else obj.Remove(f.Name);}File.WriteAllText(configPath,obj.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));MessageBox.Show("Allowlisted flags saved. Roblox may ignore flags not in its current official allowlist.");}catch(Exception ex){MessageBox.Show("Could not apply flags: "+ex.Message);}
    }

    private CacheEntry? Selected=>CacheGrid.SelectedItem as CacheEntry;
    private void ExportSelected_Click(object s,RoutedEventArgs e){if(Selected is not CacheEntry item)return;var d=new SaveFileDialog{FileName=item.Name,Filter="All files (*.*)|*.*"};if(d.ShowDialog()==true)try{File.Copy(item.Path,d.FileName,true);StatusText.Text="Exported a copy of "+item.Name;}catch(Exception ex){MessageBox.Show(ex.Message,"Export failed");}}
    private void OpenSelected_Click(object s,RoutedEventArgs e){if(Selected is not CacheEntry item)return;try{Process.Start(new ProcessStartInfo(item.Path){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"Open failed");}}
    private void CopyId_Click(object s,RoutedEventArgs e){if(Selected is not CacheEntry item)return;Clipboard.SetText(item.Id);StatusText.Text="Copied ID";}
    private void Reload_Click(object s,RoutedEventArgs e){UpdateRobloxStatus();ScanCache();}
    private void OpenCache_Click(object s,RoutedEventArgs e){if(Directory.Exists(robloxRoot))Process.Start(new ProcessStartInfo(robloxRoot){UseShellExecute=true});else MessageBox.Show("Roblox data folder not found.");}
    private void OpenData_Click(object s,RoutedEventArgs e)=>Process.Start(new ProcessStartInfo(appRoot){UseShellExecute=true});
    private void Quit_Click(object s,RoutedEventArgs e)=>Close();
    private void ImportConfig_Click(object s,RoutedEventArgs e)=>ShowConfigManager();
    private void ExportConfig_Click(object s,RoutedEventArgs e)=>ShowConfigManager();
    private void Live_Click(object s,RoutedEventArgs e){var w=new Window{Title="RBXCACHE • Live events",Owner=this,Width=650,Height=500,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(13,9,19)),Foreground=System.Windows.Media.Brushes.White,Content=new ListBox{ItemsSource=liveEvents,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(13,9,19)),Foreground=System.Windows.Media.Brushes.White}};w.ShowDialog();}
    private void ClearLive_Click(object s,RoutedEventArgs e){liveEvents.Clear();StatusText.Text="Live event list cleared";}
    private void Watch_Click(object s,RoutedEventArgs e){watchEnabled=!watchEnabled;foreach(var w in watchers)w.EnableRaisingEvents=watchEnabled;WatchState.Text=watchEnabled?"● Watching cache":"● Cache watch paused";}
    private void ClearFilters_Click(object s,RoutedEventArgs e){SearchBox.Clear();TypeFilter.SelectedIndex=0;CategoryFilter.SelectedIndex=0;activeChip="All";ApplyFilters();BuildCategoryChips();}
    private void About_Click(object s,RoutedEventArgs e)=>MessageBox.Show("RBXCACHE 2.0\nLocal cache explorer, JSON config library and creator asset organizer.\nCache browsing is read-only; exporting makes a copy. No Roblox client injection or asset replacement.","About RBXCACHE");
    private void Filter_Changed(object s,RoutedEventArgs e){if(IsLoaded)ApplyFilters();}
}
