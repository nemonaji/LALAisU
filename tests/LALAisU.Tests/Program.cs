using LALAisU.Core;
using static LALAisU.Core.GameAction;

// 패키지 없이 돌리는 간단한 시험. 실패하면 종료 코드 1.
int failed = 0, passed = 0;

void Test(string name, Action body)
{
    try { body(); passed++; Console.WriteLine($"  ok   {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"  FAIL {name}\n       {e.Message}"); }
}

void Assert(bool cond, string msg) { if (!cond) throw new Exception(msg); }

var t0 = new DateTime(2026, 12, 3, 20, 0, 0);
DateTime At(double sec) => t0.AddSeconds(sec);

// 키에는 기본값이 없으므로 시험용 키를 정해 둔다
AppSettings Keys() => new()
{
    SwitchPrefix = new KeyBinding(Vk.Oem3), BossSlot = 1, HuntSlot = 2,
    BossBuff = new KeyBinding(Vk.D0), HuntBuff = new KeyBinding(Vk.F8),
};

(SettingGuard g, AppSettings s) New()
{
    var s = Keys();
    return (new SettingGuard(s), s);
}

bool Has(SettingGuard g, AlertKind k) => g.Active.Contains(k);

Console.WriteLine("세팅 판단");

Test("보상방: 보스 버프 → 사냥 세팅 → 위키 3초 뒤 알림", () =>
{
    var (g, _) = New();
    g.Handle(SwitchBoss, At(0));
    g.Handle(BossBuff, At(5));
    g.Handle(SwitchHunt, At(300));
    Assert(g.InRewardRoom, "보상방으로 봐야 함");
    g.Handle(PortalUp, At(320));
    g.Tick(At(322.9));
    Assert(g.Active.Count == 0, "3초 전엔 조용해야 함");
    g.Tick(At(323.1));
    Assert(Has(g, AlertKind.BackToBossAfterReward), "3초 뒤 알림");
    g.Handle(SwitchBoss, At(330));
    Assert(g.Active.Count == 0, "보스 세팅으로 바꾸면 사라짐");
});

Test("보상방: 나가기 전에 보스 세팅으로 돌리면 알림 없음", () =>
{
    var (g, _) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(60));
    g.Handle(SwitchBoss, At(80));
    g.Handle(PortalUp, At(90));
    g.Tick(At(100));
    Assert(g.Active.Count == 0, "알림 없어야 함");
});

Test("보스 버프 20분 뒤 사냥 세팅 전환은 보상방 아님", () =>
{
    var (g, _) = New();
    g.Handle(SwitchBoss, At(0));
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(21 * 60));
    Assert(!g.InRewardRoom, "보상방 아님");
    g.Handle(PortalUp, At(21 * 60 + 5));
    g.Tick(At(21 * 60 + 20));
    Assert(!Has(g, AlertKind.BackToBossAfterReward), "포탈 알림 없음");
});

Test("상호작용 → 엔터로 나가기 / 시간 지난 엔터는 무시", () =>
{
    var (g, _) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(60));
    g.Handle(Interact, At(70));
    g.Handle(Confirm, At(90)); // 20초 뒤 → 기본 15초 넘음
    g.Tick(At(100));
    Assert(g.Active.Count == 0, "늦은 엔터는 나가기 아님");
    g.Handle(Interact, At(110));
    g.Handle(Confirm, At(112));
    g.Tick(At(115.1));
    Assert(Has(g, AlertKind.BackToBossAfterReward), "상호작용+엔터 3초 뒤 알림");
});

Test("엔터만 눌러선 나가기 아님", () =>
{
    var (g, _) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(60));
    g.Handle(Confirm, At(70));
    g.Tick(At(80));
    Assert(g.Active.Count == 0, "알림 없음");
});

