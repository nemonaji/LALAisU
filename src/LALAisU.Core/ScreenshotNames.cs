using System.Globalization;
using System.Text.RegularExpressions;

namespace LALAisU.Core;

/// <summary>게임이 저장하는 스크린샷 이름(Maple_260519_204744.png)만 골라내고, 옮길 경로를 정한다.</summary>
public static partial class ScreenshotNames
{
    // 직접 찍은 것: Maple_260519_204744.png / 자동 촬영: Maple_A_260816_153743.png
    // 같은 초에 여러 장이면 뒤에 "(1)" 이 붙는다
    [GeneratedRegex(@"^Maple_(A_)?(\d{6})_(\d{6})(?: ?\(\d+\))?\.(png|jpe?g|bmp)$", RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    public static bool IsScreenshot(string fileName) => Pattern().IsMatch(fileName);

    /// <summary>레벨 업·업적·몬스터컬렉션 등으로 게임이 자동으로 찍은 스크린샷인지.</summary>
    public static bool IsAutoShot(string fileName) => Pattern().Match(fileName) is { Success: true } m && m.Groups[1].Success;

    /// <summary>파일 이름의 날짜(yyMMdd)로 "2026-05" 같은 폴더 이름을 만든다. 날짜가 이상하면 null.</summary>
    public static string? MonthFolder(string fileName)
    {
        var m = Pattern().Match(fileName);
        if (!m.Success) return null;
        return DateTime.TryParseExact(m.Groups[2].Value, "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("yyyy-MM", CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>옮길 경로. 같은 이름이 있으면 " (2)", " (3)" … 을 붙인다.</summary>
    public static string TargetPath(string destRoot, string fileName, bool monthSubfolder, Func<string, bool> exists)
    {
        var dir = destRoot;
        if (monthSubfolder && MonthFolder(fileName) is { } month) dir = Path.Combine(destRoot, month);

        var target = Path.Combine(dir, fileName);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (int i = 2; exists(target); i++) target = Path.Combine(dir, $"{stem} ({i}){ext}");
        return target;
    }

    /// <summary>원본·대상 폴더 조합이 문제없으면 null, 문제가 있으면 사유.</summary>
    public static string? Validate(string source, string dest)
    {
        if (string.IsNullOrWhiteSpace(source)) return "게임 저장 폴더를 정해 주세요.";
        if (string.IsNullOrWhiteSpace(dest)) return "옮길 폴더를 정해 주세요.";
        string src, dst;
        try
        {
            src = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
            dst = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dest));
        }
        catch (Exception)
        {
            return "폴더 경로가 올바르지 않아요.";
        }
        if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase)) return "게임 저장 폴더와 옮길 폴더가 같아요.";
        return null;
    }
}
