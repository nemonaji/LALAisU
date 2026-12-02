using LALAisU.Core;
using Microsoft.Win32;

namespace LALAisU;

/// <summary>설정 창. 설명은 ⓘ에 마우스를 올리면 보인다.</summary>
sealed class SettingsForm : Form
{
    readonly AppSettings s;
    readonly ToolTip tip = new() { AutoPopDelay = 30000, InitialDelay = 200 };
    readonly Action<bool> previewAlert;

    // 세팅 알림
    readonly CheckBox guardEnabled = new() { Text = "세팅 알림 켜기", AutoSize = true };
    readonly KeyBox switchPrefix = new();
    readonly ComboBox bossSlot = SlotBox(), huntSlot = SlotBox();
    readonly KeyBox bossBuff = new(), huntBuff = new();
    readonly KeyBox solJanus = new(), erda = new();
    readonly FlowLayoutPanel huntOnlyPanel = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
    readonly KeyBox interact = new(), confirm = new();
    readonly CheckBox clickExit = new() { Text = "마우스 클릭도 포탈 나가기로 보기", AutoSize = true };
    readonly NumericUpDown rewardMinutes = Num(1, 120, 0);
    readonly NumericUpDown exitDelay = Num(0, 60, 1);
    readonly NumericUpDown interactSeconds = Num(1, 120, 0);
    readonly NumericUpDown grace = Num(0, 120, 0);
    readonly TextBox processName = new() { Width = 160 };
    readonly CheckBox sound = new() { Text = "알림 소리", AutoSize = true };
    readonly CheckBox preview = new() { Text = "알림 창 보기 (끌어서 위치 옮기기)", AutoSize = true, Appearance = Appearance.Button };

    // 스크린샷
    readonly CheckBox moverEnabled = new() { Text = "스크린샷 옮기기 켜기", AutoSize = true };
    readonly TextBox source = new() { Width = 300 };
    readonly TextBox dest = new() { Width = 300 };
    readonly CheckBox monthFolder = new() { Text = "월별 폴더로 나누기 (예: 2026-05)", AutoSize = true };
    readonly CheckBox moveExisting = new() { Text = "켤 때 남아 있는 스크린샷도 옮기기", AutoSize = true };
    readonly CheckBox realtime = new() { Text = "새로 찍히면 바로 옮기기 (실시간)", AutoSize = true };
    readonly CheckBox levelSeparate = new() { Text = "다른 폴더 사용", AutoSize = true };
    readonly CheckBox otherSeparate = new() { Text = "다른 폴더 사용", AutoSize = true };
    readonly TextBox otherDest = new() { Width = 300 };
    bool memoryWarned;
    readonly CheckBox achievementSeparate = new() { Text = "다른 폴더 사용", AutoSize = true };
    readonly CheckBox collectionSeparate = new() { Text = "다른 폴더 사용", AutoSize = true };
    readonly TextBox levelDest = new() { Width = 300 };
    readonly TextBox achievementDest = new() { Width = 300 };
    readonly TextBox collectionDest = new() { Width = 300 };

    // 공통
    readonly CheckBox startup = new() { Text = "윈도우 시작할 때 실행", AutoSize = true };

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "LALAisU";

    public AppSettings Result => s;

