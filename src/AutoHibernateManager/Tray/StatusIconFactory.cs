using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace AutoHibernateManager.Tray;

public static class StatusIconFactory
{
    public static Icon Create(AppMode mode)
    {
        var accent = mode switch
        {
            AppMode.Ready => Color.FromArgb(57, 205, 145),
            AppMode.Blocked => Color.FromArgb(244, 183, 64),
            AppMode.Error => Color.FromArgb(235, 91, 108),
            _ => Color.FromArgb(82, 155, 255)
        };
        using var bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            var shield = new[]
            {
                new Point(16, 2), new Point(27, 6), new Point(26, 17), new Point(22, 24),
                new Point(16, 30), new Point(10, 24), new Point(6, 17), new Point(5, 6)
            };
            using var shieldPath = new GraphicsPath();
            shieldPath.AddPolygon(shield);
            using var fill = new SolidBrush(Color.FromArgb(20, 34, 56));
            using var outline = new Pen(accent, 2.2f) { LineJoin = LineJoin.Round };
            graphics.FillPath(fill, shieldPath);
            graphics.DrawPath(outline, shieldPath);
            using var moon = new SolidBrush(Color.FromArgb(237, 245, 255));
            graphics.FillEllipse(moon, 10, 9, 13, 13);
            graphics.FillEllipse(fill, 15, 6, 13, 13);
            using var statusDot = new SolidBrush(accent);
            graphics.FillEllipse(statusDot, 20, 20, 5, 5);
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var source = Icon.FromHandle(handle);
            return (Icon)source.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
