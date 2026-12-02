namespace LALAisU.Core;

/// <summary>윈도우 가상 키 코드(VK) 중 기본값과 이름 표시에 쓰는 것들.</summary>
public static class Vk
{
    public const int Backspace = 0x08, Tab = 0x09, Return = 0x0D;
    public const int Shift = 0x10, Control = 0x11, Alt = 0x12;
    public const int CapsLock = 0x14, Escape = 0x1B, Space = 0x20;
    public const int PageUp = 0x21, PageDown = 0x22, End = 0x23, Home = 0x24;
    public const int Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
    public const int Insert = 0x2D, Delete = 0x2E;
    public const int D0 = 0x30, D1 = 0x31, D2 = 0x32;
    public const int F1 = 0x70, F8 = 0x77;
    public const int Oem3 = 0xC0; // ` ~

    public static string Name(int vk) => vk switch
    {
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
        >= 0x60 and <= 0x69 => "Num" + (vk - 0x60),
        Backspace => "Backspace",
        Tab => "Tab",
        Return => "Enter",
        Shift or 0xA0 or 0xA1 => "Shift",
        Control or 0xA2 or 0xA3 => "Ctrl",
        Alt or 0xA4 or 0xA5 => "Alt",
        CapsLock => "CapsLock",
        Escape => "Esc",
        Space => "Space",
        PageUp => "PgUp",
        PageDown => "PgDn",
        End => "End",
        Home => "Home",
        Left => "←",
        Up => "↑",
        Right => "→",
        Down => "↓",
        Insert => "Ins",
        Delete => "Del",
        0x15 => "한/영",
        0x19 => "한자",
        0x6A => "Num*",
        0x6B => "Num+",
        0x6D => "Num-",
        0x6E => "Num.",
        0x6F => "Num/",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        Oem3 => "~",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"0x{vk:X2}",
    };
}