    public SettingsForm(AppSettings current, Action<bool> previewAlert)
    {
        s = current.Clone();
        this.previewAlert = previewAlert;

        Text = "LALAisU 설정";
        Font = new Font("맑은 고딕", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Icon = AppIcon.Create();

        var tabs = new TabControl { Dock = DockStyle.Fill, Width = 560, Height = 610 };
        tabs.TabPages.Add(GuardPage());
        tabs.TabPages.Add(MoverPage());

        var ok = new Button { Text = "저장", AutoSize = true, DialogResult = DialogResult.None };
        var cancel = new Button { Text = "취소", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) => Save();
        CancelButton = cancel;

        var bottom = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Bottom,
            AutoSize = true,
            Padding = new Padding(8),
        };
        bottom.Controls.Add(cancel);
        bottom.Controls.Add(ok);
        var left = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 40, 0) };
        left.Controls.Add(startup);
        bottom.Controls.Add(left);

        var root = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(8) };
        root.Controls.Add(tabs);
        root.Controls.Add(bottom);
        Controls.Add(root);

        loading = true;
        LoadValues();
        loading = false;
        preview.CheckedChanged += (_, _) => previewAlert(preview.Checked);
        FormClosed += (_, _) => previewAlert(false);
    }

    static ComboBox SlotBox()
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 60 };
        for (int i = 1; i <= 5; i++) c.Items.Add(i);
        return c;
    }

    static int SlotOf(ComboBox c) => c.SelectedItem is int i ? i : 0;

    KeyBox AddHuntOnlyKey(KeyBinding binding)
    {
        var box = new KeyBox { Binding = binding, Margin = new Padding(0, 0, 0, 4) };
        huntOnlyPanel.Controls.Add(box);
        return box;
    }

    static NumericUpDown Num(decimal min, decimal max, int decimals) => new()
    {
        Minimum = min,
        Maximum = max,
        DecimalPlaces = decimals,
        Increment = decimals > 0 ? 0.5m : 1,
        Width = 80,
        TextAlign = HorizontalAlignment.Right,
    };

    Label Info(string text)
    {
        var l = new Label { Text = "ⓘ", AutoSize = true, ForeColor = Color.SteelBlue, Cursor = Cursors.Help, Margin = new Padding(4, 6, 0, 0) };
        tip.SetToolTip(l, text);
        return l;
    }

    static Label Head(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font("맑은 고딕", 10f, FontStyle.Bold),
        Margin = new Padding(0, 14, 0, 4),
    };

    sealed class Grid : TableLayoutPanel
    {
        public Grid()
        {
            ColumnCount = 3;
            AutoSize = true;
            Dock = DockStyle.Top;
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }

        public void Row(string label, Control c, Control? info = null)
        {
            Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
            c.Margin = new Padding(0, 2, 0, 2);
            Controls.Add(c);
            Controls.Add(info ?? new Label { AutoSize = true });
        }

        public void Full(Control c, Control? info = null)
        {
            var flow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
            flow.Controls.Add(c);
            if (info != null) flow.Controls.Add(info);
            Controls.Add(flow);
            SetColumnSpan(flow, 3);
        }

        public void Heading(Label h)
        {
            Controls.Add(h);
            SetColumnSpan(h, 3);
        }
    }

    TabPage GuardPage()
    {
        var page = new TabPage("세팅 알림") { AutoScroll = true, Padding = new Padding(12) };
        var g = new Grid();

        g.Full(guardEnabled, Info(
            "메이플이 맨 앞에 있을 때 아래 키를 몇 번, 언제 눌렀는지만 봐요.\n" +
            "키를 보내거나 막지 않고, 화면·게임 파일·메모리는 건드리지 않아요.\n" +
            "누른 키는 어디에도 저장하거나 보내지 않아요."));

        g.Heading(Head("세팅 전환"));
        g.Row("전환 키", switchPrefix, Info(
            "게임의 세팅 전환 단축키는 '전환 키 + 숫자 1~5' 모양이에요.\n" +
            "여기엔 숫자 앞에 누르는 키만 넣으세요.\n" +
            "키 칸은 누른 뒤 실제 키를 누르면 바뀌고, 오른쪽 클릭하면 비워요."));
        g.Row("보스 세팅 번호", bossSlot);
        g.Row("사냥 세팅 번호", huntSlot);

        g.Heading(Head("버프 시퀀스"));
        g.Row("보스용 버프 키", bossBuff, Info("사냥 세팅인 채로 이 키를 누르면, 확인 여유 시간 뒤에 알려요."));
        g.Row("사냥용 버프 키", huntBuff, Info("보스를 다녀온 뒤 이 키를 안 누르고 사냥 스킬을 쓰면 알려요."));

        g.Heading(Head("사냥 스킬"));
        g.Row("솔 야누스", solJanus, Info(
            "사냥터에서만 쓰는 스킬이에요. 이 키를 누르면 사냥 중으로 보고\n" +
            "확인 여유 시간 뒤 보스 세팅이거나 사냥용 버프를 안 돌렸으면 알려요."));
        g.Row("에르다 파운틴", erda);

        var addKey = new Button { Text = "+ 키 추가", AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
        addKey.Click += (_, _) => AddHuntOnlyKey(new KeyBinding()).Focus();
        var huntOnlyCell = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        huntOnlyCell.Controls.Add(huntOnlyPanel);
        huntOnlyCell.Controls.Add(addKey);
        g.Row("사냥에서만 사용하는 키", huntOnlyCell, Info(
            "사냥터에서만 누르는 키를 원하는 만큼 넣을 수 있어요.\n" +
            "오른쪽 클릭으로 비운 칸은 저장할 때 빠져요."));

        g.Heading(Head("보상방 나가기"));
        g.Row("포탈 위 키", new Label { Text = "↑", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, Info(
            "방향키는 ↑만 포탈에 쓰여서 고정이에요.\n" +
            "밧줄 타기와 구분하려고 2초 미만으로 짧게 눌렀다 뗄 때만 나가기로 봐요.\n\n" +
            "보스 버프 뒤 정해진 시간 안에 사냥 세팅으로 바꾸면 보상방으로 보고,\n" +
            "나간 뒤에도 사냥 세팅이면 알려요."));
        g.Row("상호작용 키", interact);
        g.Row("확인 키", confirm, Info("상호작용 키를 누른 뒤 정해진 시간 안에 누르면 나가기로 봐요."));
        g.Full(clickExit, Info("포탈을 직접 클릭하거나 나가기 버튼을 클릭하는 경우예요.\n보상방에서 다른 곳을 클릭해도 나가기로 볼 수 있어요."));

        g.Heading(Head("시간"));
        g.Row("보상방으로 보는 시간 (분)", rewardMinutes, Info(
            "보스 버프 뒤 이 시간 안에 사냥 세팅으로 바꾸면 보상방이에요.\n" +
            "보상방은 5분이 지나면 쫓겨나므로, 나가는 동작을 못 잡아도\n" +
            "사냥 세팅으로 바꾼 지 5분이 지나면 알려요."));
        g.Row("나간 뒤 알림까지 (초)", exitDelay);
        g.Row("상호작용 → 확인 (초)", interactSeconds);
        g.Row("확인 여유 시간 (초)", grace, Info("스킬·버프를 먼저 쓰고 바로 세팅을 바꾸는 경우를 위해 기다리는 시간이에요."));

        g.Heading(Head("기타"));
        g.Row("게임 프로세스 이름", processName, Info("작업 관리자 '세부 정보'에 보이는 이름이에요. 보통 MapleStory예요."));
        g.Full(sound);
        g.Full(preview, Info(
            "게임을 '창 모드' 또는 '전체 창 모드'로 해야 알림이 게임 위에 보여요.\n" +
            "알림 창은 따로 뜨는 창이고, 눌러도 게임 포커스를 빼앗지 않아요."));

        page.Controls.Add(g);
        return page;
    }

    TabPage MoverPage()
    {
        var page = new TabPage("스크린샷 이동") { Padding = new Padding(12) };
        var g = new Grid();

        g.Full(moverEnabled, Info(
            "게임 저장 폴더에 Maple_YYMMDD_HHMMSS.png 모양으로 새로 생긴 파일만 옮겨요.\n" +
            "다른 파일과 게임 설정은 건드리지 않아요."));
        g.Row("게임 저장 폴더", FolderRow(source));
        g.Row("옮길 폴더", FolderRow(dest));
        g.Full(monthFolder, Info("파일 이름의 날짜로 폴더를 나눠요."));
        g.Full(realtime, Info(
            "끄면 프로그램을 켤 때(아래 항목을 켠 경우)와\n" +
            "트레이 메뉴의 '스크린샷 지금 옮기기'를 누를 때만 옮겨요."));
        g.Full(moveExisting);

        g.Heading(Head("자동 촬영 나누기"));
        g.Full(new Label { AutoSize = true }, Info(
            "게임이 자동으로 찍은 스크린샷(Maple_A_…)을 그림에서 알아보고 나눠요.\n" +
            "'다른 폴더 사용'을 끈 것은 위 '옮길 폴더'로 가요.\n" +
            "기타: 셋 중 무엇인지 알아보지 못한 것 (셋에 속하지만 놓친 것 포함).\n" +
            "월별 폴더로 나누기는 여기서 고른 폴더에도 똑같이 적용돼요."));
        g.Row("레벨 업", SeparateRow(levelSeparate, levelDest));
        g.Row("업적 달성", SeparateRow(achievementSeparate, achievementDest));
        g.Row("몬스터컬렉션 등록", SeparateRow(collectionSeparate, collectionDest));
        g.Row("기타", SeparateRow(otherSeparate, otherDest));

        // 그림 인식 + 실시간을 함께 켤 때만 한 번 묻는다
        foreach (var c in new[] { realtime, levelSeparate, achievementSeparate, collectionSeparate, otherSeparate })
            c.CheckedChanged += (_, _) => WarnMemory(c);

        page.Controls.Add(g);
        return page;
    }

    bool loading;

    void WarnMemory(CheckBox changed)
    {
        if (loading || memoryWarned || !changed.Checked) return;
        bool anySeparate = levelSeparate.Checked || achievementSeparate.Checked || collectionSeparate.Checked || otherSeparate.Checked;
        if (!realtime.Checked || !anySeparate) return;
        memoryWarned = true;
        var answer = MessageBox.Show(this,
            "실시간으로 옮기면서 자동 촬영을 폴더별로 나누면\n" +
            "그림 인식(글자 인식 포함)을 켜 두게 되어 메모리를 더 쓸 수 있어요.\n\n이대로 켤까요?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer == DialogResult.No)
        {
            memoryWarned = false;
            changed.Checked = false;
        }
    }

    Control SeparateRow(CheckBox check, TextBox box)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
        var folder = FolderRow(box);
        folder.Enabled = false;
        check.CheckedChanged += (_, _) => folder.Enabled = check.Checked;
        panel.Controls.Add(check);
        panel.Controls.Add(folder);
        return panel;
    }

    Control FolderRow(TextBox box)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var browse = new Button { Text = "찾기…", AutoSize = true, Margin = new Padding(4, 0, 0, 0) };
        browse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = Directory.Exists(box.Text) ? box.Text : "" };
            if (dlg.ShowDialog(this) == DialogResult.OK) box.Text = dlg.SelectedPath;
        };
        box.Margin = new Padding(0, 2, 0, 0);
        flow.Controls.Add(box);
        flow.Controls.Add(browse);
        return flow;
    }

    void LoadValues()
    {
        guardEnabled.Checked = s.GuardEnabled;
        switchPrefix.Binding = s.SwitchPrefix;
        if (s.BossSlot is >= 1 and <= 5) bossSlot.SelectedItem = s.BossSlot;
        if (s.HuntSlot is >= 1 and <= 5) huntSlot.SelectedItem = s.HuntSlot;
        bossBuff.Binding = s.BossBuff;
        huntBuff.Binding = s.HuntBuff;
        solJanus.Binding = s.SolJanus;
        erda.Binding = s.ErdaFountain;
        foreach (var k in s.HuntOnlyKeys) AddHuntOnlyKey(k.Clone());
        if (s.HuntOnlyKeys.Count == 0) AddHuntOnlyKey(new KeyBinding());
        interact.Binding = s.Interact;
        confirm.Binding = s.Confirm;
        clickExit.Checked = s.ClickCountsAsExit;
        rewardMinutes.Value = Clamp(rewardMinutes, s.RewardWindowMinutes);
        exitDelay.Value = Clamp(exitDelay, s.ExitAlertDelaySeconds);
        interactSeconds.Value = Clamp(interactSeconds, s.InteractConfirmSeconds);
        grace.Value = Clamp(grace, s.CheckGraceSeconds);
        processName.Text = s.GameProcessName;
        sound.Checked = s.PlaySound;

        moverEnabled.Checked = s.MoverEnabled;
        source.Text = s.ScreenshotSource;
        dest.Text = s.ScreenshotDest;
        monthFolder.Checked = s.MonthSubfolder;
        moveExisting.Checked = s.MoveExistingOnStart;
        levelDest.Text = s.LevelUpDest;
        achievementDest.Text = s.AchievementDest;
        collectionDest.Text = s.CollectionDest;
        levelSeparate.Checked = s.LevelUpSeparate;
        achievementSeparate.Checked = s.AchievementSeparate;
        collectionSeparate.Checked = s.CollectionSeparate;
        otherDest.Text = s.OtherDest;
        otherSeparate.Checked = s.OtherSeparate;
        realtime.Checked = s.RealtimeMove;

        startup.Checked = IsStartupEnabled();
    }

    static decimal Clamp(NumericUpDown n, double v) => Math.Min(n.Maximum, Math.Max(n.Minimum, (decimal)v));

    void Save()
    {
        if (moverEnabled.Checked && ScreenshotNames.Validate(source.Text, dest.Text) is { } problem)
        {
            MessageBox.Show(this, problem, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        foreach (var (check, box, label) in new[]
                 {
                     (levelSeparate, levelDest, "레벨 업"),
                     (achievementSeparate, achievementDest, "업적 달성"),
                     (collectionSeparate, collectionDest, "몬스터컬렉션 등록"),
                     (otherSeparate, otherDest, "기타"),
                 })
        {
            if (!moverEnabled.Checked || !check.Checked) continue;
            if (ScreenshotNames.Validate(source.Text, box.Text) is { } p)
            {
                MessageBox.Show(this, $"{label}: {p.Replace("옮길 폴더", label + " 폴더")}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        var huntOnly = huntOnlyPanel.Controls.OfType<KeyBox>().Select(b => b.Binding).Where(b => !b.IsEmpty).ToList();
        if (guardEnabled.Checked && switchPrefix.Binding.Keys.All(k => k is >= 0x31 and <= 0x35))
        {
            MessageBox.Show(this, "전환 키가 없으면 현재 세팅을 알 수 없어요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (guardEnabled.Checked && (SlotOf(bossSlot) == 0 || SlotOf(huntSlot) == 0))
        {
            MessageBox.Show(this, "보스 세팅과 사냥 세팅 번호를 골라 주세요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (SlotOf(bossSlot) != 0 && SlotOf(bossSlot) == SlotOf(huntSlot))
        {
            MessageBox.Show(this, "보스 세팅과 사냥 세팅 번호가 같아요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var missing = new List<string>();
        if (bossBuff.Binding.IsEmpty) missing.Add("보스 버프 키가 없으면 보상방을 알아볼 수 없어요.");
        if (huntBuff.Binding.IsEmpty) missing.Add("사냥 버프 키가 없으면 '사냥용 버프를 안 돌렸어요' 알림이 뜨지 않아요.");
        if (solJanus.Binding.IsEmpty && erda.Binding.IsEmpty && huntOnly.Count == 0)
            missing.Add("사냥 스킬 키가 없으면 '사냥 세팅으로 안 바꿨어요' 알림이 뜨지 않아요.");
        if (guardEnabled.Checked && missing.Count > 0
            && MessageBox.Show(this, string.Join("\n", missing) + "\n\n그대로 저장할까요?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        s.GuardEnabled = guardEnabled.Checked;
        // 전환 키 칸에 숫자까지 같이 눌렀어도 숫자 1~5는 빼고 앞 키만 남긴다
        s.SwitchPrefix = new KeyBinding(switchPrefix.Binding.Keys.Where(k => k is < 0x31 or > 0x35).ToArray());
        s.BossSlot = SlotOf(bossSlot);
        s.HuntSlot = SlotOf(huntSlot);
        s.BossBuff = bossBuff.Binding;
        s.HuntBuff = huntBuff.Binding;
        s.SolJanus = solJanus.Binding;
        s.ErdaFountain = erda.Binding;
        s.HuntOnlyKeys = huntOnly;
        s.Interact = interact.Binding;
        s.Confirm = confirm.Binding;
        s.ClickCountsAsExit = clickExit.Checked;
        s.RewardWindowMinutes = (double)rewardMinutes.Value;
        s.ExitAlertDelaySeconds = (double)exitDelay.Value;
        s.InteractConfirmSeconds = (double)interactSeconds.Value;
        s.CheckGraceSeconds = (double)grace.Value;
        s.GameProcessName = string.IsNullOrWhiteSpace(processName.Text) ? "MapleStory" : processName.Text.Trim();
        s.PlaySound = sound.Checked;

        s.MoverEnabled = moverEnabled.Checked;
        s.ScreenshotSource = source.Text.Trim();
        s.ScreenshotDest = dest.Text.Trim();
        s.MonthSubfolder = monthFolder.Checked;
        s.MoveExistingOnStart = moveExisting.Checked;
        s.LevelUpSeparate = levelSeparate.Checked;
        s.AchievementSeparate = achievementSeparate.Checked;
        s.CollectionSeparate = collectionSeparate.Checked;
        s.LevelUpDest = levelDest.Text.Trim();
        s.AchievementDest = achievementDest.Text.Trim();
        s.CollectionDest = collectionDest.Text.Trim();
        s.OtherSeparate = otherSeparate.Checked;
        s.OtherDest = otherDest.Text.Trim();
        s.RealtimeMove = realtime.Checked;

        try { SetStartup(startup.Checked); }
        catch (Exception e)
        {
            MessageBox.Show(this, "시작 프로그램 등록을 바꾸지 못했어요.\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    public void SetAlertPosition(Point p)
    {
        s.AlertX = p.X;
        s.AlertY = p.Y;
    }

    static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunName) is string v && v.Contains(Environment.ProcessPath ?? "\0", StringComparison.OrdinalIgnoreCase);
    }

    static void SetStartup(bool on)
    {
        if (on == IsStartupEnabled()) return;
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(RunName, false);
    }
}
