using System.Text.Json;
using System.Text.Json.Serialization;

namespace LALAisU.Core;

/// <summary>동시에 눌러야 하는 키 묶음. 비어 있으면 쓰지 않는 키.</summary>
public sealed class KeyBinding
{
    public List<int> Keys { get; set; } = new();

    public KeyBinding() { }
    public KeyBinding(params int[] keys) => Keys = keys.ToList();

    [JsonIgnore] public bool IsEmpty => Keys.Count == 0;

    public override string ToString() => IsEmpty ? "없음" : string.Join(" + ", Keys.Select(Vk.Name));

    public KeyBinding Clone() => new(Keys.ToArray());
}

public sealed class AppSettings
{
    // ── 세팅 알림 ──
    public bool GuardEnabled { get; set; } = true;
    public string GameProcessName { get; set; } = "MapleStory";

    /// <summary>게임의 세팅 전환 단축키는 "특정 키 + 숫자 1~5" 모양으로 정해져 있다.</summary>
    /// <summary>키 배치는 사람마다 달라서 기본값을 두지 않는다. 번호 0은 아직 안 고름.</summary>
    public KeyBinding SwitchPrefix { get; set; } = new();
    public int BossSlot { get; set; }
    public int HuntSlot { get; set; }

    [JsonIgnore] public KeyBinding BossSetting => SlotBinding(BossSlot);
    [JsonIgnore] public KeyBinding HuntSetting => SlotBinding(HuntSlot);

    KeyBinding SlotBinding(int slot) =>
        SwitchPrefix.IsEmpty || slot is < 1 or > 5
            ? new KeyBinding()
            : new KeyBinding(SwitchPrefix.Keys.Append(Vk.D0 + slot).ToArray());

    public KeyBinding BossBuff { get; set; } = new();
    public KeyBinding HuntBuff { get; set; } = new();

    public KeyBinding SolJanus { get; set; } = new();
    public KeyBinding ErdaFountain { get; set; } = new();
    /// <summary>그 밖에 사냥에서만 쓰는 키들.</summary>
    public List<KeyBinding> HuntOnlyKeys { get; set; } = new();

    /// <summary>포탈 위 키는 방향키 ↑로 고정. 밧줄 타기와 구분하려고 이보다 짧게 누를 때만 본다.</summary>
    public const double PortalUpTapSeconds = 2;
    /// <summary>보상방은 이 시간이 지나면 밖으로 쫓겨난다 (게임 규칙).</summary>
    public const double RewardRoomMaxMinutes = 5;

    public KeyBinding Interact { get; set; } = new(Vk.Space);
    public KeyBinding Confirm { get; set; } = new(Vk.Return);
    public bool ClickCountsAsExit { get; set; } = true;

    /// <summary>보스 버프 뒤 이 시간 안에 사냥 세팅으로 바꾸면 보상방으로 본다.</summary>
    public double RewardWindowMinutes { get; set; } = 20;
    /// <summary>보상방에서 나가는 동작 뒤 알림까지 기다리는 시간.</summary>
    public double ExitAlertDelaySeconds { get; set; } = 3;
    /// <summary>상호작용 키 뒤 이 시간 안에 확인(엔터·클릭)하면 나가기로 본다.</summary>
    public double InteractConfirmSeconds { get; set; } = 15;
    /// <summary>사냥 스킬·버프 키를 누른 뒤 세팅을 확인하기까지 주는 여유.</summary>
    public double CheckGraceSeconds { get; set; } = 10;

    public bool PlaySound { get; set; } = true;
    public int? AlertX { get; set; }
    public int? AlertY { get; set; }

    // ── 스크린샷 이동 ──
    public bool MoverEnabled { get; set; } = false;
    public string ScreenshotSource { get; set; } = @"C:\Nexon\Maple";
    public string ScreenshotDest { get; set; } = "";
    public bool MonthSubfolder { get; set; } = true;
    public bool MoveExistingOnStart { get; set; } = true;
    /// <summary>켜면 새로 찍히는 즉시 옮긴다. 끄면 켤 때와 "지금 옮기기"를 누를 때만.</summary>
    public bool RealtimeMove { get; set; } = true;

    // 자동 촬영(Maple_A_)을 까닭별로 다른 폴더에. 끄면 위 옮길 폴더로 간다
    public bool LevelUpSeparate { get; set; }
    public string LevelUpDest { get; set; } = "";
    public bool AchievementSeparate { get; set; }
    public string AchievementDest { get; set; } = "";
    public bool CollectionSeparate { get; set; }
    public string CollectionDest { get; set; } = "";
    /// <summary>셋 중 무엇인지 알아보지 못한 자동 촬영.</summary>
    public bool OtherSeparate { get; set; }
    public string OtherDest { get; set; } = "";

    [JsonIgnore]
    public bool AnyAutoShotSeparate => LevelUpSeparate || AchievementSeparate || CollectionSeparate || OtherSeparate;

    /// <summary>이 까닭의 자동 촬영을 보낼 따로 정한 폴더. 없으면 null.</summary>
    public string? SeparateDest(AutoShotKind kind) => kind switch
    {
        AutoShotKind.LevelUp when LevelUpSeparate && LevelUpDest.Length > 0 => LevelUpDest,
        AutoShotKind.Achievement when AchievementSeparate && AchievementDest.Length > 0 => AchievementDest,
        AutoShotKind.MonsterCollection when CollectionSeparate && CollectionDest.Length > 0 => CollectionDest,
        AutoShotKind.Other when OtherSeparate && OtherDest.Length > 0 => OtherDest,
        _ => null,
    };

    public IEnumerable<KeyBinding> HuntSkills()
    {
        yield return SolJanus;
        yield return ErdaFountain;
        foreach (var k in HuntOnlyKeys) yield return k;
    }

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings Load(string path, out bool existed)
    {
        existed = File.Exists(path);
        if (!existed) return new AppSettings();
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json) ?? new AppSettings();
        }
        catch (Exception)
        {
            // 망가진 설정 파일은 옆에 남겨 두고 기본값으로 시작
            try { File.Copy(path, path + ".broken", true); } catch { }
            return new AppSettings();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, true);
    }

    public AppSettings Clone() =>
        JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, Json), Json)!;
}
