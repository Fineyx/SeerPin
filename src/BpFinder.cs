using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

namespace SeerPin
{
    // All coordinates are relative to the two vertical side labels on the
    // reference BP screen. Neither the window size nor its borders are fixed.
    internal static unsafe class BpFinder
    {
        private struct Label
        {
            public double X, Y;
            public int Width, Height;
        }

        internal static Rectangle Find(Bitmap frame)
        {
            if (frame == null || frame.Width < 440 || frame.Height < 220)
                return Rectangle.Empty;
            var data = frame.LockBits(new Rectangle(Point.Empty, frame.Size),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                var labels = FindLabels(data);
                for (int i = 0; i < labels.Count; i++)
                {
                    for (int j = i + 1; j < labels.Count; j++)
                    {
                        Label a = labels[i], b = labels[j];
                        double sx = Math.Abs(a.X - b.X) / 877.0;
                        if (sx < .35 || Math.Abs(a.Y - b.Y) > 2.5 * sx + 1 ||
                            Math.Abs(a.Width - 20 * sx) > 3 * sx + 2 ||
                            Math.Abs(b.Width - 20 * sx) > 3 * sx + 2 ||
                            Math.Abs(a.Height - b.Height) > 2 * sx + 1)
                            continue;
                        double sy = (a.Height + b.Height) / 100.0;
                        if (sy < .78 * sx || sy > 1.26 * sx) continue;
                        double x = (a.X + b.X) / 2 + 71.5 * sx;
                        double y = (a.Y + b.Y) / 2;
                        if (x + 574 * sx >= data.Width || y + 540 * sy >= data.Height)
                            continue;
                        sy = FitGrid(data, x, y, sx, sy);
                        if (sy > 0)
                            return new Rectangle((int)Math.Round(x), (int)Math.Round(y + 82 * sy),
                                (int)Math.Round(594 * sx), (int)Math.Round(519 * sy));
                    }
                }
                return Rectangle.Empty;
            }
            finally { frame.UnlockBits(data); }
        }

        private static bool White(byte* p)
        {
            return p[2] >= 141 && p[1] >= 151 && p[0] >= 178;
        }

        private static bool Panel(byte* p)
        {
            return p[2] < 135 && p[0] >= 130 && p[0] - p[2] > 62 && p[0] - p[1] > 46;
        }

        // A horizontal stroke in the lower glyph is nearly one glyph wide.
        // Use these runs as cheap seeds, then measure both glyphs together.
        private static List<Label> FindLabels(BitmapData data)
        {
            var result = new List<Label>();
            int max = Math.Min(data.Width / 38, data.Height / 22);
            for (int y = 12; y < data.Height - 170; y++)
            {
                byte* row = (byte*)data.Scan0 + y * data.Stride;
                int x = 0;
                while (x < data.Width)
                {
                    if (!White(row + x * 4)) { x++; continue; }
                    int start = x++;
                    while (x < data.Width && White(row + x * 4)) x++;
                    int length = x - start;
                    if (length < 6 || length > max) continue;
                    int cx = (start + x) / 2;
                    int r = (length * 4 + 2) / 5;
                    if (cx < r || cx + r >= data.Width || y < 2 * length ||
                        y + length * 21 >= data.Height ||
                        !Panel(row + (cx - r) * 4) || !Panel(row + (cx + r) * 4))
                        continue;
                    Label found;
                    if (!ReadLabel(data, cx, y, length, r, out found)) continue;
                    bool duplicate = false;
                    foreach (Label old in result)
                    {
                        if (Math.Abs(old.X - found.X) < r && Math.Abs(old.Y - found.Y) < r)
                        { duplicate = true; break; }
                    }
                    if (!duplicate) result.Add(found);
                    if (result.Count >= 80) return result;
                }
            }
            return result;
        }

        private static bool ReadLabel(BitmapData data, int x, int y, int w, int r, out Label label)
        {
            label = new Label();
            int first = Math.Max(0, y - w * 5 / 2), last = y + w * 3 / 2;
            int left = x + r, right = x - r, top = last, bottom = first;
            int points = 0, gap = 0;
            for (int py = first; py <= last; py++)
            {
                byte* row = (byte*)data.Scan0 + py * data.Stride;
                if (!Panel(row + (x-r) * 4) || !Panel(row + (x+r) * 4)) return false;
                int before = points;
                for (int px = x - r + 1; px < x + r; px++)
                {
                    if (!White(row + px * 4)) continue;
                    left = Math.Min(left, px);
                    right = Math.Max(right, px);
                    points++;
                }
                if (before == points) continue;
                if (before != 0) gap = Math.Max(gap, py - bottom - 1);
                top = Math.Min(top, py);
                bottom = py;
            }
            int width = right - left + 1, height = bottom - top + 1;
            if (top <= first || bottom >= last || width < .8 * w || width > 1.35 * w ||
                height < 1.85 * width || height > 3.25 * width ||
                gap < height * .07 || gap > height * .28 ||
                points < width * height * .14 || points > width * height * .66)
                return false;
            label.X = (left + right + 1) / 2.0;
            label.Y = (top + bottom + 1) / 2.0;
            label.Width = width;
            label.Height = height;
            return true;
        }

        // The height of a 50 px label alone cannot predict the last row to
        // pixel accuracy. Refine the vertical scale against the six frame
        // edges. Banned slots can be almost black, so vote per visible card.
        private static double FitGrid(BitmapData data, double x, double y, double sx, double sy)
        {
            double best = 0, bestScore = 0;
            int min = (int)Math.Floor((sy * .97 - .04) * 592);
            int max = (int)Math.Ceiling((sy * 1.03 + .04) * 592);
            for (int span = min; span <= max; span++)
            {
                double scale = span / 592.0;
                double score = 0;
                int matches = 0;
                for (int row = 0; row < 3; row++)
                {
                    int top = (int)(y + (89.8 + row * 172.8) * scale);
                    int bot = (int)(y + (245.5 + row * 172.8) * scale);
                    int outside = Math.Max(2, (int)Math.Round(5 * scale));
                    if (bot + outside >= data.Height && row != 2) continue;
                    for (int col = 0; col < 4; col++)
                    {
                        double center = x + (74.25 + col * 148.5) * sx;
                        int a = Border(data, center, sx, top, -outside);
                        int b = Border(data, center, sx, bot, outside);
                        if (a >= 6 && b >= 6) matches++;
                        score += Math.Max(0, a - 4) + Math.Max(0, b - 4);
                    }
                }
                score -= Math.Abs(sy - scale) * 8;
                if (matches >= 2 && score > bestScore)
                {
                    bestScore = score;
                    best = scale;
                }
            }
            return best;
        }

        private static int Border(BitmapData data, double center, double sx, int y, int outside)
        {
            if (y < 0 || y >= data.Height) return 0;
            byte* row = (byte*)data.Scan0 + y * data.Stride;
            bool check = y + outside >= 0 && y + outside < data.Height;
            int hits = 0;
            for (int i = -5; i <= 5; i++)
            {
                int x = (int)(center + 10 * i * sx);
                if (x < 0 || x >= data.Width) continue;
                byte* p = row + x * 4;
                if (p[0] >= 137 && p[0] - p[1] >= 34 && p[1] - p[2] >= 13 &&
                    (!check || p[0] - p[outside * data.Stride] > 30))
                    hits++;
            }
            return hits;
        }
    }
}
