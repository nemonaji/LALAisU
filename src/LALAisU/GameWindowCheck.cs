using System.Diagnostics;

namespace LALAisU;

/// <summary>
/// 맨 앞 창이 게임인지 확인한다. 창 → 프로세스 번호만 얻고,
/// 이름은 윈도우 프로세스 목록에서 찾으므로 게임 프로세스를 열지 않는다.
/// </summary>
sealed class GameWindowCheck
{
    string processName;
    IntPtr lastHwnd;
    bool lastResult;

    public GameWindowCheck(string processName) => this.processName = processName;

    public void SetProcessName(string name)
    {
        processName = name;
        lastHwnd = IntPtr.Zero;
    }

    public bool IsGameInFront()
    {
        var hwnd = Native.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;
        if (hwnd == lastHwnd) return lastResult;

        lastHwnd = hwnd;
        lastResult = false;
        Native.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0 || string.IsNullOrWhiteSpace(processName)) return false;

        var name = Path.GetFileNameWithoutExtension(processName.Trim());
        var procs = Process.GetProcessesByName(name);
        foreach (var p in procs)
        {
            if (p.Id == pid) lastResult = true;
            p.Dispose();
        }
        return lastResult;
    }
}
