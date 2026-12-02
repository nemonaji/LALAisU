using LALAisU.Core;

namespace LALAisU;

/// <summary>
/// 게임 위에 떠 있는 작은 알림 창. 따로 뜨는 창이라 게임 화면에 그리지 않고,
/// 눌러도 게임에서 포커스를 빼앗지 않는다. 끌어서 옮길 수 있다.
/// </summary>
sealed class AlertWindow : Form
{
    readonly Label text;
    readonly Label close;

    public event Action? DismissRequested;
    public event Action<Point>? Moved;

    public AlertWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(178, 34, 34);
        ForeColor = Color.White;
        Padding = new Padding(14, 10, 34, 12);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("맑은 고딕", 13f, FontStyle.Bold);

        text = new Label { AutoSize = true, Location = new Point(14, 10), BackColor = Color.Transparent };
        close = new Label
        {
            Text = "×",
            AutoSize = true,
            Font = new Font("맑은 고딕", 13f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent,
        };
        close.Click += (_, _) => DismissRequested?.Invoke();
        Controls.Add(text);
        Controls.Add(close);

        foreach (Control c in new Control[] { this, text }) c.MouseDown += Drag;
        Layout += (_, _) => close.Location = new Point(ClientSize.Width - close.Width - 8, 6);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST;
            return cp;
        }
    }

    void Drag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        Native.ReleaseCapture();
        Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
        Moved?.Invoke(Location);
    }

    public static string Describe(AlertKind k, AppSettings s) => k switch
    {
        AlertKind.BackToBossAfterReward => $"보스 세팅으로 안 바꿨어요 ({s.BossSetting})\n   보상방에서 사냥 세팅 그대로 나왔어요",
        AlertKind.BossBuffWithHuntSetting => $"보스 세팅으로 안 바꿨어요 ({s.BossSetting})\n   사냥 세팅으로 보스 버프를 돌렸어요",
        AlertKind.HuntWithBossSetting => $"사냥 세팅으로 안 바꿨어요 ({s.HuntSetting})",
        AlertKind.HuntBuffMissing => $"사냥용 버프를 안 돌렸어요 ({s.HuntBuff})",
        _ => k.ToString(),
    };

    public void ShowAlerts(IEnumerable<string> lines, Point? at)
    {
        text.Text = string.Join("\n", lines.Select(l => "⚠ " + l));
        if (!Visible)
        {
            Location = at ?? DefaultLocation();
            Show();
        }
        PerformLayout();
    }

    Point DefaultLocation()
    {
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        return new Point(area.Left + (area.Width - 420) / 2, area.Top + 80);
    }
}
