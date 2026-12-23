using System.Runtime.InteropServices;
using Godot;

namespace TidyRoom.App;

/// <summary>Constrain the Windows client area before the OS applies a border drag.</summary>
internal sealed class WindowAspect : IDisposable
{
    private const int MinUnits = 80; // 1280 x 720
    private static readonly Vector2I Ratio = new(16, 9);
    private readonly Window _window;
    private readonly nint _handle;
    private readonly SubclassProc _callback;
    private Vector2I _lastSize;
    private Vector2I _dragStart;

    public WindowAspect(Window window)
    {
        _window = window;
        _callback = OnWindowMessage;
        _handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, window.GetWindowId());
        // Maximizing to the taskbar's work area would change the aspect ratio.
        // The in-game fullscreen toggle remains available.
        window.MaximizeDisabled = true;
        window.MinSize = Ratio * MinUnits;
        _lastSize = window.Size;
        if (!SetWindowSubclass(_handle, _callback, 1, 0))
            GD.PushWarning("Window resize will be constrained after the drag.");
        window.SizeChanged += OnSizeChanged;
        OnSizeChanged();
    }

    public void Dispose()
    {
        _window.SizeChanged -= OnSizeChanged;
        RemoveWindowSubclass(_handle, _callback, 1);
    }

    // Also cover OS snap, startup overrides and returning from fullscreen.
    private void OnSizeChanged()
    {
        if (_window.Mode != Window.ModeEnum.Windowed) return;
        Vector2I size = _window.Size;
        Vector2I delta = (size - _lastSize).Abs();
        _lastSize = Fit(size, delta.Y > delta.X);
        if (size != _lastSize) _window.Size = _lastSize;
    }

    private static Vector2I Fit(Vector2I size, bool byHeight)
    {
        int units = byHeight ? (size.Y + 4) / 9 : (size.X + 8) / 16;
        return Ratio * Math.Max(units, MinUnits);
    }

    private const uint WmEnterSizeMove = 0x0231;
    private const uint WmSizing = 0x0214;
    private enum Edge { Left = 1, Right, Top, TopLeft, TopRight, Bottom, BottomLeft, BottomRight }

    private nint OnWindowMessage(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        if (message == WmEnterSizeMove) _dragStart = _lastSize;
        if (message != WmSizing)
            return DefSubclassProc(hwnd, message, wParam, lParam);

        // WM_SIZING supplies the outer rectangle. Keep the opposite corner fixed.
        var rect = Marshal.PtrToStructure<WindowRect>(lParam);
        var frame = _window.GetSizeWithDecorations() - _window.Size;
        var client = new Vector2I(rect.Right - rect.Left, rect.Bottom - rect.Top) - frame;
        var edge = (Edge)wParam;
        // Compare corner motion with the start, not with the last constrained frame.
        Vector2I delta = (client - _dragStart).Abs();
        bool byHeight = edge is Edge.Top or Edge.Bottom ||
            (edge is not (Edge.Left or Edge.Right) && delta.Y > delta.X);
        Vector2I outer = Fit(client, byHeight) + frame;
        if (edge is Edge.Left or Edge.TopLeft or Edge.BottomLeft) rect.Left = rect.Right - outer.X;
        else rect.Right = rect.Left + outer.X;
        if (edge is Edge.Top or Edge.TopLeft or Edge.TopRight) rect.Top = rect.Bottom - outer.Y;
        else rect.Bottom = rect.Top + outer.Y;
        Marshal.StructureToPtr(rect, lParam, false);
        return 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect { public int Left, Top, Right, Bottom; }
    private delegate nint SubclassProc(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint id, nuint data);
    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint id);
    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nuint wParam, nint lParam);
}