Test("포탈 클릭(설정 켜짐/꺼짐)", () =>
{
    var (g, s) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(60));
    g.Handle(Click, At(70));
    g.Tick(At(73.5));
    Assert(Has(g, AlertKind.BackToBossAfterReward), "클릭도 나가기");

    var (g2, s2) = New();
    s2.ClickCountsAsExit = false;
    g2.Handle(BossBuff, At(0));
    g2.Handle(SwitchHunt, At(60));
    g2.Handle(Click, At(70));
    g2.Tick(At(80));
    Assert(g2.Active.Count == 0, "꺼져 있으면 무시");
});

Test("보상방에서 나와 바로 사냥하러 가면(사냥 버프) 보스 알림 없음", () =>
{
    var (g, _) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(60));
    g.Handle(PortalUp, At(70));
    g.Handle(HuntBuff, At(71));
    g.Tick(At(90));
    Assert(g.Active.Count == 0, $"알림 없어야 함: {string.Join(",", g.Active)}");
});

Test("알림 뒤 사냥 버프를 돌리면 보스 알림이 사라짐", () =>
{
    var (g, _) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(60));
    g.Handle(PortalUp, At(70));
    g.Tick(At(74));
    Assert(Has(g, AlertKind.BackToBossAfterReward), "알림");
    g.Handle(HuntBuff, At(100));
    Assert(!Has(g, AlertKind.BackToBossAfterReward), "사라짐");
});

Test("사냥 세팅인데 보스 버프 → 여유 시간 뒤 알림", () =>
{
    var (g, _) = New();
    g.Handle(SwitchHunt, At(0));
    g.Handle(BossBuff, At(10));
    g.Tick(At(19));
    Assert(g.Active.Count == 0, "여유 시간 안");
    g.Tick(At(20.1));
    Assert(Has(g, AlertKind.BossBuffWithHuntSetting), "알림");
});

Test("보스 버프 직후 사냥 세팅으로 바꾸고 나가면 보상방 알림 하나만", () =>
{
    var (g, s) = New();
    s.CheckGraceSeconds = 3;
    g.Handle(SwitchBoss, At(0));
    g.Handle(BossBuff, At(1));
    g.Handle(SwitchHunt, At(2));
    g.Handle(PortalUp, At(5));
    g.Tick(At(9));
    Assert(g.Active.SequenceEqual(new[] { AlertKind.BackToBossAfterReward }), string.Join(",", g.Active));
});

Test("보스 버프 직후 보스 세팅으로 바꾸면 알림 없음", () =>
{
    var (g, _) = New();
    g.Handle(SwitchHunt, At(0));
    g.Handle(BossBuff, At(10));
    g.Handle(SwitchBoss, At(13));
    g.Tick(At(30));
    Assert(g.Active.Count == 0, "알림 없음");
});

Test("보스 세팅으로 에르다 → 여유 시간 뒤 두 알림, 고치면 사라짐", () =>
{
    var (g, _) = New();
    g.Handle(SwitchBoss, At(0));
    g.Handle(HuntSkill, At(100));
    g.Tick(At(109));
    Assert(g.Active.Count == 0, "여유 시간 안");
    g.Tick(At(110.1));
    Assert(Has(g, AlertKind.HuntWithBossSetting), "보스 세팅 알림");
    Assert(Has(g, AlertKind.HuntBuffMissing), "사냥 버프 알림");
    g.Handle(SwitchHunt, At(120));
    Assert(!Has(g, AlertKind.HuntWithBossSetting), "세팅 알림 사라짐");
    Assert(Has(g, AlertKind.HuntBuffMissing), "버프 알림은 남음");
    g.Handle(HuntBuff, At(125));
    Assert(g.Active.Count == 0, "모두 사라짐");
});

Test("에르다 뒤 여유 시간 안에 바꾸면 알림 없음", () =>
{
    var (g, _) = New();
    g.Handle(SwitchBoss, At(0));
    g.Handle(HuntSkill, At(100));
    g.Handle(SwitchHunt, At(103));
    g.Handle(HuntBuff, At(105));
    g.Tick(At(120));
    Assert(g.Active.Count == 0, "알림 없음");
});

