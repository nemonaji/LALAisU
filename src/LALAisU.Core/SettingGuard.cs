namespace LALAisU.Core;

public enum GearSetting { Unknown, Boss, Hunt }

public enum AlertKind
{
    /// <summary>보상방에서 사냥 세팅으로 바꾼 채 나왔다.</summary>
    BackToBossAfterReward,
    /// <summary>사냥 세팅인데 보스용 버프를 돌렸다.</summary>
    BossBuffWithHuntSetting,
    /// <summary>사냥 스킬·버프를 쓰는데 보스 세팅이다.</summary>
    HuntWithBossSetting,
    /// <summary>보스를 다녀온 뒤 사냥용 버프를 안 돌리고 사냥한다.</summary>
    HuntBuffMissing,
}

/// <summary>
/// 세팅 전환·버프·스킬 입력만 보고 세팅을 잘못 끼고 있는지 판단한다.
/// 시간은 바깥에서 넣어 주므로 그대로 시험할 수 있다.
/// </summary>
public sealed class SettingGuard
{
    AppSettings s;

    public GearSetting Current { get; private set; } = GearSetting.Unknown;

    DateTime? lastBossBuff;
    DateTime? lastHuntBuff;
    DateTime? lastBossSide; // 보스 버프 또는 보스 세팅 전환

    bool rewardRoom;
    DateTime? rewardRoomKickAt; // 이때까지는 어떻게든 보상방 밖으로 나와 있다
    DateTime? interactArmedUntil;
    DateTime? exitAlertAt;
    DateTime? bossBuffCheckAt;
    DateTime? huntCheckAt;

    readonly HashSet<AlertKind> active = new();
    readonly HashSet<AlertKind> dismissed = new();

    public SettingGuard(AppSettings settings) => s = settings;

    public void Apply(AppSettings settings) => s = settings;

    public IReadOnlyCollection<AlertKind> Active => active;
    public bool InRewardRoom => rewardRoom;

    /// <summary>알림이나 현재 세팅이 바뀌면 불린다.</summary>
    public event Action? Changed;

    TimeSpan RewardWindow => TimeSpan.FromMinutes(s.RewardWindowMinutes);
    TimeSpan ExitDelay => TimeSpan.FromSeconds(s.ExitAlertDelaySeconds);
    TimeSpan Grace => TimeSpan.FromSeconds(s.CheckGraceSeconds);

    public void Handle(GameAction a, DateTime now)
    {
        var before = Snapshot();
        Evaluate(now); // 이 입력 전에 이미 때가 된 확인부터 처리

        switch (a)
        {
            case GameAction.SwitchBoss:
                Current = GearSetting.Boss;
                lastBossSide = now;
                LeaveRewardRoom();
                dismissed.Clear();
                break;

            case GameAction.SwitchHunt:
                // 보스 버프 뒤 정해진 시간 안에, 사냥 버프 없이 사냥 세팅으로 바꾸면 보상방
                if (Current != GearSetting.Hunt
                    && lastBossBuff is { } bb && now - bb <= RewardWindow
                    && (lastHuntBuff is null || lastHuntBuff < bb))
                {
                    rewardRoom = true;
                    rewardRoomKickAt = now + TimeSpan.FromMinutes(AppSettings.RewardRoomMaxMinutes);
                }
                Current = GearSetting.Hunt;
                dismissed.Clear();
                break;

            case GameAction.BossBuff:
                lastBossBuff = now;
                lastBossSide = now;
                LeaveRewardRoom();
                huntCheckAt = null;
                active.Remove(AlertKind.HuntWithBossSetting);
                active.Remove(AlertKind.HuntBuffMissing);
                // 버프를 누른 순간 이미 사냥 세팅이었을 때만 본다 (버프 뒤 사냥 세팅 전환은 보상방 쪽에서 판단)
                bossBuffCheckAt = Current == GearSetting.Hunt ? now + Grace : null;
                dismissed.Clear();
                break;

            case GameAction.HuntBuff:
                lastHuntBuff = now;
                LeaveRewardRoom();
                active.Remove(AlertKind.BackToBossAfterReward);
                huntCheckAt ??= now + Grace;
                dismissed.Clear();
                break;

            case GameAction.HuntSkill:
                LeaveRewardRoom();
                active.Remove(AlertKind.BackToBossAfterReward);
                huntCheckAt ??= now + Grace;
                break;

            case GameAction.PortalUp:
                if (rewardRoom && Current == GearSetting.Hunt) exitAlertAt ??= now + ExitDelay;
                break;

            case GameAction.Interact:
                if (rewardRoom && Current == GearSetting.Hunt)
                    interactArmedUntil = now + TimeSpan.FromSeconds(s.InteractConfirmSeconds);
                break;

            case GameAction.Confirm:
                if (rewardRoom && Current == GearSetting.Hunt && interactArmedUntil is { } until && now <= until)
                    exitAlertAt ??= now + ExitDelay;
                break;

            case GameAction.Click:
                if (rewardRoom && Current == GearSetting.Hunt && s.ClickCountsAsExit)
                    exitAlertAt ??= now + ExitDelay;
                break;
        }

        Evaluate(now);
        if (!Snapshot().Equals(before)) Changed?.Invoke();
    }

