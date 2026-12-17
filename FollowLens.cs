// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("随鼠聚焦")]
[assembly: System.Reflection.AssemblyDescription("便携式鼠标跟随聚焦与局部放大工具")]
[assembly: System.Reflection.AssemblyCompany("FollowLens")]
[assembly: System.Reflection.AssemblyProduct("随鼠聚焦")]
[assembly: System.Reflection.AssemblyVersion("1.6.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.6.0.0")]

namespace FollowLens
{
    internal static class Native
    {
        internal const int WM_HOTKEY = 0x0312, WM_APP_SHOW = 0x8002;
        internal const int WM_APP_WHEEL = 0x8003, WM_APP_ADJUST = 0x8004, WM_APP_MOUSE_FAILED = 0x8005;
        internal const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
        internal const int WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
        internal const int WH_MOUSE_LL = 14;
        internal const int WM_MOUSEWHEEL = 0x20A;
        internal const int WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202;
        internal const int WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205;
        internal const int WM_MBUTTONDOWN = 0x207, WM_MBUTTONUP = 0x208;
        internal const int LLMHF_INJECTED = 0x01, LLMHF_LOWER_IL_INJECTED = 0x02;
        internal const uint MOUSEEVENTF_MOVE = 0x0001, MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004;
        internal const uint MOUSEEVENTF_RIGHTDOWN = 0x0008, MOUSEEVENTF_RIGHTUP = 0x0010;
        internal const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020, MOUSEEVENTF_MIDDLEUP = 0x0040;
        internal const uint MOUSEEVENTF_ABSOLUTE = 0x8000, MOUSEEVENTF_VIRTUALDESK = 0x4000;
        internal const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;
        internal static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        internal delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] internal struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] internal struct SIZE { public int Width, Height; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] internal struct BLEND { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)] internal struct RECT
        {
            public int Left, Top, Right, Bottom;
            public RECT(int x, int y, int w, int h) { Left = x; Top = y; Right = x + w; Bottom = y + h; }
        }
        [StructLayout(LayoutKind.Sequential)] internal struct MOUSE
        {
            public POINT Point; public uint MouseData, Flags, Time; public UIntPtr Extra;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct MOUSEINPUT
        {
            public int X, Y; public uint MouseData, Flags, Time; public UIntPtr Extra;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct INPUT
        {
            public uint Type; public MOUSEINPUT Mouse;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct TRANSFORM
        {
            public float M00, M01, M02, M10, M11, M12, M20, M21, M22;
            public TRANSFORM(float zoom) { M00 = M11 = zoom; M22 = 1; M01 = M02 = M10 = M12 = M20 = M21 = 0; }
        }
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern IntPtr CreateWindowEx(int ex, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")] internal static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] internal static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] internal static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateEllipticRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ew, int eh);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll", SetLastError = true)] internal static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string module);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll", SetLastError = true)] internal static extern uint SendInput(uint count, INPUT[] inputs, int size);
        [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int index);
        [DllImport("Magnification.dll")] internal static extern bool MagInitialize();
        [DllImport("Magnification.dll")] internal static extern bool MagUninitialize();
        [DllImport("Magnification.dll")] internal static extern bool MagSetWindowSource(IntPtr hwnd, RECT rect);
        [DllImport("Magnification.dll")] internal static extern bool MagSetWindowTransform(IntPtr hwnd, ref TRANSFORM matrix);
        [DllImport("Magnification.dll")] internal static extern bool MagSetWindowFilterList(IntPtr hwnd, uint mode, int count, IntPtr[] windows);
        [DllImport("user32.dll")] internal static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, bool erase);
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)] internal static extern bool BitBlt(IntPtr destination, int x, int y, int width, int height, IntPtr source, int sx, int sy, uint operation);
        [DllImport("gdi32.dll")] internal static extern bool GdiFlush();
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("user32.dll")] internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr destDC, ref POINT position, ref SIZE size, IntPtr sourceDC, ref POINT source, uint key, ref BLEND blend, uint flags);
        [DllImport("winmm.dll")] internal static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")] internal static extern uint timeEndPeriod(uint period);
    }

    internal struct RimStyle
    {
        public int Line, Halo, Width, Opacity, Radius, Strength, Neon;
        public RimStyle(int line, int halo, int width, int opacity, int radius, int strength, int neon)
        {
            Line = line; Halo = halo; Width = width; Opacity = opacity;
            Radius = radius; Strength = strength; Neon = neon;
        }
        public static readonly RimStyle[] Presets = {
            new RimStyle(0x2BD1AC, 0x2BD1AC, 2, 82, 20, 9, 0),
            new RimStyle(0x27ECFF, 0x007FFF, 3, 100, 32, 85, 78),
            new RimStyle(0xFF78ED, 0xA132FF, 4, 100, 36, 88, 83),
            new RimStyle(0xFFCE55, 0xFF6800, 3, 95, 26, 70, 48),
            new RimStyle(0xFFFFFF, 0xFFFFFF, 1, 85, 15, 0, 0),
            new RimStyle(0x2BD1AC, 0x2BD1AC, 0, 82, 20, 0, 0)
        };
        public static bool ParseColor(string text, out int rgb)
        {
            rgb = 0;
            text = text.Trim();
            if (text.StartsWith("#")) text = text.Substring(1);
            return text.Length == 6 && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
        }
        public bool Same(RimStyle other)
        {
            return Line == other.Line && Halo == other.Halo && Width == other.Width && Opacity == other.Opacity &&
                Radius == other.Radius && Strength == other.Strength && Neon == other.Neon;
        }
    }

    // The magnifier control only renders pixels; Windows routes input to the
    // unmagnified coordinates underneath it. Map a click made inside the lens
    // back to the source rectangle so the click lands on what the user sees.
    internal static class LensInput
    {
        internal static Rectangle Bounds(Point pointer, int width, int height)
        {
            return new Rectangle(pointer.X - width / 2, pointer.Y - height / 2, width, height);
        }

        internal static bool Contains(int shape, Point pointer, int width, int height, Point point)
        {
            Rectangle bounds = Bounds(pointer, width, height);
            if (point.X < bounds.Left || point.X > bounds.Right ||
                point.Y < bounds.Top || point.Y > bounds.Bottom) return false;
            if (shape > 1) return true;
            double x = (point.X - pointer.X) * 2.0 / width;
            double y = (point.Y - pointer.Y) * 2.0 / height;
            return x * x + y * y <= 1.0;
        }

        internal static Point ToSource(Point pointer, Point point, int width, int height, float zoom, Rectangle desktop)
        {
            float z = Math.Max(1f, zoom);
            int sw = Math.Max(1, (int)Math.Ceiling(width / z));
            int sh = Math.Max(1, (int)Math.Ceiling(height / z));
            int sx = Clamp(pointer.X - sw / 2, desktop.Left, Math.Max(desktop.Left, desktop.Right - sw));
            int sy = Clamp(pointer.Y - sh / 2, desktop.Top, Math.Max(desktop.Top, desktop.Bottom - sh));
            Rectangle lens = Bounds(pointer, width, height);
            int x = (int)Math.Round(sx + (point.X - lens.Left) / z);
            int y = (int)Math.Round(sy + (point.Y - lens.Top) / z);
            return new Point(Clamp(x, desktop.Left, desktop.Right - 1), Clamp(y, desktop.Top, desktop.Bottom - 1));
        }

        internal static bool TryMap(int shape, Point pointer, Point point, int width, int height, float zoom,
            Rectangle desktop, out Point source)
        {
            source = Point.Empty;
            if (!Contains(shape, pointer, width, height, point)) return false;
            source = ToSource(pointer, point, width, height, zoom, desktop);
            return true;
        }

        private static int Clamp(int n, int low, int high) { return Math.Max(low, Math.Min(high, n)); }
    }

    internal sealed class Settings
    {
        public int Mode = 2, Shape = 0, Width = 360, Height = 240, Dim = 63;
        public int Feather = 24, Sharpness = 45;
        public RimStyle Rim = RimStyle.Presets[0];
        public bool Animate = true;
        public float Zoom = 1.35f;
        public uint Modifiers = 2, Key = (uint)Keys.Q;
        public bool HoldToShow, WheelAdjust = true;
        public static readonly string FilePath = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "FollowLens", "FollowLens.ini");
        public static Settings Load(string current, string legacy)
        {
            return Read(File.Exists(current) ? current : legacy);
        }
        public Settings Clone() { return (Settings)MemberwiseClone(); }
        public static int Clamp(int n, int lo, int hi) { return Math.Max(lo, Math.Min(hi, n)); }
        public static Settings Read(string path)
        {
            Settings s = new Settings();
            if (!File.Exists(path)) return s;
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                string[] v = line.Split(new char[] { '=' }, 2);
                if (v.Length != 2) continue;
                int n; float f;
                if (v[0] == "LineColor" && RimStyle.ParseColor(v[1], out n)) s.Rim.Line = n;
                if (v[0] == "GlowColor" && RimStyle.ParseColor(v[1], out n)) s.Rim.Halo = n;
                if (v[0] == "Zoom" && float.TryParse(v[1], NumberStyles.Float, CultureInfo.InvariantCulture, out f) && !float.IsNaN(f) && !float.IsInfinity(f)) s.Zoom = Math.Max(1, Math.Min(5, f));
                if (!int.TryParse(v[1], out n)) continue;
                switch (v[0])
                {
                    case "LineWidth": s.Rim.Width = Clamp(n, 0, 12); break;
                    case "LineOpacity": s.Rim.Opacity = Clamp(n, 0, 100); break;
                    case "GlowRadius": s.Rim.Radius = Clamp(n, 0, 64); break;
                    case "GlowStrength": s.Rim.Strength = Clamp(n, 0, 100); break;
                    case "Neon": s.Rim.Neon = Clamp(n, 0, 100); break;
                    case "Feather": s.Feather = Clamp(n, 0, 64); break;
                    case "Sharpness": s.Sharpness = Clamp(n, 0, 100); break;
                    case "Animate": s.Animate = n != 0; break;
                    case "HoldToShow": s.HoldToShow = n != 0; break;
                    case "Mode": s.Mode = Clamp(n, 0, 2); break;
                    case "Shape": s.Shape = Clamp(n, 0, 3); break;
                    case "Width": s.Width = Clamp(n, 100, 1600); break;
                    case "Height": s.Height = Clamp(n, 100, 1200); break;
                    case "Dim": s.Dim = Clamp(n, 10, 90); break;
                    case "Modifiers": s.Modifiers = (uint)(n & 7); break;
                    case "Key": if (ValidKey((uint)n)) s.Key = (uint)n; break;
                    case "WheelAdjust": s.WheelAdjust = n != 0; break;
                }
            }
            if (s.Modifiers == 0 && (s.Key < (uint)Keys.F1 || s.Key > (uint)Keys.F24)) { s.Modifiers = 2; s.Key = (uint)Keys.Q; }
            return s;
        }
        public static bool ValidKey(uint key) { return key >= 0x20 && key <= 0xFE && key != 0x5B && key != 0x5C; }
        public void Write(string path)
        {
            string data = "# 随鼠聚焦 1.6 设置\r\nMode=" + Mode + "\r\nShape=" + Shape + "\r\nWidth=" + Width + "\r\nHeight=" + Height +
                "\r\nZoom=" + Zoom.ToString("0.00", CultureInfo.InvariantCulture) + "\r\nDim=" + Dim +
                "\r\nFeather=" + Feather + "\r\nSharpness=" + Sharpness + "\r\nAnimate=" + (Animate ? "1" : "0") +
                "\r\nHoldToShow=" + (HoldToShow ? "1" : "0") + "\r\nModifiers=" + Modifiers + "\r\nKey=" + Key + "\r\nWheelAdjust=" + (WheelAdjust ? "1" : "0") + "\r\n";
            data += "LineColor=#" + Rim.Line.ToString("X6") + "\r\nGlowColor=#" + Rim.Halo.ToString("X6") +
                "\r\nLineWidth=" + Rim.Width + "\r\nLineOpacity=" + Rim.Opacity + "\r\nGlowRadius=" + Rim.Radius +
                "\r\nGlowStrength=" + Rim.Strength + "\r\nNeon=" + Rim.Neon + "\r\n";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string temp = path + ".tmp";
            try { File.WriteAllText(temp, data, new UTF8Encoding(true)); File.Copy(temp, path, true); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static string KeyName(uint mods, uint key)
        {
            string name = "";
            if ((mods & 2) != 0) name += "Ctrl + ";
            if ((mods & 1) != 0) name += "Alt + ";
            if ((mods & 4) != 0) name += "Shift + ";
            return name + ((Keys)key).ToString();
        }
    }

    internal sealed class MessageWindow : NativeWindow, IDisposable
    {
        public event Action<int> MessageReceived;
        public event Action<int, bool> WheelReceived;
        public MessageWindow() { CreateHandle(new CreateParams { Caption = "FollowLens.Control.1.6", Parent = IntPtr.Zero, Style = 0 }); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && MessageReceived != null) MessageReceived(m.WParam.ToInt32());
            if (m.Msg == Native.WM_APP_SHOW && MessageReceived != null) MessageReceived(9);
            if (m.Msg == Native.WM_APP_ADJUST && MessageReceived != null) MessageReceived(10);
            if (m.Msg == Native.WM_APP_MOUSE_FAILED && MessageReceived != null) MessageReceived(11);
            if (m.Msg == Native.WM_APP_WHEEL && WheelReceived != null)
                WheelReceived(unchecked((short)m.WParam.ToInt64()), m.LParam != IntPtr.Zero);
            base.WndProc(ref m);
        }
        public void Dispose() { DestroyHandle(); }
    }

    // Windows waits for every low-level hook callback, even for ordinary pointer
    // movement. Pump these notifications independently of painting and capture.
    internal sealed class MouseInput : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr Window;
            public uint Message;
            public IntPtr WParam, LParam;
            public uint Time;
            public Native.POINT Point;
            public uint Private;
        }
        [DllImport("user32.dll")] private static extern uint MsgWaitForMultipleObjectsEx(
            uint count, ref IntPtr handles, uint milliseconds, uint wakeMask, uint flags);
        [DllImport("user32.dll")] private static extern bool PeekMessageW(
            out MSG msg, IntPtr window, uint first, uint last, uint remove);
        private const uint AllInput = 0x04ff, InputAvailable = 4, Remove = 1, Quit = 0x12;
        private const int Wheel = 1;
        private const int LeftBit = 1, RightBit = 2, MiddleBit = 4;
        private readonly IntPtr target;
        private readonly Thread thread;
        private readonly ManualResetEvent shutdown = new ManualResetEvent(false);
        private readonly Native.POINT[] downTargets = new Native.POINT[3];
        private volatile int options;
        private volatile bool stopping;
        private volatile Binding binding;
        private volatile int swallowedButtons;

        private sealed class Binding
        {
            public readonly bool Redirect;
            public readonly int Shape, Width, Height;
            public readonly float Zoom;
            public readonly Rectangle Desktop;
            public Binding(Settings s, bool active)
            {
                Redirect = active && s.Mode != 0;
                Shape = s.Shape;
                Size lens = LensEngine.LensSize(s);
                Width = lens.Width; Height = lens.Height;
                Zoom = s.Zoom;
                Desktop = SystemInformation.VirtualScreen;
            }
        }

        public MouseInput(IntPtr target, Settings settings)
        {
            this.target = target;
            Configure(settings, false);
            thread = new Thread(Pump) { IsBackground = true, Name = "FollowLens.Mouse" };
            thread.Start();
        }
        public void Configure(Settings s, bool active)
        {
            // Publish the entire binding in one write. The callback never touches UI objects.
            options = active && s.WheelAdjust ? Wheel : 0;
            if (!active) swallowedButtons = 0;
            binding = new Binding(s, active);
        }
        private void Pump()
        {
            Native.HookProc callback = MouseEvent;
            IntPtr hook = IntPtr.Zero;
            try
            {
                IntPtr signal = shutdown.SafeWaitHandle.DangerousGetHandle();
                hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, callback, Native.GetModuleHandle(null), 0);
                if (hook == IntPtr.Zero) return;
                while (!stopping && MsgWaitForMultipleObjectsEx(1, ref signal, UInt32.MaxValue, AllInput, InputAvailable) == 1)
                {
                    // PeekMessage delivers sent hook callbacks. This thread owns no windows.
                    MSG msg;
                    while (!stopping && PeekMessageW(out msg, IntPtr.Zero, 0, 0, Remove))
                        if (msg.Message == Quit) return;
                }
            }
            finally
            {
                if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
                GC.KeepAlive(callback);
                if (!stopping) Native.PostMessage(target, Native.WM_APP_MOUSE_FAILED, IntPtr.Zero, IntPtr.Zero);
            }
        }
        private unsafe IntPtr MouseEvent(int code, IntPtr w, IntPtr l)
        {
            if (code == 0 && !stopping)
            {
                int message = w.ToInt32();
                Native.MOUSE* data = (Native.MOUSE*)l;
                // Events produced by the redirect below must reach the real target.
                if ((data->Flags & (Native.LLMHF_INJECTED | Native.LLMHF_LOWER_IL_INJECTED)) == 0)
                {
                    if (message == Native.WM_MOUSEWHEEL && (options & Wheel) != 0 &&
                        (Native.GetAsyncKeyState((int)Keys.ControlKey) & 0x8000) != 0)
                    {
                        int delta = unchecked((short)(data->MouseData >> 16));
                        bool zoom = (Native.GetAsyncKeyState((int)Keys.ShiftKey) & 0x8000) != 0;
                        if (Native.PostMessage(target, Native.WM_APP_WHEEL, new IntPtr(delta), new IntPtr(zoom ? 1 : 0)))
                            return new IntPtr(1);
                    }
                    else
                    {
                        Binding current = binding;
                        int bit = ButtonBit(message);
                        if (current != null && current.Redirect && bit != 0)
                        {
                            Point pointer = new Point(data->Point.X, data->Point.Y);
                            int index = bit == LeftBit ? 0 : bit == RightBit ? 1 : 2;
                            Point source;
                            if (IsButtonDown(message))
                            {
                                if (LensInput.TryMap(current.Shape, pointer, pointer, current.Width, current.Height,
                                        current.Zoom, current.Desktop, out source) &&
                                    Inject(message, source, pointer, data->MouseData))
                                {
                                    downTargets[index] = new Native.POINT { X = source.X, Y = source.Y };
                                    swallowedButtons |= bit;
                                    return new IntPtr(1);
                                }
                            }
                            else if ((swallowedButtons & bit) != 0)
                            {
                                Native.POINT targetPoint = downTargets[index];
                                Point release = new Point(targetPoint.X, targetPoint.Y);
                                swallowedButtons &= ~bit;
                                if (Inject(message, release, pointer, data->MouseData)) return new IntPtr(1);
                            }
                        }
                    }
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        private static int ButtonBit(int message)
        {
            if (message == Native.WM_LBUTTONDOWN || message == Native.WM_LBUTTONUP) return LeftBit;
            if (message == Native.WM_RBUTTONDOWN || message == Native.WM_RBUTTONUP) return RightBit;
            if (message == Native.WM_MBUTTONDOWN || message == Native.WM_MBUTTONUP) return MiddleBit;
            return 0;
        }

        private static bool IsButtonDown(int message)
        {
            return message == Native.WM_LBUTTONDOWN || message == Native.WM_RBUTTONDOWN || message == Native.WM_MBUTTONDOWN;
        }

        private static Native.INPUT MoveInput(Point point)
        {
            int left = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
            int top = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
            int width = Math.Max(1, Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN) - 1);
            int height = Math.Max(1, Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN) - 1);
            return new Native.INPUT
            {
                Type = 0,
                Mouse = new Native.MOUSEINPUT
                {
                    X = (int)Math.Round((point.X - left) * 65535.0 / width),
                    Y = (int)Math.Round((point.Y - top) * 65535.0 / height),
                    Flags = Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK
                }
            };
        }

        private static bool Inject(int message, Point target, Point restore, uint mouseData)
        {
            uint flags;
            switch (message)
            {
                case Native.WM_LBUTTONDOWN: flags = Native.MOUSEEVENTF_LEFTDOWN; break;
                case Native.WM_LBUTTONUP: flags = Native.MOUSEEVENTF_LEFTUP; break;
                case Native.WM_RBUTTONDOWN: flags = Native.MOUSEEVENTF_RIGHTDOWN; break;
                case Native.WM_RBUTTONUP: flags = Native.MOUSEEVENTF_RIGHTUP; break;
                case Native.WM_MBUTTONDOWN: flags = Native.MOUSEEVENTF_MIDDLEDOWN; break;
                case Native.WM_MBUTTONUP: flags = Native.MOUSEEVENTF_MIDDLEUP; break;
                default: return false;
            }
            Native.INPUT[] inputs = new Native.INPUT[] {
                MoveInput(target),
                new Native.INPUT { Type = 0, Mouse = new Native.MOUSEINPUT { Flags = flags, MouseData = mouseData } },
                MoveInput(restore)
            };
            return Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.INPUT))) == inputs.Length;
        }
        public void Dispose()
        {
            if (stopping) return;
            stopping = true;
            shutdown.Set();
            thread.Join();
            shutdown.Dispose();
        }
    }

    internal class Overlay : Form
    {
        public Overlay()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        public new void Hide() { if (IsHandleCreated) Native.ShowWindow(Handle, 0); base.Hide(); }
        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED; return p; }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; }
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }
            base.WndProc(ref m);
        }
    }

    internal sealed class AppContext : ApplicationContext
    {
        internal const string ShowSignalName = "Local\\FollowLens.ShowSettings.1.6";
        private readonly MessageWindow window = new MessageWindow();
        private readonly EventWaitHandle showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        private readonly System.Windows.Forms.Timer showSignalTimer = new System.Windows.Forms.Timer();
        private readonly LensEngine engine = new LensEngine();
        private readonly NotifyIcon tray;
        private Settings settings;
        private SettingsForm form;
        private readonly MouseInput mouse;
        private readonly System.Windows.Forms.Timer holdTimer = new System.Windows.Forms.Timer();
        private static readonly Func<uint, bool> KeyDown = KeyIsDown;
        private bool hotkeyReady, closing, pendingWheel;
        private int sizeDelta, zoomDelta;
        private ToolStripMenuItem toggleItem;
        private readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer();
        public AppContext(bool startHidden)
        {
            try { settings = Settings.Load(Settings.FilePath, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FollowLens.ini")); }
            catch { settings = new Settings(); }
            tray = new NotifyIcon();
            try { tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { tray.Icon = SystemIcons.Application; }
            tray.Text = "随鼠聚焦 · 已关闭";
            ContextMenuStrip menu = new ContextMenuStrip();
            toggleItem = new ToolStripMenuItem("开启效果", null, delegate { Toggle(); }); menu.Items.Add(toggleItem);
            menu.Items.Add("设置…", null, delegate { ShowSettings(); });
            menu.Items.Add("开源许可 (GPL v3)…", null, delegate { LicenseInfo.Show(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { ExitThread(); });
            tray.ContextMenuStrip = menu; tray.DoubleClick += delegate { ShowSettings(); }; tray.Visible = true;
            engine.Notice += Warn;
            engine.Stopped += delegate { holdTimer.Stop(); Native.UnregisterHotKey(window.Handle, 2); UpdateStatus(); };
            engine.Error += delegate(string message) { holdTimer.Stop(); Native.UnregisterHotKey(window.Handle, 2); UpdateStatus(); MessageBox.Show(message, "随鼠聚焦", MessageBoxButtons.OK, MessageBoxIcon.Warning); };
            window.MessageReceived += delegate(int id)
            {
                if (closing) return;
                if (id == 1) HotkeyPressed();
                else if (id == 2) Stop();
                else if (id == 9) ShowSettings();
                else if (id == 10) AdjustWheel();
                else if (id == 11) Warn("未能启用 Ctrl + 滚轮快捷调整。键盘快捷键与托盘开关仍可使用。");
            };
            window.WheelReceived += QueueWheel;
            holdTimer.Interval = 10;
            holdTimer.Tick += delegate
            {
                if (!ShortcutIsDown(settings)) Stop();
            };
            showSignalTimer.Interval = 250;
            showSignalTimer.Tick += delegate
            {
                if (!closing && showSignal.WaitOne(0)) ShowSettings();
            };
            showSignalTimer.Start();
            hotkeyReady = Register(settings);
            saveTimer.Interval = 700; saveTimer.Tick += delegate { saveTimer.Stop(); try { settings.Write(Settings.FilePath); } catch { } };
            if (!startHidden) ShowSettings();
            if (!hotkeyReady) Warn("键盘快捷键已被其他程序占用。请在设置里更换，托盘开关仍可使用。");
            mouse = new MouseInput(window.Handle, settings);
        }
        private void Warn(string text) { tray.BalloonTipTitle = "随鼠聚焦"; tray.BalloonTipText = text; tray.ShowBalloonTip(5000); }
        private bool Register(Settings s) { return Native.RegisterHotKey(window.Handle, 1, s.Modifiers | 0x4000, s.Key); }
        public Settings Current { get { return settings.Clone(); } }
        public bool Active { get { return engine.Active; } }
        public string ShortcutStatus { get { return hotkeyReady ? "键盘快捷键已就绪" : "快捷键冲突，请换一个组合"; } }
        public bool Apply(Settings s)
        {
            if (!hotkeyReady || s.Key != settings.Key || s.Modifiers != settings.Modifiers)
            {
                if (hotkeyReady) Native.UnregisterHotKey(window.Handle, 1);
                if (!Register(s))
                {
                    hotkeyReady = Register(settings);
                    MessageBox.Show("这个键盘快捷键已被占用或无法注册，请换一个组合。原设置已保留。", "快捷键无法使用", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false;
                }
                hotkeyReady = true;
            }
            settings = s.Clone();
            try { settings.Write(Settings.FilePath); }
            catch (Exception ex) { MessageBox.Show("设置已应用，但无法写入当前用户的设置目录。\r\n" + ex.Message, "无法保存设置", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            engine.Reconfigure(settings); UpdateStatus(); return true;
        }
        public void Toggle()
        {
            if (closing || (form != null && form.EditingStyle)) return;
            if (engine.Active)
            {
                if (engine.FadingOut) { engine.FadeIn(); Native.RegisterHotKey(window.Handle, 2, 0x4000, (uint)Keys.Escape); UpdateStatus(); }
                else Stop();
                return;
            }
            // A shortcut toggle must leave an already-open settings window visible.
            // The explicit "保存并开启" button owns the separate hide behavior.
            if (form != null && form.Visible && !form.ApplyPending()) return;
            if (engine.Start(settings)) Native.RegisterHotKey(window.Handle, 2, 0x4000, (uint)Keys.Escape);
            UpdateStatus();
        }
        private void HotkeyPressed()
        {
            if (settings.HoldToShow) ShowWhileHeld();
            else Toggle();
        }
        private static bool KeyIsDown(uint key) { return (Native.GetAsyncKeyState((int)key) & 0x8000) != 0; }
        private static bool ShortcutIsDown(Settings value)
        {
            return ShortcutKeysAreDown(value, KeyDown);
        }
        internal static bool ShortcutKeysAreDown(Settings value, Func<uint, bool> isDown)
        {
            if (!isDown(value.Key)) return false;
            return ((value.Modifiers & 2) == 0 || isDown((uint)Keys.ControlKey)) &&
                ((value.Modifiers & 1) == 0 || isDown((uint)Keys.Menu)) &&
                ((value.Modifiers & 4) == 0 || isDown((uint)Keys.ShiftKey));
        }
        private void ShowWhileHeld()
        {
            if (closing || (form != null && form.EditingStyle) || !ShortcutIsDown(settings)) return;
            if (form != null && form.Visible && !form.ApplyPending()) return;
            if (!engine.Active)
            {
                if (!engine.Start(settings)) return;
                Native.RegisterHotKey(window.Handle, 2, 0x4000, (uint)Keys.Escape);
            }
            else if (engine.FadingOut) engine.FadeIn();
            holdTimer.Start();
            UpdateStatus();
        }
        private void Stop() { holdTimer.Stop(); engine.FadeOut(); Native.UnregisterHotKey(window.Handle, 2); UpdateStatus(); }
        private void UpdateStatus()
        {
            if (closing) return;
            if (mouse != null) mouse.Configure(settings, engine.Active && !engine.FadingOut);
            if (!engine.Active || engine.FadingOut || !settings.WheelAdjust) sizeDelta = zoomDelta = 0;
            tray.Text = engine.Active ? (engine.FadingOut ? "随鼠聚焦 · 正在关闭" : "随鼠聚焦 · 已开启 · Esc 关闭") : "随鼠聚焦 · 已关闭";
            toggleItem.Text = engine.Active ? "关闭效果" : "开启效果";
            if (form != null && !form.IsDisposed) form.RefreshStatus();
        }
        public void ShowSettings()
        {
            if (form != null && form.EditingStyle) return;
            holdTimer.Stop(); engine.Stop(); Native.UnregisterHotKey(window.Handle, 2); UpdateStatus();
            if (form == null || form.IsDisposed) form = new SettingsForm(this);
            form.LoadCurrent(); form.Show(); form.WindowState = FormWindowState.Normal; form.Activate();
        }
        private void QueueWheel(int delta, bool zoom)
        {
            if (closing || !engine.Active || engine.FadingOut || !settings.WheelAdjust) return;
            // Only the UI thread batches wheel events. Keep partial detents separate.
            if (zoom) zoomDelta += delta; else sizeDelta += delta;
            if (pendingWheel || (sizeDelta / 120 == 0 && zoomDelta / 120 == 0)) return;
            pendingWheel = Native.PostMessage(window.Handle, Native.WM_APP_ADJUST, IntPtr.Zero, IntPtr.Zero);
            if (!pendingWheel) AdjustWheel();
        }
        private void AdjustWheel()
        {
            pendingWheel = false;
            int resize = sizeDelta / 120, zoom = zoomDelta / 120;
            sizeDelta %= 120; zoomDelta %= 120;
            if (!engine.Active || engine.FadingOut || !settings.WheelAdjust || (resize == 0 && zoom == 0)) return;
            settings.Zoom = Math.Max(1, Math.Min(5, settings.Zoom + zoom * .25f));
            settings.Width = Settings.Clamp(settings.Width + resize * 20, 100, 1600);
            settings.Height = Settings.Clamp(settings.Height + resize * 20, 100, 1200);
            if (form != null && form.Visible) form.UpdateWheelValues(settings, resize != 0, zoom != 0);
            engine.Reconfigure(settings); UpdateStatus(); saveTimer.Stop(); saveTimer.Start();
        }
        protected override void ExitThreadCore()
        {
            Cleanup(); base.ExitThreadCore();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) Cleanup(); base.Dispose(disposing);
        }
        private void Cleanup()
        {
            if (closing) return; closing = true;
            if (mouse != null) mouse.Dispose();
            saveTimer.Stop(); saveTimer.Dispose();
            holdTimer.Stop(); holdTimer.Dispose();
            showSignalTimer.Stop(); showSignalTimer.Dispose();
            showSignal.Dispose();
            try { settings.Write(Settings.FilePath); } catch { }
            Native.UnregisterHotKey(window.Handle, 1); Native.UnregisterHotKey(window.Handle, 2);
            engine.Dispose(); tray.Visible = false; tray.Dispose();
            if (form != null) form.Dispose(); window.Dispose();
        }
    }

    internal static class LicenseInfo
    {
        internal static string Read()
        {
            using (Stream stream = typeof(LicenseInfo).Assembly.GetManifestResourceStream("GPL.gz"))
            using (var zip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress))
            using (var reader = new StreamReader(zip)) return reader.ReadToEnd();
        }
        public static void Show()
        {
            using (var window = new Form { Text = "随鼠聚焦 1.6 · GNU GPL v3", StartPosition = FormStartPosition.CenterScreen,
                Width = 740, Height = 560 })
            using (var font = new Font(FontFamily.GenericMonospace, 10))
            {
                window.Controls.Add(new TextBox { Dock = DockStyle.Fill, Font = font, Multiline = true, ReadOnly = true,
                    ScrollBars = ScrollBars.Both, WordWrap = false, BackColor = Color.White, MaxLength = 0,
                    Text = "FollowLens 1.6  |  Copyright (C) 2026 FollowLens contributors\r\n" +
                        "GPL-3.0-only  |  This program comes with ABSOLUTELY NO WARRANTY.\r\n\r\n" +
                        Read().Replace("\r\n", "\n").Replace("\n", "\r\n") });
                window.ShowDialog();
            }
        }
    }

    internal static class Program
    {
        [STAThread] private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--self-test") return Checks.Run(args);
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { Native.SetProcessDPIAware(); }
            IntPtr legacy = Native.FindWindow(null, "FollowLens.Control.1.0");
            if (legacy == IntPtr.Zero) legacy = Native.FindWindow(null, "FollowLens.Control.1.2");
            bool trayOnly = Array.IndexOf(args, "--tray") >= 0;
            if (legacy == IntPtr.Zero) legacy = Native.FindWindow(null, "FollowLens.Control.1.3");
            if (legacy == IntPtr.Zero) legacy = Native.FindWindow(null, "FollowLens.Control.1.4");
            if (legacy == IntPtr.Zero) legacy = Native.FindWindow(null, "FollowLens.Control.1.5");
            if (legacy != IntPtr.Zero && trayOnly) return 2;
            if (legacy != IntPtr.Zero)
            {
                MessageBox.Show("检测到仍在运行的旧版随鼠聚焦。请先从旧版托盘菜单选择“退出”，再启动新版，避免多个版本同时运行。", "请先退出旧版", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 2;
            }
            bool first;
            using (Mutex mutex = new Mutex(true, "Local\\FollowLens.Portable.1.6", out first))
            {
                if (!first)
                {
                    if (!trayOnly)
                    {
                        try
                        {
                            using (EventWaitHandle signal = EventWaitHandle.OpenExisting(AppContext.ShowSignalName))
                                signal.Set();
                        }
                        catch (WaitHandleCannotBeOpenedException) { }
                    }
                    return 0;
                }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    MessageBox.Show("遇到异常，程序将退出以移除屏幕效果。\r\n" + e.Exception.Message, "随鼠聚焦", MessageBoxButtons.OK, MessageBoxIcon.Error); Application.ExitThread();
                };
                try { using (AppContext context = new AppContext(trayOnly)) Application.Run(context); }
                catch (Exception e) { MessageBox.Show(e.Message, "随鼠聚焦启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
            }
            return 0;
        }
    }
}
