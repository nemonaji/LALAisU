using System.Runtime.InteropServices;
using static LALAisU.Native;

namespace LALAisU;

/// <summary>
/// 윈도우 Raw Input으로 키보드·마우스 입력을 "받기만" 한다.
/// 후킹처럼 입력 흐름에 끼어들지 않으므로 키를 막거나 바꾸거나 보낼 수 없다.
/// </summary>
sealed class RawInputListener : NativeWindow, IDisposable
{
    public event Action<int>? KeyDown;
    public event Action<int>? KeyUp;
    public event Action? LeftClick;

    static readonly uint HeaderSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();

    public RawInputListener()
    {
        CreateHandle(new CreateParams { Caption = "LALAisU_input" });
        var devices = new[]
        {
            new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x06, Flags = RIDEV_INPUTSINK, Target = Handle }, // 키보드
            new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x02, Flags = RIDEV_INPUTSINK, Target = Handle }, // 마우스
        };
        if (!RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
            throw new InvalidOperationException("입력 감지를 시작하지 못했어요. (오류 " + Marshal.GetLastWin32Error() + ")");
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_INPUT) Read(m.LParam);
        base.WndProc(ref m);
    }

    void Read(IntPtr hRaw)
    {
        uint size = 0;
        GetRawInputData(hRaw, RID_INPUT, IntPtr.Zero, ref size, HeaderSize);
        if (size == 0) return;
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(hRaw, RID_INPUT, buf, ref size, HeaderSize) != size) return;
            var header = Marshal.PtrToStructure<RAWINPUTHEADER>(buf);
            var data = buf + (int)HeaderSize;

            if (header.Type == RIM_TYPEKEYBOARD)
            {
                // RAWKEYBOARD: MakeCode(2) Flags(2) Reserved(2) VKey(2) Message(4) ExtraInformation(4)
                ushort flags = (ushort)Marshal.ReadInt16(data, 2);
                int vk = (ushort)Marshal.ReadInt16(data, 6);
                if (vk == 0 || vk == 0xFF) return; // 가짜 키
                if ((flags & RI_KEY_BREAK) != 0) KeyUp?.Invoke(vk);
                else KeyDown?.Invoke(vk);
            }
            else if (header.Type == RIM_TYPEMOUSE)
            {
                // RAWMOUSE: usFlags(2) 정렬(2) usButtonFlags(2) usButtonData(2) …
                ushort buttons = (ushort)Marshal.ReadInt16(data, 4);
                if ((buttons & RI_MOUSE_LEFT_BUTTON_DOWN) != 0) LeftClick?.Invoke();
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    public void Dispose() => DestroyHandle();
}