Test("사냥 세팅 + 사냥 버프 후 에르다는 조용함", () =>
{
    var (g, _) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(30 * 60));
    g.Handle(HuntBuff, At(30 * 60 + 5));
    g.Handle(HuntSkill, At(30 * 60 + 10));
    g.Tick(At(30 * 60 + 60));
    Assert(g.Active.Count == 0, "알림 없음");
});

Test("켠 직후(세팅 모름) 에르다만 눌러선 알림 없음", () =>
{
    var (g, _) = New();
    g.Handle(HuntSkill, At(0));
    g.Tick(At(30));
    Assert(g.Active.Count == 0, "알림 없음");
});

Test("닫은 알림은 다음 전환 전까지 다시 안 뜸", () =>
{
    var (g, _) = New();
    g.Handle(SwitchBoss, At(0));
    g.Handle(HuntSkill, At(10));
    g.Tick(At(21));
    Assert(Has(g, AlertKind.HuntWithBossSetting), "알림");
    g.Dismiss(g.Active);
    Assert(g.Active.Count == 0, "닫힘");
    g.Handle(HuntSkill, At(60));
    g.Tick(At(71));
    Assert(g.Active.Count == 0, "다시 안 뜸");
    g.Handle(HuntBuff, At(80)); // 버프는 닫은 기록을 지움 → 보스 세팅 그대로라 다시 뜸
    g.Tick(At(91));
    Assert(Has(g, AlertKind.HuntWithBossSetting), "버프 뒤 다시 확인");
});

Test("보상방 5분이 지나면 나가는 동작이 없어도 알림", () =>
{
    var (g, _) = New();
    g.Handle(SwitchBoss, At(0));
    g.Handle(BossBuff, At(10));
    g.Handle(SwitchHunt, At(120));
    g.Tick(At(120 + 299));
    Assert(g.Active.Count == 0, "5분 전엔 조용");
    g.Tick(At(120 + 300.1));
    Assert(Has(g, AlertKind.BackToBossAfterReward), "쫓겨난 뒤 알림");
    Assert(!g.InRewardRoom, "보상방 아님");
});

Test("보상방 5분 안에 보스 세팅으로 돌리면 쫓겨나도 조용", () =>
{
    var (g, _) = New();
    g.Handle(BossBuff, At(0));
    g.Handle(SwitchHunt, At(60));
    g.Handle(SwitchBoss, At(200));
    g.Tick(At(60 + 400));
    Assert(g.Active.Count == 0, "알림 없음");
});

Test("사냥 버프 키를 안 정하면 '사냥 버프 빠뜨림' 알림 없음", () =>
{
    var (g, s) = New();
    s.HuntBuff = new KeyBinding();
    g.Handle(SwitchBoss, At(0));
    g.Handle(SwitchHunt, At(100));
    g.Handle(HuntSkill, At(110));
    g.Tick(At(200));
    Assert(!Has(g, AlertKind.HuntBuffMissing), "버프 키 없음");
});

Console.WriteLine("키 해석");

Test("개인 키 배치는 기본값이 없음 (엔터·스페이스만)", () =>
{
    var s = new AppSettings();
    Assert(s.SwitchPrefix.IsEmpty && s.BossSetting.IsEmpty && s.HuntSetting.IsEmpty, "전환 키");
    Assert(s.BossBuff.IsEmpty && s.HuntBuff.IsEmpty, "버프 키");
    Assert(s.Interact.Keys.SequenceEqual(new[] { Vk.Space }) && s.Confirm.Keys.SequenceEqual(new[] { Vk.Return }), "상호작용·확인");
    Assert(new InputInterpreter(s).KeyDown(Vk.D0, At(0)).Count == 0, "0은 아무것도 아님");
});

