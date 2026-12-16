// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FollowLens
{
    internal sealed class LensEngine : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] private struct LayeredInfo
        {
            public uint Size;
            public IntPtr DestinationDc, DestinationPoint, WindowSize, SourceDc, SourcePoint;
            public IntPtr ColorKey, Blend;
            public uint Flags;
            public IntPtr Dirty;
        }
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindowIndirect(IntPtr window, ref LayeredInfo info);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
        [DllImport("user32.dll")] private static extern bool GetWindowDisplayAffinity(IntPtr window, out uint affinity);
        [DllImport("user32.dll", EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr window, int index, int value);

        private bool ExcludeOverlay()
        {
            IntPtr h = mask.Handle;
            uint mode;
            if (GetWindowDisplayAffinity(h, out mode) && mode == 0x11) return true;
            if (SetWindowDisplayAffinity(h, 0x11)) return true;
            // Some Windows builds only accept display affinity before the
            // layered bitmap is attached. Never change styles on a visible mask.
            if (maskShown) return false;
            int style = GetWindowLong(h, -20);
            if ((style & Native.WS_EX_LAYERED) == 0) return false;
            SetWindowLong(h, -20, style & ~Native.WS_EX_LAYERED);
            try { SetWindowDisplayAffinity(h, 0x11); }
            finally { SetWindowLong(h, -20, style); }
            return GetWindowDisplayAffinity(h, out mode) && mode == 0x11;
        }

        private readonly Overlay host = new Overlay();
        private readonly Overlay mask = new Overlay();
        private readonly System.Threading.Timer timer;
        private int queued;
        private readonly CapturePool capturePool = new CapturePool();
        private DibSurface frame;
        private IntPtr mag;
        private bool magInitialized, nativeMode, disposed, frameVisible, hostShown, maskShown;
        private bool timing;
        private Settings settings;
        private Rectangle desktop;
        private Point last = new Point(int.MinValue, int.MinValue);
        private Rectangle lastFootprint = Rectangle.Empty;
        private float opacity = 1, fadeFrom, fadeTo;
        private long fadeStarted;
        private const int FadeMilliseconds = 150;

        public bool Active { get; private set; }
        public bool FadingOut { get { return Active && fadeTo == 0 && opacity > 0; } }
        public event Action<string> Error;
        public event Action<string> Notice;
        public event Action Stopped;
        internal long Frames { get; private set; }
        internal double RenderMilliseconds { get; private set; }

        public LensEngine()
        {
            IntPtr unused = mask.Handle; unused = host.Handle;
            // WM_TIMER is throttled and low priority. Queue at most one update,
            // reading the live pointer when the UI can actually draw.
            MethodInvoker tick = delegate
            {
                try
                {
                    if (!Active || disposed) return;
                    bool animation = AdvanceFade();
                    Update(false, animation);
                    if (fadeTo == 0 && opacity <= 0.001f) Stop();
                }
                catch (Exception ex)
                {
                    Stop();
                    if (Error != null) Error("屏幕效果已停止。" + ex.Message);
                }
                finally { System.Threading.Interlocked.Exchange(ref queued, 0); }
            };
            timer = new System.Threading.Timer(delegate
            {
                if (System.Threading.Interlocked.Exchange(ref queued, 1) != 0) return;
                try { mask.BeginInvoke(tick); }
                catch (InvalidOperationException) { System.Threading.Interlocked.Exchange(ref queued, 0); }
            }, null, -1, -1);
        }

        private void Say(string text) { if (Notice != null) Notice(text); }

        internal static Size LensSize(Settings value)
        {
            return new Size(value.Width, value.Shape == 0 ? value.Width : value.Height);
        }

        private static IntPtr ShapeRegion(int shape, int x, int y, int w, int h)
        {
            if (shape < 2) return Native.CreateEllipticRgn(x, y, x + w, y + h);
            if (shape == 2)
            {
                int d = Math.Min(64, Math.Min(w, h));
                return Native.CreateRoundRectRgn(x, y, x + w + 1, y + h + 1, d, d);
            }
            return Native.CreateRectRgn(x, y, x + w, y + h);
        }

        private bool EnsureMagnifier()
        {
            if (mag != IntPtr.Zero) return true;
            try
            {
                if (!magInitialized) magInitialized = Native.MagInitialize();
                if (!magInitialized) throw new InvalidOperationException("Windows 放大组件初始化失败。");
                mag = Native.CreateWindowEx(0, "Magnifier", "FollowLens.Magnifier", 0x50000000, 0, 0, 100, 100,
                    host.Handle, IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
                if (mag == IntPtr.Zero) throw new InvalidOperationException("Windows 放大窗口创建失败。");
                IntPtr[] excluded = new IntPtr[] { host.Handle, mask.Handle };
                if (!Native.MagSetWindowFilterList(mag, 0, excluded.Length, excluded)) throw new InvalidOperationException("无法排除程序自身窗口，避免画面递归放大。");
                return true;
            }
            catch
            {
                if (mag != IntPtr.Zero) { Native.DestroyWindow(mag); mag = IntPtr.Zero; }
                return false;
            }
        }

        private void ConfigureSurface()
        {
            Rectangle currentDesktop = SystemInformation.VirtualScreen;
            if (frame == null || currentDesktop != desktop)
            {
                if (frame != null) frame.Dispose();
                desktop = currentDesktop;
                frame = new DibSurface(desktop.Width, desktop.Height);
            }
            frameVisible = false;
            last = new Point(int.MinValue, int.MinValue);
            lastFootprint = Rectangle.Empty;
        }

        private bool PrepareRenderer()
        {
            // Use Windows' compositor-backed magnifier for every zoom mode.
            // This avoids sampling lag and keeps the lens visible to screen
            // recorders without asking users to find a compatibility switch.
            nativeMode = settings.Mode != 0;
            SetWindowDisplayAffinity(mask.Handle, 0);
            if (nativeMode && !EnsureMagnifier())
                throw new InvalidOperationException("Windows 放大组件无法启动。远程桌面或受保护画面可能限制放大，请切换到“聚焦遮罩”模式。");
            ConfigureSurface();

            if (nativeMode)
            {
                Size size = LensSize(settings);
                IntPtr region = ShapeRegion(settings.Shape, 0, 0, size.Width, size.Height);
                if (Native.SetWindowRgn(host.Handle, region, true) == 0) { Native.DeleteObject(region); throw new InvalidOperationException("无法设置放大区域形状。"); }
                Native.SetWindowPos(mag, IntPtr.Zero, 0, 0, size.Width, size.Height, 0x54);
                Native.TRANSFORM transform = new Native.TRANSFORM(settings.Zoom);
                if (!Native.MagSetWindowTransform(mag, ref transform)) throw new InvalidOperationException("设置放大倍率失败。");
            }
            else
            {
                Native.SetWindowRgn(host.Handle, IntPtr.Zero, false);
                host.Hide(); hostShown = false;
            }
            ConfigureCapturePool();
            return true;
        }

        private void ConfigureCapturePool()
        {
            if (settings.Mode == 0 || nativeMode) { capturePool.Stop(); return; }
            Size lens = LensSize(settings);
            int pad = settings.Feather + 8;
            int width = (int)Math.Ceiling((lens.Width + pad * 2) / settings.Zoom) + 4;
            int height = (int)Math.Ceiling((lens.Height + pad * 2) / settings.Zoom) + 4;
            int margin = Math.Max(128, Math.Min(224, lens.Width / 3));
            capturePool.Configure(desktop, width + margin * 2, height + margin * 2);
        }

        public bool Start(Settings value)
        {
            if (disposed) return false;
            if (Active)
            {
                if (FadingOut) { FadeIn(); return true; }
                Stop();
            }
            settings = value.Clone();
            try
            {
                PrepareRenderer();
                Active = true;
                timing = Native.timeBeginPeriod(1) == 0;
                opacity = settings.Animate ? 0 : 1;
                fadeTo = 1;
                if (settings.Animate) SetFade(1); else fadeFrom = 1;
                if (settings.Mode != 0 && !nativeMode) capturePool.Start();
                Update(true);
                timer.Change(0, 8);
                return true;
            }
            catch (Exception ex)
            {
                Stop();
                if (Error != null) Error("屏幕效果启动失败。" + ex.Message);
                return false;
            }
        }

        public void FadeOut()
        {
            if (!Active) return;
            if (!settings.Animate) { Stop(); return; }
            SetFade(0);
        }

        public void FadeIn()
        {
            if (!Active) { Start(settings ?? new Settings()); return; }
            if (!settings.Animate) { opacity = 1; SetFade(1); Update(true); return; }
            SetFade(1);
        }

        private void SetFade(float target)
        {
            fadeFrom = opacity;
            fadeTo = target;
            fadeStarted = Stopwatch.GetTimestamp();
        }

        private bool AdvanceFade()
        {
            if (!settings.Animate || opacity == fadeTo) return false;
            double elapsed = (Stopwatch.GetTimestamp() - fadeStarted) * 1000.0 / Stopwatch.Frequency;
            double t = Math.Min(1, elapsed / FadeMilliseconds);
            t = t * t * (3 - 2 * t);
            opacity = (float)(fadeFrom + (fadeTo - fadeFrom) * t);
            if (elapsed >= FadeMilliseconds) opacity = fadeTo;
            return true;
        }

        public void Stop()
        {
            if (disposed && !Active) return;
            bool wasActive = Active;
            timer.Change(-1, -1); capturePool.Stop(); Active = false; opacity = 0; fadeTo = 0;
            if (timing) { Native.timeEndPeriod(1); timing = false; }
            if (host.IsHandleCreated) { Native.SetLayeredWindowAttributes(host.Handle, 0, 255, 2); host.Hide(); }
            if (mask.IsHandleCreated) mask.Hide();
            hostShown = maskShown = false;
            frameVisible = false;
            last = new Point(int.MinValue, int.MinValue);
            if (wasActive && Stopped != null) Stopped();
        }

        public void Reconfigure(Settings value)
        {
            if (!Active) return;
            settings = value.Clone();
            try
            {
                PrepareRenderer();
                opacity = 1;
                SetFade(1);
                if (settings.Mode != 0 && !nativeMode) capturePool.Start();
                Update(true);
            }
            catch (Exception ex)
            {
                Stop();
                if (Error != null) Error("设置已应用，但屏幕效果无法继续。" + ex.Message);
            }
        }

        private unsafe void Update(bool force, bool opacityChanged = false)
        {
            if (!Active || frame == null) return;
            Rectangle currentDesktop = SystemInformation.VirtualScreen;
            bool restartCapture = currentDesktop != desktop;
            if (restartCapture)
            {
                ConfigureSurface(); ConfigureCapturePool(); force = true;
                if (settings.Mode != 0 && !nativeMode) capturePool.Start();
            }
            Native.POINT nativePoint;
            if (!Native.GetCursorPos(out nativePoint)) return;
            Point pointer = new Point(nativePoint.X, nativePoint.Y);
            bool moved = pointer != last;
            bool customCapture = settings.Mode != 0 && !nativeMode;
            bool newCaptureFrame = customCapture && capturePool.HasUpdate;
            if (!force && !moved && !newCaptureFrame)
            {
                if (opacityChanged)
                {
                    if (nativeMode && hostShown)
                        Native.SetLayeredWindowAttributes(host.Handle, 0, (byte)Math.Round(opacity * 255), 2);
                    Upload(new Native.POINT { X = desktop.X, Y = desktop.Y },
                        new Rectangle(0, 0, desktop.Width, desktop.Height), true);
                }
                return;
            }

            long start = Stopwatch.GetTimestamp();
            Rectangle footprint = Raster.Footprint(settings, pointer);
            Rectangle dirtyScreen = force || !frameVisible ? desktop : Raster.DirtyUnion(lastFootprint, footprint, desktop);
            if (dirtyScreen.IsEmpty) dirtyScreen = desktop;
            Rectangle oldPatch = Rectangle.Intersect(lastFootprint, desktop);
            Rectangle newPatch = Rectangle.Intersect(footprint, desktop);
            long patchArea = (long)oldPatch.Width * oldPatch.Height + (long)newPatch.Width * newPatch.Height;
            bool splitPatches = !force && frameVisible && moved &&
                (long)dirtyScreen.Width * dirtyScreen.Height > patchArea * 3 / 2;

            if (nativeMode && settings.Mode != 0)
            {
                if (moved || force)
                {
                    Size lens = LensSize(settings);
                    int sw = Math.Max(1, (int)Math.Ceiling(lens.Width / settings.Zoom));
                    int sh = Math.Max(1, (int)Math.Ceiling(lens.Height / settings.Zoom));
                    int sx = Clamp(pointer.X - sw / 2, desktop.Left, Math.Max(desktop.Left, desktop.Right - sw));
                    int sy = Clamp(pointer.Y - sh / 2, desktop.Top, Math.Max(desktop.Top, desktop.Bottom - sh));
                    if (!Native.MagSetWindowSource(mag, new Native.RECT(sx, sy, sw, sh))) throw new InvalidOperationException("Windows 无法读取放大区域。");
                    if (!hostShown || opacityChanged)
                        Native.SetLayeredWindowAttributes(host.Handle, 0, (byte)Math.Round(opacity * 255), 2);
                    // Moving does not require reordering both windows each frame.
                    Native.SetWindowPos(host.Handle, Native.HWND_TOPMOST, pointer.X - lens.Width / 2, pointer.Y - lens.Height / 2,
                        lens.Width, lens.Height, !hostShown ? 0x50u : force ? 0x14u : 0x15u);
                    if (!hostShown && maskShown)
                        Native.SetWindowPos(mask.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13);
                }
                else if (opacityChanged && hostShown)
                    Native.SetLayeredWindowAttributes(host.Handle, 0, (byte)Math.Round(opacity * 255), 2);
                if (!hostShown) { Native.ShowWindow(host.Handle, 4); hostShown = true; }
            }
            else if (hostShown) { host.Hide(); hostShown = false; }

            if (nativeMode)
            {
                Native.POINT p = new Native.POINT { X = desktop.X, Y = desktop.Y };
                if (splitPatches)
                {
                    RenderPatch(pointer, null, oldPatch);
                    RenderPatch(pointer, null, newPatch);
                    if (opacityChanged) Upload(p, new Rectangle(0, 0, desktop.Width, desktop.Height), true);
                    else Upload(p, ToLocal(dirtyScreen), false);
                }
                else
                {
                    RenderPatch(pointer, null, dirtyScreen);
                    Upload(p, ToLocal(dirtyScreen), force || !frameVisible || opacityChanged);
                }
            }
            else
            {
                ScreenCapture image = null;
                int sampleWidth = 0, sampleHeight = 0;
                if (customCapture)
                {
                    Size lens = LensSize(settings);
                    int pad = settings.Feather + 8;
                    sampleWidth = (int)Math.Ceiling((lens.Width + pad * 2) / settings.Zoom) + 4;
                    sampleHeight = (int)Math.Ceiling((lens.Height + pad * 2) / settings.Zoom) + 4;
                    image = capturePool.GetFrame(pointer, new Size(sampleWidth, sampleHeight));
                    if (image == null) return;
                }
                Native.POINT p = new Native.POINT { X = desktop.X, Y = desktop.Y };
                if (splitPatches)
                {
                    RenderPatch(pointer, image, oldPatch);
                    RenderPatch(pointer, image, newPatch);
                    if (opacityChanged) Upload(p, new Rectangle(0, 0, desktop.Width, desktop.Height), true);
                    else Upload(p, ToLocal(dirtyScreen), false);
                }
                else
                {
                    RenderPatch(pointer, image, dirtyScreen);
                    Upload(p, ToLocal(dirtyScreen), force || !frameVisible || opacityChanged);
                }
            }

            last = pointer; lastFootprint = footprint; frameVisible = true; Frames++;
            RenderMilliseconds += (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        }

        private unsafe void RenderPatch(Point pointer, ScreenCapture image, Rectangle dirty)
        {
            Raster.Render(frame.Pixels, frame.Width, desktop, dirty, settings, pointer, 1, image, nativeMode);
        }

        private Rectangle ToLocal(Rectangle rect)
        {
            return new Rectangle(rect.Left - desktop.Left, rect.Top - desktop.Top, rect.Width, rect.Height);
        }

        private void Upload(Native.POINT position, Rectangle dirty, bool full)
        {
            Native.SIZE size = new Native.SIZE { Width = desktop.Width, Height = desktop.Height };
            Native.POINT source = new Native.POINT();
            Native.BLEND blend = new Native.BLEND { Alpha = (byte)Math.Round(opacity * 255), Format = 1 };
            bool success;
            if (full)
                success = Native.UpdateLayeredWindow(mask.Handle, IntPtr.Zero, ref position, ref size, frame.Dc, ref source, 0, ref blend, 2);
            else
            {
                Native.RECT update = new Native.RECT(dirty.Left, dirty.Top, dirty.Width, dirty.Height);
                unsafe
                {
                    LayeredInfo info = new LayeredInfo
                    {
                        Size = (uint)Marshal.SizeOf(typeof(LayeredInfo)),
                        DestinationPoint = (IntPtr)(&position), WindowSize = (IntPtr)(&size), SourceDc = frame.Dc,
                        SourcePoint = (IntPtr)(&source), Blend = (IntPtr)(&blend), Flags = 2, Dirty = (IntPtr)(&update)
                    };
                    success = UpdateLayeredWindowIndirect(mask.Handle, ref info);
                }
                if (!success) success = Native.UpdateLayeredWindow(mask.Handle, IntPtr.Zero, ref position, ref size, frame.Dc, ref source, 0, ref blend, 2);
            }
            if (!success) throw new InvalidOperationException("Windows 透明画面更新失败。");
            if (!maskShown)
            {
                if (!Native.SetWindowPos(mask.Handle, Native.HWND_TOPMOST, position.X, position.Y, size.Width, size.Height, 0x50))
                    throw new InvalidOperationException("无法显示聚焦画面。");
                maskShown = true;
                if (nativeMode && settings.Mode != 0 &&
                    !Native.SetWindowPos(host.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13))
                    throw new InvalidOperationException("无法显示放大画面。");
            }
        }

        private static int Clamp(int n, int low, int high) { return Math.Max(low, Math.Min(high, n)); }

        internal bool TestSetup(Settings value)
        {
            settings = value.Clone();
            nativeMode = settings.Mode != 0;
            SetWindowDisplayAffinity(mask.Handle, 0);
            if (nativeMode && settings.Mode != 0 && !EnsureMagnifier()) return false;
            ConfigureSurface();
            return true;
        }

        internal void RenderAt(Point pointer, bool force, bool display)
        {
            if (!Active) return;
            Update(force);
        }

        public void Dispose()
        {
            if (disposed) return;
            Stop(); disposed = true; timer.Dispose(); capturePool.Dispose();
            if (mag != IntPtr.Zero) { Native.DestroyWindow(mag); mag = IntPtr.Zero; }
            if (magInitialized) Native.MagUninitialize();
            if (frame != null) frame.Dispose();
            mask.Dispose(); host.Dispose();
        }
    }
}
