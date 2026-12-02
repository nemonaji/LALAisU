using LALAisU.Core;
using static LALAisU.Native;

namespace LALAisU;

/// <summary>눌러서 키(또는 동시에 누르는 키 묶음)를 입력받는 칸. 오른쪽 클릭이면 비운다.</summary>
sealed class KeyBox : Control
{
    List<int> keys = new();
    bool capturing;
    readonly HashSet<int> held = new();
    readonly List<int> captured = new();

    public KeyBox()
    {
        SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Size = new Size(160, 28);
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public KeyBinding Binding
    {
        get => new(keys.ToArray());
        set { keys = value.Keys.ToList(); Invalidate(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Right)
        {
            capturing = false;
            keys.Clear();
        }
        else
        {
            capturing = true;
            held.Clear();
            captured.Clear();
        }
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        capturing = false;
        Invalidate();
    }

    // 입력받는 동안에는 Tab·Enter·Alt 같은 키도 창이 가로채지 않게 한다
    public override bool PreProcessMessage(ref Message msg) =>
        capturing ? false : base.PreProcessMessage(ref msg);

    protected override void WndProc(ref Message m)
    {
        if (capturing && m.Msg is WM_KEYDOWN or WM_SYSKEYDOWN or WM_KEYUP or WM_SYSKEYUP)
        {
            int vk = RealVk(m);
            bool isDown = m.Msg is WM_KEYDOWN or WM_SYSKEYDOWN;
            if (isDown)
            {
                if (vk == Vk.Escape && captured.Count == 0) { capturing = false; Invalidate(); return; }
                held.Add(vk);
                if (!captured.Contains(vk)) captured.Add(vk);
            }
            else
            {
                held.Remove(vk);
                if (held.Count == 0 && captured.Count > 0)
                {
                    // 보조키(Shift·Ctrl·Alt·~)를 앞에 두면 읽기 쉽다
                    keys = captured.OrderBy(k => IsModifier(k) ? 0 : 1).ToList();
                    capturing = false;
                }
            }
            Invalidate();
            return;
        }
        base.WndProc(ref m);
    }

    static bool IsModifier(int vk) => vk is Vk.Shift or Vk.Control or Vk.Alt or Vk.Oem3;

    static int RealVk(Message m)
    {
        int vk = (int)(long)m.WParam;
        long lp = (long)m.LParam;
        int scan = (int)((lp >> 16) & 0xFF);
        bool extended = ((lp >> 24) & 1) != 0;
        // 한글 입력기가 켜져 있으면 VK_PROCESSKEY(0xE5)로 오므로 스캔 코드로 되찾는다
        if (vk == 0xE5 && scan != 0)
        {
            var mapped = (int)MapVirtualKey((uint)(scan | (extended ? 0xE000 : 0)), MAPVK_VSC_TO_VK_EX);
            if (mapped != 0) vk = mapped;
        }
        // 왼쪽/오른쪽 Shift 등은 Raw Input과 같게 하나로 맞춘다
        return vk switch
        {
            0xA0 or 0xA1 => Vk.Shift,
            0xA2 or 0xA3 => Vk.Control,
            0xA4 or 0xA5 => Vk.Alt,
            _ => vk,
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = ClientRectangle;
        var back = capturing ? Color.FromArgb(255, 248, 220) : SystemColors.Window;
        using (var b = new SolidBrush(back)) g.FillRectangle(b, r);
        var border = capturing ? Color.DarkOrange : Focused ? SystemColors.Highlight : SystemColors.ControlDark;
        using (var p = new Pen(border)) g.DrawRectangle(p, 0, 0, r.Width - 1, r.Height - 1);

        string label;
        Color fore = SystemColors.WindowText;
        if (capturing)
            label = captured.Count > 0 ? string.Join(" + ", captured.Select(Vk.Name)) : "키를 누르세요…";
        else if (keys.Count == 0)
        {
            label = "없음";
            fore = SystemColors.GrayText;
        }
        else label = string.Join(" + ", keys.Select(Vk.Name));

        TextRenderer.DrawText(g, label, Font, r, fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
    }
}
