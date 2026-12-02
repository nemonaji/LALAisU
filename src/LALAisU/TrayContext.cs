using System.Media;
using LALAisU.Core;

namespace LALAisU;

/// <summary>트레이에 상주하면서 입력 감지·세팅 판단·알림·스크린샷 이동을 묶는다.</summary>
sealed class TrayContext : ApplicationContext
{
    // 시험할 땐 LALAISU_DATA 로 다른 폴더를 쓰게 해서 실제 설정을 건드리지 않는다
    static readonly string SettingsPath = Path.Combine(
        Environment.GetEnvironmentVariable("LALAISU_DATA") is { Length: > 0 } dir
            ? dir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LALAisU"),
        "settings.json");

    AppSettings settings;
    readonly SettingGuard guard;
    readonly InputInterpreter interpreter;
    readonly GameWindowCheck gameCheck;
    readonly RawInputListener input;
    readonly AlertWindow alert;
    readonly ScreenshotMover mover = new();
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer timer;
    readonly Icon normalIcon = AppIcon.Create(), warnIcon = AppIcon.Create(true);
    readonly ToolStripMenuItem guardItem, moverItem, moveNowItem;
    readonly SynchronizationContext ui;

    HashSet<AlertKind> shown = new();
    bool previewing;
    SettingsForm? openSettings;

    public TrayContext()
    {
        ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        settings = AppSettings.Load(SettingsPath, out bool existed);
        guard = new SettingGuard(settings);
        interpreter = new InputInterpreter(settings);
        gameCheck = new GameWindowCheck(settings.GameProcessName);

        alert = new AlertWindow();
        alert.DismissRequested += () =>
        {
            if (previewing) return;
            guard.Dismiss(guard.Active);
        };
        alert.Moved += p =>
        {
            settings.AlertX = p.X;
            settings.AlertY = p.Y;
            openSettings?.SetAlertPosition(p);
            SaveSettings();
        };

        guardItem = new ToolStripMenuItem("세팅 알림", null, (_, _) => Toggle(s => s.GuardEnabled = !s.GuardEnabled));
        moverItem = new ToolStripMenuItem("스크린샷 옮기기", null, (_, _) => Toggle(s => s.MoverEnabled = !s.MoverEnabled));
        moveNowItem = new ToolStripMenuItem("스크린샷 지금 옮기기", null, (_, _) => mover.MoveNow());
        var menu = new ContextMenuStrip();
        menu.Items.Add("설정…", null, (_, _) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(guardItem);
        menu.Items.Add(moverItem);
        menu.Items.Add(moveNowItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("끝내기", null, (_, _) => ExitThread());

        tray = new NotifyIcon { Icon = normalIcon, ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => OpenSettings();

        input = new RawInputListener();
        input.KeyDown += OnKeyDown;
        input.KeyUp += OnKeyUp;
        input.LeftClick += OnClick;

        guard.Changed += Refresh;
        mover.Failed += (name, why) => ui.Post(_ =>
            tray.ShowBalloonTip(5000, "스크린샷을 못 옮겼어요", $"{name}\n{why}", ToolTipIcon.Warning), null);

        timer = new System.Windows.Forms.Timer { Interval = 250 };
        timer.Tick += (_, _) => guard.Tick(DateTime.Now);
        timer.Start();

        ApplyMover();
        Refresh();

        if (!existed) ui.Post(_ => OpenSettings(), null); // 처음 켜면 키부터 맞추게
    }

    void OnKeyDown(int vk)
    {
        if (!settings.GuardEnabled) return;
        if (!gameCheck.IsGameInFront()) return;
        var now = DateTime.Now;
        foreach (var a in interpreter.KeyDown(vk, now)) guard.Handle(a, now);
    }

    // 게임 창에서 누른 키만 기억하므로 뗄 때는 앞 창을 따지지 않는다
    void OnKeyUp(int vk)
    {
        var now = DateTime.Now;
        var actions = interpreter.KeyUp(vk, now);
        if (!settings.GuardEnabled) return;
        foreach (var a in actions) guard.Handle(a, now);
    }

    void OnClick()
    {
        if (!settings.GuardEnabled) return;
        if (!gameCheck.IsGameInFront()) return;
        guard.Handle(GameAction.Click, DateTime.Now);
    }

    void Refresh()
    {
        var setting = guard.Current switch
        {
            GearSetting.Boss => "보스 세팅",
            GearSetting.Hunt => "사냥 세팅",
            _ => "세팅 모름",
        };
        tray.Text = settings.GuardEnabled ? $"LALAisU · {setting}" : "LALAisU · 알림 꺼짐";
        guardItem.Checked = settings.GuardEnabled;
        moverItem.Checked = settings.MoverEnabled && mover.Running;
        moveNowItem.Enabled = mover.Running;

        var active = settings.GuardEnabled ? guard.Active.ToHashSet() : new HashSet<AlertKind>();
        tray.Icon = active.Count > 0 ? warnIcon : normalIcon;

        if (previewing) return;
        if (active.Count == 0)
        {
            alert.Hide();
        }
        else
        {
            var order = Enum.GetValues<AlertKind>().Where(active.Contains);
            alert.ShowAlerts(order.Select(k => AlertWindow.Describe(k, settings)), SavedAlertPoint());
            if (settings.PlaySound && active.Except(shown).Any()) SystemSounds.Exclamation.Play();
        }
        shown = active;
    }

    Point? SavedAlertPoint()
    {
        if (settings.AlertX is not { } x || settings.AlertY is not { } y) return null;
        var p = new Point(x, y);
        // 모니터 구성이 바뀌어 화면 밖이면 기본 위치로
        return Screen.AllScreens.Any(sc => sc.WorkingArea.Contains(p)) ? p : null;
    }

    void Preview(bool on)
    {
        previewing = on;
        if (on)
        {
            alert.Hide();
            alert.ShowAlerts(new[] { "알림 창 위치 (끌어서 옮기세요)" }, SavedAlertPoint());
        }
        else
        {
            alert.Hide();
            shown.Clear();
            Refresh();
        }
    }

    void OpenSettings()
    {
        if (openSettings != null)
        {
            openSettings.Activate();
            return;
        }
        using var form = new SettingsForm(settings, Preview);
        openSettings = form;
        var result = form.ShowDialog();
        openSettings = null;
        if (result != DialogResult.OK) return;

        settings = form.Result;
        guard.Apply(settings);
        interpreter.Apply(settings);
        interpreter.Reset();
        gameCheck.SetProcessName(settings.GameProcessName);
        SaveSettings();
        ApplyMover();
        Refresh();
    }

    void Toggle(Action<AppSettings> change)
    {
        change(settings);
        SaveSettings();
        ApplyMover();
        Refresh();
    }

    void ApplyMover()
    {
        if (!settings.MoverEnabled)
        {
            mover.Stop();
            return;
        }
        if (mover.Start(settings) is { } problem)
            tray.ShowBalloonTip(5000, "스크린샷 옮기기를 시작하지 못했어요", problem, ToolTipIcon.Warning);
    }

    void SaveSettings()
    {
        try { settings.Save(SettingsPath); }
        catch (Exception e)
        {
            tray.ShowBalloonTip(5000, "설정을 저장하지 못했어요", e.Message, ToolTipIcon.Warning);
        }
    }

    protected override void ExitThreadCore()
    {
        timer.Stop();
        mover.Dispose();
        input.Dispose();
        tray.Visible = false;
        tray.Dispose();
        alert.Dispose();
        base.ExitThreadCore();
    }
}
