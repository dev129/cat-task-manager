using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CatTaskManager;

/// <summary>One row in the process table, updated in place so selection and scroll stay put.</summary>
public sealed class ProcRow : INotifyPropertyChanged
{
    public int Pid { get; init; }
    public string Name { get; init; } = "";
    public bool Protected { get; init; }

    double cpu; long mem;
    public double Cpu { get => cpu; set { if (cpu != value) { cpu = value; On(); } } }
    public long MemoryBytes { get => mem; set { if (mem != value) { mem = value; On(); On(nameof(MemoryMb)); } } }
    public double MemoryMb => mem / 1048576.0;

    public event PropertyChangedEventHandler? PropertyChanged;
    void On([CallerMemberName] string? p = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
}