Test("~ + 1 = 보스 세팅, 1만은 아무것도 아님, 반복 입력 무시", () =>
{
    var ii = new InputInterpreter(Keys());
    Assert(ii.KeyDown(Vk.D1, At(0)).Count == 0, "1만");
    ii.KeyUp(Vk.D1, At(0));
    Assert(ii.KeyDown(Vk.Oem3, At(0)).Count == 0, "~만");
    var r = ii.KeyDown(Vk.D1, At(0));
    Assert(r.SequenceEqual(new[] { SwitchBoss }), "~+1");
    Assert(ii.KeyDown(Vk.D1, At(0)).Count == 0, "반복 입력");
    ii.KeyUp(Vk.D1, At(0));
    Assert(ii.KeyDown(Vk.D2, At(0)).SequenceEqual(new[] { SwitchHunt }), "~ 누른 채 2");
});

Test("1을 먼저 누르고 ~를 눌러도 보스 세팅", () =>
{
    var ii = new InputInterpreter(Keys());
    ii.KeyDown(Vk.D1, At(0));
    Assert(ii.KeyDown(Vk.Oem3, At(0)).SequenceEqual(new[] { SwitchBoss }), "순서 무관");
});

Test("전환 키 + 번호(1~5)로 세팅 키가 정해짐", () =>
{
    var s = new AppSettings { SwitchPrefix = new KeyBinding(Vk.Alt), BossSlot = 4, HuntSlot = 5 };
    Assert(s.BossSetting.Keys.SequenceEqual(new[] { Vk.Alt, 0x34 }), s.BossSetting.ToString());
    Assert(s.HuntSetting.Keys.SequenceEqual(new[] { Vk.Alt, 0x35 }), s.HuntSetting.ToString());
    var ii = new InputInterpreter(s);
    ii.KeyDown(Vk.Alt, At(0));
    Assert(ii.KeyDown(0x34, At(0)).SequenceEqual(new[] { SwitchBoss }), "Alt+4");
    Assert(new AppSettings { BossSlot = 6 }.BossSetting.IsEmpty, "범위 밖 번호");
});

Test("버프·사냥 스킬·상호작용 키", () =>
{
    var s = Keys();
    s.ErdaFountain = new KeyBinding(0x41 /* A */);
    s.HuntOnlyKeys = new() { new KeyBinding(0x42 /* B */), new KeyBinding(Vk.Shift, 0x43 /* Shift+C */) };
    var ii = new InputInterpreter(s);
    Assert(ii.KeyDown(Vk.F8, At(0)).SequenceEqual(new[] { HuntBuff }), "F8");
    Assert(ii.KeyDown(Vk.D0, At(0)).SequenceEqual(new[] { BossBuff }), "0");
    Assert(ii.KeyDown(0x41, At(0)).SequenceEqual(new[] { HuntSkill }), "A");
    Assert(ii.KeyDown(0x42, At(0)).SequenceEqual(new[] { HuntSkill }), "사냥 전용 B");
    Assert(ii.KeyDown(0x43, At(0)).Count == 0, "Shift 없이 C");
    ii.KeyUp(0x43, At(0));
    ii.KeyDown(Vk.Shift, At(0));
    Assert(ii.KeyDown(0x43, At(0)).SequenceEqual(new[] { HuntSkill }), "사냥 전용 Shift+C");
    Assert(ii.KeyDown(Vk.Space, At(0)).SequenceEqual(new[] { Interact }), "Space");
    Assert(ii.KeyDown(Vk.Return, At(0)).SequenceEqual(new[] { Confirm }), "Enter");
});

Test("↑는 2초 미만으로 짧게 눌렀다 뗄 때만 포탈", () =>
{
    var ii = new InputInterpreter(Keys());
    Assert(ii.KeyDown(Vk.Up, At(0)).Count == 0, "누를 땐 아직");
    Assert(ii.KeyUp(Vk.Up, At(0.3)).SequenceEqual(new[] { PortalUp }), "짧게");
    ii.KeyDown(Vk.Up, At(10));
    Assert(ii.KeyUp(Vk.Up, At(12.5)).Count == 0, "밧줄 타기(길게)");
    Assert(ii.KeyUp(Vk.Up, At(13)).Count == 0, "게임 밖에서 누른 키");
});

