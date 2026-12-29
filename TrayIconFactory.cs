using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MoveBreak
{
    /// <summary>Draws the tray icon in code (gradient badge with a little figure), so no .ico file is needed.</summary>
    internal static class TrayIconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon Create(int size = 32)
        {
            using var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float k = size / 32f;
                g.ScaleTransform(k, k);

                using var bg = new LinearGradientBrush(new Rectangle(0, 0, 32, 32),
                    Color.FromArgb(99, 102, 241), Color.FromArgb(20, 184, 166), 45f);
                g.FillEllipse(bg, 1, 1, 30, 30);

                using var pen = new Pen(Color.White, 2.6f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                g.FillEllipse(Brushes.White, 13f, 4f, 6f, 6f);   // head
                g.DrawLine(pen, 16, 12, 16, 19);                 // body
                g.DrawLine(pen, 16, 13.5f, 10, 8.5f);            // arms up
                g.DrawLine(pen, 16, 13.5f, 22, 8.5f);
                g.DrawLine(pen, 16, 19, 11.5f, 26);              // legs
                g.DrawLine(pen, 16, 19, 20.5f, 26);
            }

            IntPtr h = bmp.GetHicon();
            try
            {
                using var tmp = Icon.FromHandle(h);
                return (Icon)tmp.Clone();
            }
            finally
            {
                DestroyIcon(h);
            }
        }
    }
}
