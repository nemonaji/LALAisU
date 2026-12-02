namespace LALAisU.Core;

public enum GameAction
{
    SwitchBoss,
    SwitchHunt,
    BossBuff,
    HuntBuff,
    HuntSkill,
    PortalUp,
    Interact,
    Confirm,
    Click,
}

/// <summary>
/// 키를 누르고 떼는 것만 받아서 "세팅 전환", "버프" 같은 동작으로 바꾼다.
/// 키를 보내거나 막지 않고, 눌린 키와 누른 시각만 기억한다.
/// </summary>
public sealed class InputInterpreter
{
    readonly Dictionary<int, DateTime> down = new();
    AppSettings settings;

    public InputInterpreter(AppSettings settings) => this.settings = settings;

    public void Apply(AppSettings s) => settings = s;

    public void Reset() => down.Clear();

    public List<GameAction> KeyDown(int vk, DateTime now)
    {
        var result = new List<GameAction>();
        if (!down.TryAdd(vk, now)) return result; // 꾹 누르고 있을 때 반복 입력은 무시

        bool Hit(KeyBinding b) => !b.IsEmpty && b.Keys.Contains(vk) && b.Keys.All(down.ContainsKey);

        if (Hit(settings.BossSetting)) result.Add(GameAction.SwitchBoss);
        if (Hit(settings.HuntSetting)) result.Add(GameAction.SwitchHunt);
        if (Hit(settings.BossBuff)) result.Add(GameAction.BossBuff);
        if (Hit(settings.HuntBuff)) result.Add(GameAction.HuntBuff);
        if (settings.HuntSkills().Any(Hit)) result.Add(GameAction.HuntSkill);
        if (Hit(settings.Interact)) result.Add(GameAction.Interact);
        if (Hit(settings.Confirm)) result.Add(GameAction.Confirm);
        return result;
    }

    /// <summary>
    /// 뗀 키. 게임 창에서 누른 키만 기억하므로, 게임 밖에서 누른 키는 아무 동작도 만들지 않는다.
    /// ↑는 밧줄 타기와 구분하려고 짧게 눌렀다 뗐을 때만 포탈로 본다.
    /// </summary>
    public List<GameAction> KeyUp(int vk, DateTime now)
    {
        var result = new List<GameAction>();
        if (!down.Remove(vk, out var pressedAt)) return result;
        if (vk == Vk.Up && (now - pressedAt).TotalSeconds < AppSettings.PortalUpTapSeconds)
            result.Add(GameAction.PortalUp);
        return result;
    }
}
