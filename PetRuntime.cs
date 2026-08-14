using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopPetFriends
{
    public struct PixelPoint
    {
        public int X;
        public int Y;

        public PixelPoint(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    public static class PetDragMath
    {
        public static PixelPoint TargetWindowPixels(
            PixelPoint cursorPixels,
            PixelPoint grabOffsetPixels)
        {
            return new PixelPoint(
                cursorPixels.X - grabOffsetPixels.X,
                cursorPixels.Y - grabOffsetPixels.Y);
        }

        public static double DipToPixels(double dips, int dpi)
        {
            return dips * Math.Max(1, dpi) / 96.0;
        }

        public static double PixelsToDip(double pixels, int dpi)
        {
            return pixels * 96.0 / Math.Max(1, dpi);
        }
    }

    public struct PetScreenPosition
    {
        public double Left;
        public double Top;
    }

    public static class PetDisplayGuard
    {
        public static PetScreenPosition Clamp(
            double left,
            double top,
            double width,
            double height,
            double virtualLeft,
            double virtualTop,
            double virtualWidth,
            double virtualHeight,
            double visibleMargin)
        {
            return ClampContent(
                left, top, width, height,
                0.0, 0.0, width, height,
                virtualLeft, virtualTop, virtualWidth, virtualHeight,
                visibleMargin);
        }

        public static PetScreenPosition ClampContent(
            double left,
            double top,
            double windowWidth,
            double windowHeight,
            double contentLeft,
            double contentTop,
            double contentWidth,
            double contentHeight,
            double virtualLeft,
            double virtualTop,
            double virtualWidth,
            double virtualHeight,
            double visibleMargin)
        {
            if (double.IsNaN(left) || double.IsInfinity(left))
                left = virtualLeft + virtualWidth - windowWidth - 24.0;
            if (double.IsNaN(top) || double.IsInfinity(top))
                top = virtualTop + virtualHeight - windowHeight - 24.0;
            double safeContentWidth = Math.Max(1.0, contentWidth);
            double safeContentHeight = Math.Max(1.0, contentHeight);
            double marginX = Math.Max(1.0,
                Math.Min(safeContentWidth, visibleMargin));
            double marginY = Math.Max(1.0,
                Math.Min(safeContentHeight, visibleMargin));
            PetScreenPosition result = new PetScreenPosition();
            result.Left = Math.Max(
                virtualLeft - contentLeft - safeContentWidth + marginX,
                Math.Min(
                    virtualLeft + virtualWidth - contentLeft - marginX,
                    left));
            result.Top = Math.Max(
                virtualTop - contentTop,
                Math.Min(
                    virtualTop + virtualHeight - contentTop - marginY,
                    top));
            return result;
        }
    }

    public static class PetSongMatcher
    {
        public static string Normalize(string title, string artistName)
        {
            if (string.IsNullOrEmpty(title))
                return string.Empty;
            string value = Path.GetFileNameWithoutExtension(title)
                .Replace("《", string.Empty)
                .Replace("》", string.Empty);
            if (!string.IsNullOrWhiteSpace(artistName))
                value = value.Replace(artistName, string.Empty);
            value = value.Trim();
            int position = 0;
            while (position < value.Length && char.IsDigit(value[position]))
                position++;
            while (position < value.Length &&
                   (char.IsWhiteSpace(value[position]) ||
                    value[position] == '.' ||
                    value[position] == '-' ||
                    value[position] == '_' ||
                    value[position] == '．'))
            {
                position++;
            }
            if (position > 0 && position < value.Length)
                value = value.Substring(position);
            StringBuilder normalized = new StringBuilder();
            foreach (char character in value)
            {
                if (char.IsLetterOrDigit(character))
                    normalized.Append(char.ToLowerInvariant(character));
            }
            return normalized.ToString();
        }
    }

    public sealed class PetRuntimePausePolicy
    {
        private DateTime nextRefresh = DateTime.MinValue;
        private bool cached;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public int Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SystemPowerStatus
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out NativeRect rectangle);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(
            IntPtr window,
            out uint processId);

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

        public bool ShouldPauseIdleAnimations()
        {
            if (DateTime.UtcNow < nextRefresh)
                return cached;
            nextRefresh = DateTime.UtcNow.AddSeconds(2);
            try
            {
                cached = IsPresentationMode() || IsEnergySaverOn() ||
                    IsOtherApplicationFullScreen();
            }
            catch (Exception ex)
            {
                PetLog.WriteException("检测运行模式", ex);
                cached = false;
            }
            return cached;
        }

        private static bool IsPresentationMode()
        {
            int state;
            if (SHQueryUserNotificationState(out state) != 0)
                return false;
            // Busy, running Direct3D fullscreen, presentation mode, or app mode.
            return state == 2 || state == 3 || state == 4 || state == 5;
        }

        private static bool IsEnergySaverOn()
        {
            SystemPowerStatus status;
            return GetSystemPowerStatus(out status) && status.SystemStatusFlag != 0;
        }

        private static bool IsOtherApplicationFullScreen()
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
                return false;
            uint processId;
            GetWindowThreadProcessId(foreground, out processId);
            if (processId == (uint)Process.GetCurrentProcess().Id)
                return false;
            NativeRect window;
            if (!GetWindowRect(foreground, out window))
                return false;
            IntPtr monitor = MonitorFromWindow(foreground, 2);
            MonitorInfo info = new MonitorInfo();
            info.Size = Marshal.SizeOf(typeof(MonitorInfo));
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
                return false;
            const int tolerance = 2;
            return Math.Abs(window.Left - info.Monitor.Left) <= tolerance &&
                Math.Abs(window.Top - info.Monitor.Top) <= tolerance &&
                Math.Abs(window.Right - info.Monitor.Right) <= tolerance &&
                Math.Abs(window.Bottom - info.Monitor.Bottom) <= tolerance;
        }
    }
}
