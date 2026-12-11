using System.ComponentModel;
using System.Runtime.CompilerServices;
namespace RBXCache;

public sealed class FlagItem : INotifyPropertyChanged
{
    private bool _enabled;
    public string Name { get; set; } = "";
    public string Value { get; set; } = "true";
    public bool Enabled
    {
        get => _enabled;
        set { if (_enabled != value) { _enabled = value; OnPropertyChanged(); } }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
public sealed class PackItem
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Texture";
    public string Folder { get; set; } = "";
}
