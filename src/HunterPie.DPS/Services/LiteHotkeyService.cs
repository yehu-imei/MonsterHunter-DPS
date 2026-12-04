using HunterPie.Core.Input;
using HunterPie.Platforms.Windows.Api.User;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace HunterPie.DPS.Services;

/// <summary>
/// Registers global Win32 hotkeys on the overlay window handle.
/// </summary>
internal sealed class LiteHotkeyService : IHotkeyService, IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private readonly Dictionary<int, Action> _hotkeys = new();
    private readonly Random _random = new();
    private HwndSource? _source;

    public void Setup(HwndSource source)
    {
        if (_source is not null)
            return;

        _source = source;
        _source.AddHook(HwndHook);
    }

    public int Register(string hotkey, Action callback)
    {
        if (_source is null || string.IsNullOrWhiteSpace(hotkey) || hotkey == "None")
            return 0;

        if (ParseHotkey(hotkey) is not { } combo || combo == (0, 0))
            return -1;

        int id = _random.Next(1, 0xBFFF);
        while (_hotkeys.ContainsKey(id))
            id = _random.Next(1, 0xBFFF);

        if (!User32.RegisterHotKey(_source.Handle, id, combo.Modifiers, combo.VirtualKey))
            return -1;

        _hotkeys[id] = callback;
        return id;
    }

    public void Unregister(int id)
    {
        if (_source is null || !_hotkeys.Remove(id))
            return;

        User32.UnregisterHotKey(_source.Handle, id);
    }

    private nint HwndHook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg != WM_HOTKEY)
            return nint.Zero;

        int id = (int)wParam;
        if (_hotkeys.TryGetValue(id, out Action? action))
        {
            action();
            handled = true;
        }

        return nint.Zero;
    }

    private static (int Modifiers, int VirtualKey)? ParseHotkey(string keys)
    {
        string[] parts = keys.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        int modifiers = 0x4000; // MOD_NOREPEAT
        int vKey = 0;

        foreach (string part in parts)
        {
            switch (part.ToLowerInvariant())
            {
                case "alt":
                    modifiers |= 0x0001;
                    break;
                case "ctrl":
                case "control":
                    modifiers |= 0x0002;
                    break;
                case "shift":
                    modifiers |= 0x0004;
                    break;
                default:
                    string normalized = part.Length == 1 && char.IsDigit(part[0]) ? $"D{part}" : part;
                    if (!Enum.TryParse(normalized, ignoreCase: true, out System.Windows.Input.Key key))
                        return null;
                    vKey = System.Windows.Input.KeyInterop.VirtualKeyFromKey(key);
                    break;
            }
        }

        return vKey == 0 ? null : (modifiers, vKey);
    }

    public void Dispose()
    {
        if (_source is null)
            return;

        foreach (int id in _hotkeys.Keys.ToArray())
            User32.UnregisterHotKey(_source.Handle, id);

        _hotkeys.Clear();
        _source.RemoveHook(HwndHook);
    }
}
