using System.Collections.Concurrent;
using LALAisU.Core;
using LALAisU.Vision;

namespace LALAisU;

/// <summary>게임 폴더의 스크린샷(Maple_…, Maple_A_…)만 다른 폴더로 옮긴다.</summary>
sealed class ScreenshotMover : IDisposable
{
    FileSystemWatcher? watcher;
    readonly ConcurrentDictionary<string, byte> pending = new(StringComparer.OrdinalIgnoreCase);
    string source = "", dest = "";
    bool monthSubfolder;
    AppSettings settings = new();
    CancellationTokenSource cts = new();
    // 그림 판단은 한 번에 한 장씩만 (게임 중 CPU를 덜 쓰게)
    readonly SemaphoreSlim classifyGate = new(1, 1);

    /// <summary>옮기지 못했을 때. (파일 이름, 사유)</summary>
    public event Action<string, string>? Failed;

    bool active;
    public bool Running => active;
    /// <summary>새로 찍히는 즉시 옮기는 중인지.</summary>
    public bool Watching => watcher != null;

    /// <summary>시작하지 못하면 사유를, 시작하면 null을 돌려준다.</summary>
    public string? Start(AppSettings s)
    {
        Stop();
        var problem = ScreenshotNames.Validate(s.ScreenshotSource, s.ScreenshotDest);
        if (problem != null) return problem;
        if (!Directory.Exists(s.ScreenshotSource)) return "게임 저장 폴더가 없어요: " + s.ScreenshotSource;
        try { Directory.CreateDirectory(s.ScreenshotDest); }
        catch (Exception e) { return "옮길 폴더를 만들지 못했어요: " + e.Message; }

        foreach (var kind in Enum.GetValues<AutoShotKind>())
        {
            if (s.SeparateDest(kind) is not { } d) continue;
            try { Directory.CreateDirectory(d); }
            catch (Exception e) { return "폴더를 만들지 못했어요: " + d + "\n" + e.Message; }
        }

        source = s.ScreenshotSource;
        dest = s.ScreenshotDest;
        monthSubfolder = s.MonthSubfolder;
        settings = s.Clone();
        cts = new CancellationTokenSource();
        active = true;

        if (s.RealtimeMove) StartWatching();
        if (s.MoveExistingOnStart) ScanExisting();
        return null;
    }

    /// <summary>게임 폴더에 남아 있는 스크린샷을 지금 옮긴다.</summary>
    public void MoveNow()
    {
        if (active) ScanExisting();
    }

    void StartWatching()
    {
        watcher = new FileSystemWatcher(source)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            InternalBufferSize = 64 * 1024,
        };
        watcher.Created += (_, e) => Enqueue(e.FullPath);
        watcher.Renamed += (_, e) => Enqueue(e.FullPath);
        watcher.Changed += (_, e) => Enqueue(e.FullPath);
        watcher.Error += (_, _) => ScanExisting(); // 한꺼번에 많이 생겨 놓친 경우
        watcher.EnableRaisingEvents = true;
    }

    public void Stop()
    {
        active = false;
        cts.Cancel();
        watcher?.Dispose();
        watcher = null;
    }

    void ScanExisting()
    {
        var src = source;
        Task.Run(() =>
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(src, "Maple_*")) Enqueue(f);
            }
            catch (Exception) { }
        });
    }

    void Enqueue(string path)
    {
        var name = Path.GetFileName(path);
        if (!ScreenshotNames.IsScreenshot(name)) return;
        if (!pending.TryAdd(path, 0)) return;
        var token = cts.Token;
        Task.Run(() => MoveWhenReady(path, name, token));
    }

    async Task MoveWhenReady(string path, string name, CancellationToken token)
    {
        try
        {
            string? lastError = null;
            // 게임이 다 쓸 때까지 기다렸다가 옮긴다 (최대 약 30초)
            for (int i = 0; i < 60 && !token.IsCancellationRequested; i++)
            {
                await Task.Delay(500, token);
                if (!File.Exists(path)) return; // 이미 옮겨졌거나 지워짐
                try
                {
                    using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) { }
                    var root = await DestFor(path, name, token);
                    var target = ScreenshotNames.TargetPath(root, name, monthSubfolder, File.Exists);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Move(path, target);
                    return;
                }
                catch (IOException e) { lastError = e.Message; }
                catch (UnauthorizedAccessException e) { lastError = e.Message; }
            }
            if (!token.IsCancellationRequested) Failed?.Invoke(name, lastError ?? "시간 초과");
        }
        catch (OperationCanceledException) { }
        finally
        {
            pending.TryRemove(path, out _);
        }
    }

    /// <summary>자동 촬영이고 까닭별 폴더를 켰으면 그림을 보고 폴더를 고른다. 못 알아보면 기본 폴더.</summary>
    async Task<string> DestFor(string path, string name, CancellationToken token)
    {
        if (!ScreenshotNames.IsAutoShot(name) || !settings.AnyAutoShotSeparate) return dest;
        await classifyGate.WaitAsync(token);
        try
        {
            var kind = await AutoShotClassifier.ClassifyAsync(path);
            return settings.SeparateDest(kind) ?? dest;
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            return dest;
        }
        finally
        {
            classifyGate.Release();
        }
    }

    public void Dispose() => Stop();
}