Console.WriteLine("스크린샷 이름");

Test("게임 스크린샷만 고름", () =>
{
    Assert(ScreenshotNames.IsScreenshot("Maple_260519_204744.png"), "png");
    Assert(ScreenshotNames.IsScreenshot("Maple_260519_204744.jpg"), "jpg");
    Assert(!ScreenshotNames.IsScreenshot("MapleStory.exe"), "exe");
    Assert(!ScreenshotNames.IsScreenshot("Maple_260519.png"), "모양 다름");
    Assert(!ScreenshotNames.IsScreenshot("Canvas.dll"), "dll");
    Assert(ScreenshotNames.IsScreenshot("Maple_A_260816_153743.png"), "자동 촬영");
    Assert(ScreenshotNames.IsScreenshot("Maple_A_260816_234543(1).png"), "자동 촬영 (1)");
    Assert(ScreenshotNames.IsAutoShot("Maple_A_260816_153743.png"), "자동 촬영 구분");
    Assert(!ScreenshotNames.IsAutoShot("Maple_260519_204744.png"), "직접 찍은 것");
    Assert(!ScreenshotNames.IsScreenshot("Maple_B_260816_153743.png"), "모르는 접두어");
    Assert(ScreenshotNames.MonthFolder("Maple_A_260816_153743.png") == "2026-08", "자동 촬영 월");
});

Test("자동 촬영 까닭별 폴더 (켰을 때만)", () =>
{
    var s = new AppSettings { LevelUpDest = @"D:\lv", CollectionSeparate = true, CollectionDest = @"D:\mc" };
    Assert(s.SeparateDest(AutoShotKind.LevelUp) == null, "체크 안 하면 폴더가 있어도 안 씀");
    Assert(s.SeparateDest(AutoShotKind.MonsterCollection) == @"D:\mc", "컬렉션");
    Assert(s.SeparateDest(AutoShotKind.Other) == null, "기타 안 켬");
    Assert(!new AppSettings().AnyAutoShotSeparate, "기본은 모두 꺼짐");
    s.OtherSeparate = true; s.OtherDest = @"D:\etc";
    Assert(s.SeparateDest(AutoShotKind.Other) == @"D:\etc", "기타 켬");
    s.AchievementSeparate = true;
    Assert(s.SeparateDest(AutoShotKind.Achievement) == null, "켰어도 폴더가 비면 안 씀");
});

Test("월별 폴더와 이름 겹침", () =>
{
    Assert(ScreenshotNames.MonthFolder("Maple_260519_204744.png") == "2026-05", "2026-05");
    var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Path.Combine(@"D:\ss", "2026-05", "Maple_260519_204744.png"),
        Path.Combine(@"D:\ss", "2026-05", "Maple_260519_204744 (2).png"),
    };
    var p = ScreenshotNames.TargetPath(@"D:\ss", "Maple_260519_204744.png", true, taken.Contains);
    Assert(p == Path.Combine(@"D:\ss", "2026-05", "Maple_260519_204744 (3).png"), p);
    var flat = ScreenshotNames.TargetPath(@"D:\ss", "Maple_260519_204744.png", false, _ => false);
    Assert(flat == Path.Combine(@"D:\ss", "Maple_260519_204744.png"), flat);
});

Test("폴더 확인", () =>
{
    Assert(ScreenshotNames.Validate(@"C:\Nexon\Maple", @"C:\Nexon\Maple\") != null, "같은 폴더");
    Assert(ScreenshotNames.Validate(@"C:\Nexon\Maple", "") != null, "빈 대상");
    Assert(ScreenshotNames.Validate(@"C:\Nexon\Maple", @"D:\ss") == null, "정상");
});

Console.WriteLine($"\n{passed} 통과, {failed} 실패");
return failed == 0 ? 0 : 1;
