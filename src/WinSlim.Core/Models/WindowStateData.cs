namespace WinSlim.Core.Models;

// State posisi, ukuran, dan status Maximized jendela yang disimpan di data/window-state.json
public sealed class WindowStateData
{
    public int X { get; set; } = 100;
    public int Y { get; set; } = 80;
    public double Width { get; set; } = 1280;
    public double Height { get; set; } = 800;
    public bool IsMaximized { get; set; }
    public bool HasCustomPosition { get; set; }
}

// Representasi area kerja monitor (piksel fisik + skala DPI) untuk validasi agar jendela tidak muncul di luar layar
public readonly record struct ScreenBoundsRect(int X, int Y, int Width, int Height, double Scaling = 1.0);
