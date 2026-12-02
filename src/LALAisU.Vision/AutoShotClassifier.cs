using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using LALAisU.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;

namespace LALAisU.Vision;

/// <summary>
/// 자동 촬영 스크린샷(Maple_A_…)이 무엇 때문에 찍혔는지 저장된 파일만 보고 판단한다.
/// 게임 화면 크기가 달라도 알림의 위치·크기는 화면 높이에 비례하므로, 높이 1080 기준 좌표(화면 중심 기준)로 본다.
/// </summary>
public static partial class AutoShotClassifier
{
    // ── 레벨 업: 위쪽 "레벨 NNN / 레벨이 올랐습니다!" 글자 ──
    internal static readonly (int, int, int, int) LevelBand = (-260, -400, 260, -255);

    [GeneratedRegex(@"레벨\s*\d{2,3}|레벨이|올랐|을랐|랐습")]
    private static partial Regex LevelText();

    // ── 업적: 등급(초록·보라·금·파랑)마다 색은 달라도 띠의 금색 테두리 위·아래 줄은 늘 같은 자리 ──
    const int FrameTopDy0 = -101, FrameTopDy1 = -92, FrameTopInside = -85;
    const int FrameBottomDy0 = -41, FrameBottomDy1 = -32, FrameBottomInside = -47;
    const double FrameThreshold = 0.8;

    // ── 몬스터컬렉션: "몬스터컬렉션에 새로운 몬스터가 추가되었습니다" 주황 글자 모양 ──
    // 기준 모양은 Maple_A_261203_045006.png 의 dy -132..-88, dx -375..365 영역 주황 글자.
    // 알림이 쌓이면 위아래로 밀리므로 dy -360..0 을 훑는다.
    const int CollectionDx0 = -375;
    const double CollectionThreshold = 0.15;
    static readonly Lazy<(int W, int H, bool[] On)> CollectionTemplate = new(LoadTemplate);

