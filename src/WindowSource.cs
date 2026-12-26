using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SeerPin
{
    // Use from one capture worker. The caller owns each returned bitmap.
    internal sealed class WindowSource : IDisposable
    {
        internal Rectangle ClientBounds { get; private set; }
        internal bool ScreenFallback { get; private set; }
        internal bool ForceScreen { get { return forceScreen; } set { forceScreen = value; } }

        private volatile bool forceScreen;
        private volatile bool disposed;
        private IntPtr game;
        private uint gamePid;
        private readonly uint ownPid = GetCurrentProcessId();
        private readonly Stopwatch failedPrint = new Stopwatch();
        private readonly Stopwatch lastSearch = new Stopwatch();
        private readonly object gate = new object();
        private Bitmap buffer;
        private Graphics canvas;

        internal Bitmap Grab(out string status, bool detach)
        {
            lock (gate) return GrabCore(out status, detach);
        }

        private Bitmap GrabCore(out string status, bool detach)
        {
            status = "等待赛尔号窗口";
            ScreenFallback = false;
            ClientBounds = Rectangle.Empty;
            if (disposed) return null;
            Bitmap frame = null;
            try
            {
                FindGame();
                if (game == IntPtr.Zero) return null;
                if (IsIconic(game) || Cloaked(game))
                {
                    status = "游戏已最小化或隐藏";
                    return null;
                }
                Rectangle area = BoundsOf(game);
                if (area.Width < 320 || area.Height < 180 || (long)area.Width * area.Height > 40000000L)
                {
                    status = "请调整游戏窗口大小";
                    return null;
                }
                ClientBounds = area;
                if (IsHungAppWindow(game))
                {
                    status = "等待游戏响应";
                    return null;
                }

                // GDI can leave the high byte at zero. Treat it as padding, not alpha.
                frame = EnsureFrame(area.Width, area.Height);
                bool ready = false;
                if (!forceScreen && (!failedPrint.IsRunning || failedPrint.ElapsedMilliseconds >= 2000))
                {
                    IntPtr dc = canvas.GetHdc();
                    try { ready = PrintWindow(game, dc, PW_CLIENTONLY | PW_RENDERFULLCONTENT); }
                    finally { canvas.ReleaseHdc(dc); }
                    ready = ready && HasPicture(frame);
                    if (ready) failedPrint.Reset();
                    else failedPrint.Restart();
                }

                if (!ready)
                {
                    ScreenFallback = true;
                    if (!ReadForeground(frame, area, out status)) return null;
                }
                // Discard a frame if the game moved, resized or closed during capture.
                uint pid;
                GetWindowThreadProcessId(game, out pid);
                if (disposed || pid != gamePid || IsIconic(game) || !IsWindowVisible(game) ||
                    Cloaked(game) || BoundsOf(game) != area)
                {
                    status = "等待游戏窗口稳定";
                    return null;
                }
                status = ScreenFallback ? "前台取景" : "窗口取景";
                if (detach)
                    return buffer.Clone(new Rectangle(0, 0, buffer.Width, buffer.Height), PixelFormat.Format32bppRgb);
                return frame;
            }
            catch (Win32Exception) { status = "无法读取游戏画面"; }
            catch (ExternalException) { status = "游戏画面暂不可用"; }
            catch (ArgumentException) { status = "等待游戏画面恢复"; }
            catch (InvalidOperationException) { status = "等待游戏窗口恢复"; }
            return null;
        }

        private Bitmap EnsureFrame(int width, int height)
        {
            if (buffer == null || buffer.Width != width || buffer.Height != height)
            {
                if (canvas != null) canvas.Dispose();
                if (buffer != null) buffer.Dispose();
                buffer = new Bitmap(width, height, PixelFormat.Format32bppRgb);
                canvas = Graphics.FromImage(buffer);
            }
            canvas.Clear(Color.Black);
            return buffer;
        }

        private void FindGame()
        {
            if (game == IntPtr.Zero && lastSearch.IsRunning && lastSearch.ElapsedMilliseconds < 1000)
                return;
            uint pid;
            if (game != IntPtr.Zero && GetWindowThreadProcessId(game, out pid) != 0 &&
                gamePid == pid && IsWindowVisible(game))
                return;

            lastSearch.Restart();
            IntPtr found = IntPtr.Zero;
            uint foundPid = 0;
            // Only read titles for the game process, never for unrelated apps.
            HashSet<uint> candidates = new HashSet<uint>();
            foreach (Process process in Process.GetProcessesByName("Seer"))
                using (process) candidates.Add((uint)process.Id);
            if (candidates.Count == 0)
            {
                game = IntPtr.Zero;
                gamePid = 0;
                return;
            }
            EnumWindows(delegate(IntPtr h, IntPtr unused)
            {
                if (!IsWindowVisible(h)) return true;
                uint id;
                GetWindowThreadProcessId(h, out id);
                if (!candidates.Contains(id) || id == ownPid) return true;
                StringBuilder name = new StringBuilder(128);
                GetClassName(h, name, name.Capacity);
                if (name.ToString() != "UnityWndClass")
                {
                    GetWindowText(h, name, name.Capacity);
                    if (!name.ToString().Contains("赛尔号")) return true;
                }
                found = h;
                foundPid = id;
                return IsIconic(h) || Cloaked(h);
            }, IntPtr.Zero);
            if (found != game || foundPid != gamePid) failedPrint.Reset();
            game = found;
            gamePid = foundPid;
        }

        private static Rectangle BoundsOf(IntPtr h)
        {
            Rect r;
            Point origin = Point.Empty;
            if (!GetClientRect(h, out r) || !ClientToScreen(h, ref origin)) return Rectangle.Empty;
            return new Rectangle(origin.X, origin.Y, r.Right - r.Left, r.Bottom - r.Top);
        }

        private static bool HasPicture(Bitmap frame)
        {
            int low = 255, high = 0, lit = 0;
            for (int y = 1; y < 20; y += 2)
            for (int x = 1; x < 32; x += 2)
            {
                Color c = frame.GetPixel(frame.Width * x / 32, frame.Height * y / 20);
                int value = (c.R + c.G * 2 + c.B) / 4;
                if (value > 15) ++lit;
                low = Math.Min(low, value);
                high = Math.Max(high, value);
                if (lit >= 6 && high - low > 12) return true;
            }
            return false;
        }

        private bool ReadForeground(Bitmap frame, Rectangle area, out string status)
        {
            status = "请将游戏移至屏幕内";
            // A virtual desktop can contain gaps between differently sized monitors.
            using (Region missing = new Region(area))
            using (Matrix identity = new Matrix())
            {
                foreach (Screen screen in Screen.AllScreens) missing.Exclude(screen.Bounds);
                if (missing.GetRegionScans(identity).Length != 0) return false;
            }

            // Screen copy is not atomic. Check occlusion on both sides of the copy
            // and mask our own panel at both positions if the user moved it.
            List<Rectangle> masks = new List<Rectangle>();
            if (!CheckForeground(area, masks, out status)) return false;
            canvas.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
            if (!CheckForeground(area, masks, out status)) return false;
            foreach (Rectangle mask in masks) canvas.FillRectangle(Brushes.Black, mask);
            if (HasPicture(frame)) return true;
            status = "画面为空，请用窗口模式";
            return false;
        }

        private bool CheckForeground(Rectangle area, List<Rectangle> masks, out string status)
        {
            status = "请将赛尔号切至前台";
            IntPtr foreground=GetForegroundWindow();
            uint foregroundId;
            GetWindowThreadProcessId(foreground,out foregroundId);
            if ((foreground != game && foregroundId != ownPid) || BoundsOf(game) != area) return false;
            bool reached = false;
            EnumWindows(delegate(IntPtr h, IntPtr unused)
            {
                if (h == game) { reached = true; return false; }
                if (!IsWindowVisible(h) || IsIconic(h) || Cloaked(h)) return true;
                Rect r;
                if (GetFrameRect(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, 16) != 0 &&
                    !GetWindowRect(h, out r)) return false;
                Rectangle overlap = Rectangle.Intersect(area,
                    Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
                if (overlap.Width <= 0 || overlap.Height <= 0) return true;
                uint id;
                GetWindowThreadProcessId(h, out id);
                if (id != ownPid) return false;
                overlap.Offset(-area.X, -area.Y);
                masks.Add(overlap);
                return true;
            }, IntPtr.Zero);
            if (!reached) status = "游戏被其他窗口遮挡";
            return reached;
        }

        private static bool Cloaked(IntPtr h)
        {
            int flags;
            return GetCloakFlags(h, DWMWA_CLOAKED, out flags, 4) == 0 && flags != 0;
        }

        public void Dispose()
        {
            disposed = true;
            lock (gate)
            {
                if (canvas != null) { canvas.Dispose(); canvas = null; }
                if (buffer != null) { buffer.Dispose(); buffer = null; }
            }
        }

        private const uint PW_CLIENTONLY = 1, PW_RENDERFULLCONTENT = 2;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }
        private delegate bool EnumProc(IntPtr h, IntPtr param);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr param);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr h, StringBuilder name, int capacity);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr h, StringBuilder name, int capacity);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out Rect rect);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Rect rect);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref Point point);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
        private static extern int GetFrameRect(IntPtr h, int attribute, out Rect value, int size);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
        private static extern int GetCloakFlags(IntPtr h, int attribute, out int value, int size);
    }
}