    public void Tick(DateTime now)
    {
        var before = Snapshot();
        Evaluate(now);
        if (!Snapshot().Equals(before)) Changed?.Invoke();
    }

    /// <summary>사용자가 알림을 닫으면, 다음 세팅 전환·버프 전까지 같은 알림을 다시 띄우지 않는다.</summary>
    public void Dismiss(IEnumerable<AlertKind> kinds)
    {
        var before = Snapshot();
        foreach (var k in kinds.ToList())
        {
            active.Remove(k);
            dismissed.Add(k);
        }
        if (!Snapshot().Equals(before)) Changed?.Invoke();
    }

    void LeaveRewardRoom()
    {
        rewardRoom = false;
        rewardRoomKickAt = null;
        exitAlertAt = null;
        interactArmedUntil = null;
    }

    // 사냥 버프 키를 정하지 않았으면 빠뜨렸는지 알 수 없다
    bool HuntBuffMissing() =>
        !s.HuntBuff.IsEmpty && lastBossSide is { } b && (lastHuntBuff is null || lastHuntBuff < b);

    void Raise(AlertKind k)
    {
        if (!dismissed.Contains(k)) active.Add(k);
    }

    void Evaluate(DateTime now)
    {
        if (exitAlertAt is { } e && now >= e)
        {
            exitAlertAt = null;
            if (rewardRoom && Current == GearSetting.Hunt)
            {
                LeaveRewardRoom();
                Raise(AlertKind.BackToBossAfterReward);
            }
        }

        // 나가는 동작을 못 잡았어도 5분이 지나면 쫓겨났으므로 밖이다
        if (rewardRoom && rewardRoomKickAt is { } kick && now >= kick)
        {
            LeaveRewardRoom();
            if (Current == GearSetting.Hunt) Raise(AlertKind.BackToBossAfterReward);
        }

        if (bossBuffCheckAt is { } bc && now >= bc)
        {
            bossBuffCheckAt = null;
            if (Current == GearSetting.Hunt) Raise(AlertKind.BossBuffWithHuntSetting);
        }

        if (huntCheckAt is { } hc && now >= hc)
        {
            huntCheckAt = null;
            if (Current == GearSetting.Boss) Raise(AlertKind.HuntWithBossSetting);
            if (HuntBuffMissing()) Raise(AlertKind.HuntBuffMissing);
        }

        // 고쳐지면 알아서 사라진다
        if (Current == GearSetting.Boss)
        {
            active.Remove(AlertKind.BackToBossAfterReward);
            active.Remove(AlertKind.BossBuffWithHuntSetting);
        }
        if (Current == GearSetting.Hunt) active.Remove(AlertKind.HuntWithBossSetting);
        if (!HuntBuffMissing()) active.Remove(AlertKind.HuntBuffMissing);
    }

    string Snapshot() => Current + "|" + string.Join(",", active.OrderBy(k => k));
}
