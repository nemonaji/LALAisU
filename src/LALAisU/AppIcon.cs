using System.Drawing.Drawing2D;

namespace LALAisU;

/// <summary>트레이 아이콘을 그려서 만든다 (게임 이미지는 쓰지 않음).</summary>
static class AppIcon
{
    public static Icon Create(bool warning = false)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var color = warning ? Color.FromArgb(200, 40, 40) : Color.FromArgb(232, 120, 30);
            using var b = new SolidBrush(color);
            g.FillEllipse(b, 1, 1, 30, 30);
            using var f = new Font("맑은 고딕", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, warning ? "!" : "L", f, new Rectangle(0, 0, 32, 32), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        var h = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(h).Clone(); }
        finally { Native.DestroyIcon(h); }
    }
}