    static OcrEngine? engine;
    internal static OcrEngine Ocr => engine ??=
        OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("ko"))
        ?? throw new InvalidOperationException("한국어 글자 인식(OCR)을 쓸 수 없어요.");

    public static bool OcrAvailable
    {
        get
        {
            try { return Ocr != null; }
            catch (Exception) { return false; }
        }
    }

    /// <summary>판단 결과와 근거(시험용).</summary>
    public sealed record Result(AutoShotKind Kind, string Evidence);

    public static async Task<AutoShotKind> ClassifyAsync(string path) => (await ExplainAsync(path)).Kind;

    public static async Task<Result> ExplainAsync(string path)
    {
        var img = await Pixels.LoadAsync(path);

        // 1) 레벨 업 (업적 띠가 같이 떠 있어도 레벨 업이 먼저)
        //    빛 효과에 묻히면 흰 글자·주황 글자만 남겨서 다시 읽는다
        foreach (var mask in new Func<byte, byte, byte, bool>?[] { null, IsBrightWhite, IsNoticeOrange })
        {
            var level = await img.ReadAsync(Ocr, img.Region(LevelBand), 2, mask);
            if (LevelText().IsMatch(level)) return new(AutoShotKind.LevelUp, level);
        }

        // 2) 업적
        double frame = FrameScore(img);
        if (frame >= FrameThreshold) return new(AutoShotKind.Achievement, $"frame={frame:F2}");

        // 3) 몬스터컬렉션
        double collection = CollectionScore(img);
        if (collection >= CollectionThreshold) return new(AutoShotKind.MonsterCollection, $"collection={collection:F3}");

        return new(AutoShotKind.Other, $"frame={frame:F2} collection={collection:F3}");
    }

    /// <summary>업적 띠 금색 테두리의 위·아래 줄이 가로로 얼마나 이어지는지 (0~1).</summary>
    static double FrameScore(Pixels img)
    {
        double best = 0;
        for (int off = -6; off <= 6; off += 2)
        {
            int hit = 0, total = 0;
            for (int dx = -250; dx < 250; dx += 2)
            {
                total++;
                if (FrameLine(img, dx, FrameTopDy0 + off, FrameTopDy1 + off, FrameTopInside + off)
                    && FrameLine(img, dx, FrameBottomDy0 + off, FrameBottomDy1 + off, FrameBottomInside + off))
                    hit++;
            }
            best = Math.Max(best, (double)hit / total);
        }
        return best;
    }

    // 줄 구간에서 가장 밝은 점이 띠 안쪽보다 충분히 밝고 금빛(파랑이 적음)이면 테두리 줄
    static bool FrameLine(Pixels img, int dx, int dy0, int dy1, int dyInside)
    {
        double bestLum = -1;
        (byte r, byte g, byte b) bestPx = default;
        for (int dy = dy0; dy < dy1; dy++)
        {
            var p = img.At(dx, dy);
            double lum = Lum(p.r, p.g, p.b);
            if (lum > bestLum) { bestLum = lum; bestPx = p; }
        }
        var inside = img.At(dx, dyInside);
        return bestLum - Lum(inside.r, inside.g, inside.b) >= 25
               && bestPx.r >= bestPx.b + 15 && bestPx.g >= bestPx.b;
    }

    /// <summary>
    /// 주황 글자 모양이 기준 모양과 얼마나 겹치는지.
    /// (기준 글자 자리에 주황이 있는 비율) − (기준 글자가 없는 자리에 주황이 있는 비율)
    /// 그래서 주황 배경이나 데미지 숫자만으로는 점수가 오르지 않는다.
    /// </summary>
    static double CollectionScore(Pixels img)
    {
        var (tw, th, on) = CollectionTemplate.Value;
        const int rows = 360, cols = 1000, dyTop = -360, dxLeft = -500;

        // 높이 1080 기준 dy -360..0, dx -500..500 의 주황 글자 지도와 누적 합
        var warm = new bool[rows * cols];
        var sum = new int[(rows + 1) * (cols + 1)];
        for (int y = 0; y < rows; y++)
        {
            int rowSum = 0;
            for (int x = 0; x < cols; x++)
            {
                var p = img.At(dxLeft + x, dyTop + y);
                bool w = IsNoticeWarm(p.r, p.g, p.b);
                warm[y * cols + x] = w;
                rowSum += w ? 1 : 0;
                sum[(y + 1) * (cols + 1) + x + 1] = sum[y * (cols + 1) + x + 1] + rowSum;
            }
        }

        int onCount = on.Count(b => b);
        int offCount = tw * th - onCount;
        var onIdx = new List<(int y, int x)>(onCount);
        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
                if (on[y * tw + x]) onIdx.Add((y, x));

        double best = 0;
        int baseX = CollectionDx0 - dxLeft;
        for (int y0 = 0; y0 + th <= rows; y0 += 2)
        {
            for (int shift = -8; shift <= 8; shift += 4)
            {
                int x0 = baseX + shift;
                if (x0 < 0 || x0 + tw > cols) continue;
                int inT = 0;
                foreach (var (ty, tx) in onIdx)
                    if (warm[(y0 + ty) * cols + x0 + tx]) inT++;
                int window = sum[(y0 + th) * (cols + 1) + x0 + tw] - sum[y0 * (cols + 1) + x0 + tw]
                             - sum[(y0 + th) * (cols + 1) + x0] + sum[y0 * (cols + 1) + x0];
                double score = (double)inT / onCount - (double)(window - inT) / offCount;
                if (score > best) best = score;
            }
        }
        return best;
    }

    static (int, int, bool[]) LoadTemplate()
    {
        using var s = typeof(AutoShotClassifier).Assembly.GetManifestResourceStream("LALAisU.Vision.collection_text.bin")
                      ?? throw new InvalidOperationException("기준 모양 파일이 없어요.");
        using var br = new BinaryReader(s);
        int w = br.ReadUInt16(), h = br.ReadUInt16();
        var bytes = br.ReadBytes((w * h + 7) / 8);
        var on = new bool[w * h];
        for (int i = 0; i < on.Length; i++) on[i] = (bytes[i >> 3] & (0x80 >> (i & 7))) != 0;
        return (w, h, on);
    }

    static double Lum(byte r, byte g, byte b) => 0.3 * r + 0.59 * g + 0.11 * b;

    // 레벨 업 글자 (흰색)
    internal static bool IsBrightWhite(byte r, byte g, byte b) => r >= 225 && g >= 225 && b >= 215;

    // 화면 가운데 알림 글자의 주황색
    internal static bool IsNoticeOrange(byte r, byte g, byte b) => r >= 180 && b <= 140 && r > g && r - b >= 90;

    // 주황~노랑 글자 전체 (그라데이션 위쪽 노란 부분까지)
    internal static bool IsNoticeWarm(byte r, byte g, byte b) => r >= 170 && g >= 90 && b <= 150 && r - b >= 70;

    /// <summary>BGRA 픽셀 배열. 1080 기준 좌표로 픽셀을 꺼내고, 잘라서 글자를 읽는다.</summary>
    internal sealed class Pixels
    {
        public readonly int W, H;
        readonly byte[] data;
        readonly double k, cx, cy;

        Pixels(int w, int h, byte[] d)
        {
            W = w; H = h; data = d;
            k = h / 1080.0; cx = w / 2.0; cy = h / 2.0;
        }

        public static async Task<Pixels> LoadAsync(string path)
        {
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
            using var stream = await file.OpenAsync(FileAccessMode.Read);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bmp = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            var bytes = new byte[bmp.PixelWidth * bmp.PixelHeight * 4];
            bmp.CopyToBuffer(bytes.AsBuffer());
            return new Pixels(bmp.PixelWidth, bmp.PixelHeight, bytes);
        }

        /// <summary>높이 1080 기준, 화면 중심에서 (dx, dy) 떨어진 픽셀. 밖이면 검정.</summary>
        public (byte r, byte g, byte b) At(int dx, int dy)
        {
            int x = (int)(cx + dx * k), y = (int)(cy + dy * k);
            if (x < 0 || y < 0 || x >= W || y >= H) return (0, 0, 0);
            int i = (y * W + x) * 4;
            return (data[i + 2], data[i + 1], data[i]);
        }

        /// <summary>1080 높이 기준 중심 좌표 영역을 이 그림의 픽셀 영역으로 바꾼다.</summary>
        public (int x0, int y0, int x1, int y1) Region((int dx0, int dy0, int dx1, int dy1) r)
        {
            int x0 = Math.Clamp((int)(cx + r.dx0 * k), 0, W - 1), x1 = Math.Clamp((int)(cx + r.dx1 * k), 1, W);
            int y0 = Math.Clamp((int)(cy + r.dy0 * k), 0, H - 1), y1 = Math.Clamp((int)(cy + r.dy1 * k), 1, H);
            return (x0, y0, x1, y1);
        }

        /// <summary>영역을 높이 1080 기준 크기로 맞춘 뒤 scale배 키워 글자를 읽는다. mask가 있으면 그 색만 검은 글자로 남긴다.</summary>
        public async Task<string> ReadAsync(OcrEngine ocr, (int x0, int y0, int x1, int y1) r, double scale, Func<byte, byte, byte, bool>? mask)
        {
            double f = scale / k;
            int ow = Math.Max(1, (int)((r.x1 - r.x0) * f)), oh = Math.Max(1, (int)((r.y1 - r.y0) * f));
            var outBytes = new byte[ow * oh * 4];
            for (int y = 0; y < oh; y++)
            {
                int sy = Math.Min(r.y1 - 1, r.y0 + (int)(y / f));
                for (int x = 0; x < ow; x++)
                {
                    int sx = Math.Min(r.x1 - 1, r.x0 + (int)(x / f));
                    int si = (sy * W + sx) * 4, di = (y * ow + x) * 4;
                    if (mask == null)
                    {
                        outBytes[di] = data[si];
                        outBytes[di + 1] = data[si + 1];
                        outBytes[di + 2] = data[si + 2];
                    }
                    else
                    {
                        byte v = mask(data[si + 2], data[si + 1], data[si]) ? (byte)0 : (byte)255;
                        outBytes[di] = outBytes[di + 1] = outBytes[di + 2] = v;
                    }
                    outBytes[di + 3] = 255;
                }
            }
            using var bmp = SoftwareBitmap.CreateCopyFromBuffer(outBytes.AsBuffer(), BitmapPixelFormat.Bgra8, ow, oh, BitmapAlphaMode.Premultiplied);
            var result = await ocr.RecognizeAsync(bmp);
            return string.Join(" ", result.Lines.Select(l => l.Text));
        }
    }
}
