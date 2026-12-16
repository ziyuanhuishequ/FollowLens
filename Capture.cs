// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace FollowLens
{
    internal sealed class DibSurface : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo
        {
            public uint Size;
            public int Width, Height;
            public ushort Planes, BitCount;
            public uint Compression, ImageSize;
            public int XPels, YPels;
            public uint Used, Important;
        }

        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);

        public readonly int Width, Height, Stride;
        public IntPtr Dc { get; private set; }
        public IntPtr Bits { get; private set; }
        private IntPtr dib, oldObject;

        public DibSurface(int width, int height)
        {
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException("width");
            Width = width; Height = height; Stride = checked(width * 4);
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) throw new InvalidOperationException("无法取得屏幕绘图设备。");
            try { Dc = Native.CreateCompatibleDC(screen); }
            finally { Native.ReleaseDC(IntPtr.Zero, screen); }
            if (Dc == IntPtr.Zero) throw new InvalidOperationException("无法创建内存绘图设备。");

            BitmapInfo info = new BitmapInfo { Size = 40, Width = width, Height = -height, Planes = 1, BitCount = 32, Compression = 0, ImageSize = (uint)(Stride * height) };
            IntPtr bits;
            dib = CreateDIBSection(Dc, ref info, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || bits == IntPtr.Zero)
            {
                Native.DeleteDC(Dc); Dc = IntPtr.Zero;
                throw new InvalidOperationException("无法分配屏幕画布。");
            }
            Bits = bits;
            oldObject = Native.SelectObject(Dc, dib);
            if (oldObject == IntPtr.Zero || oldObject == new IntPtr(-1))
            {
                Native.DeleteObject(dib); dib = IntPtr.Zero; Native.DeleteDC(Dc); Dc = IntPtr.Zero; Bits = IntPtr.Zero;
                throw new InvalidOperationException("无法启用屏幕画布。");
            }
        }

        public unsafe uint* Pixels { get { return (uint*)Bits.ToPointer(); } }

        public void Dispose()
        {
            if (Dc != IntPtr.Zero)
            {
                Native.GdiFlush();
                if (oldObject != IntPtr.Zero) Native.SelectObject(Dc, oldObject);
                if (dib != IntPtr.Zero) Native.DeleteObject(dib);
                Native.DeleteDC(Dc);
            }
            Dc = Bits = dib = oldObject = IntPtr.Zero;
        }
    }

    internal sealed class ScreenCapture : IDisposable
    {
        private DibSurface source;
        public Point Origin { get; private set; }
        public int Width { get { return source == null ? 0 : source.Width; } }
        public int Height { get { return source == null ? 0 : source.Height; } }
        internal unsafe uint* Pixels { get { return source == null ? null : source.Pixels; } }

        public void EnsureSize(int width, int height)
        {
            width = Math.Max(1, width); height = Math.Max(1, height);
            if (source != null && source.Width == width && source.Height == height) return;
            DibSurface next = new DibSurface(width, height);
            if (source != null) source.Dispose();
            source = next;
        }

        internal unsafe void LoadTestImage(int width, int height, Point origin, uint[] pixels)
        {
            if (pixels == null || pixels.Length != checked(width * height)) throw new ArgumentException("像素数据尺寸不正确。");
            EnsureSize(width, height); Origin = origin;
            uint* destination = source.Pixels;
            for (int i = 0; i < pixels.Length; i++) destination[i] = pixels[i] | 0xff000000;
        }

        public unsafe void Capture(Rectangle virtualScreen, Point center, int width, int height)
        {
            EnsureSize(width, height);
            Origin = new Point(center.X - width / 2, center.Y - height / 2);
            uint* pixels = source.Pixels;
            int count = checked(width * height);
            for (int i = 0; i < count; i++) pixels[i] = 0xff000000;

            int left = Math.Max(Origin.X, virtualScreen.Left);
            int top = Math.Max(Origin.Y, virtualScreen.Top);
            int right = Math.Min(Origin.X + width, virtualScreen.Right);
            int bottom = Math.Min(Origin.Y + height, virtualScreen.Bottom);
            if (left < right && top < bottom)
            {
                IntPtr screen = Native.GetDC(IntPtr.Zero);
                if (screen == IntPtr.Zero) throw new InvalidOperationException("无法读取屏幕内容。");
                bool ok;
                try { ok = Native.BitBlt(source.Dc, left - Origin.X, top - Origin.Y, right - left, bottom - top, screen, left, top, 0x00CC0020); }
                finally { Native.ReleaseDC(IntPtr.Zero, screen); }
                if (!ok) throw new InvalidOperationException("读取屏幕区域失败。");
                if (!Native.GdiFlush()) throw new InvalidOperationException("无法同步屏幕画面。");

                int x0 = left - Origin.X, x1 = right - Origin.X - 1;
                int y0 = top - Origin.Y, y1 = bottom - Origin.Y - 1;
                for (int y = y0; y <= y1; y++)
                {
                    uint* row = pixels + y * width;
                    for (int x = 0; x < x0; x++) row[x] = row[x0] | 0xff000000;
                    for (int x = x1 + 1; x < width; x++) row[x] = row[x1] | 0xff000000;
                }
                for (int y = 0; y < y0; y++) Buffer.MemoryCopy(pixels + y0 * width, pixels + y * width, width * 4L, width * 4L);
                for (int y = y1 + 1; y < height; y++) Buffer.MemoryCopy(pixels + y1 * width, pixels + y * width, width * 4L, width * 4L);
            }
            for (int i = 0; i < count; i++) pixels[i] |= 0xff000000;
        }

        public bool Covers(Point center, int width, int height)
        {
            return source != null && Origin.X <= center.X - width / 2 && Origin.Y <= center.Y - height / 2 &&
                Origin.X + source.Width >= center.X - width / 2 + width && Origin.Y + source.Height >= center.Y - height / 2 + height;
        }

        public void Dispose()
        {
            if (source != null) source.Dispose();
            source = null;
        }
    }

    // Only the UI uses front. Only the worker writes back. Both may exchange
    // their private buffer with ready under the same lock, never with each other.
    internal sealed class CapturePool : IDisposable
    {
        private readonly object gate = new object();
        private ScreenCapture front = new ScreenCapture(), ready = new ScreenCapture(), back = new ScreenCapture();
        private readonly Timer timer;
        private Rectangle desktop;
        private int width, height, generation, failures;
        private long sequence, frontTicket, readyTicket;
        private bool running, disposed, busy;
        private string error;

        public CapturePool()
        {
            timer = new Timer(CaptureTick, null, Timeout.Infinite, Timeout.Infinite);
        }

        public void Configure(Rectangle bounds, int captureWidth, int captureHeight)
        {
            Stop();
            lock (gate)
            {
                desktop = bounds;
                width = Math.Max(1, captureWidth);
                height = Math.Max(1, captureHeight);
            }
        }

        public void Start()
        {
            lock (gate)
            {
                if (disposed || running || width == 0) return;
                running = true;
                timer.Change(0, 8);
            }
        }

        public void Stop()
        {
            lock (gate)
            {
                if (disposed) return;
                running = false;
                timer.Change(Timeout.Infinite, Timeout.Infinite);
                // In-flight reads retain exclusive ownership of back. Do not block
                // the mouse or free an active DC when the desktop changes.
                generation++;
                frontTicket = readyTicket = 0;
                error = null; failures = 0;
            }
        }

        public bool HasUpdate { get { lock (gate) return readyTicket > frontTicket || error != null; } }

        // Called only from the UI. A large jump can exceed the extra margin.
        // A miss must not advance frontTicket past a pending worker frame.
        public ScreenCapture GetFrame(Point pointer, Size needed)
        {
            lock (gate)
            {
                if (error != null) throw new InvalidOperationException("屏幕采样失败。" + error);
                if (readyTicket > frontTicket && ready.Covers(pointer, needed.Width, needed.Height))
                {
                    ScreenCapture temp = front; front = ready; ready = temp;
                    frontTicket = readyTicket;
                }
                if (frontTicket != 0 && front.Covers(pointer, needed.Width, needed.Height)) return front;
            }
            // Never BitBlt synchronously on the UI thread when a rapid cursor
            // movement leaves the current frame's coverage. Let the worker
            // publish a frame centered on its latest cursor position.
            return null;
        }

        private void CaptureTick(object state)
        {
            int token, w, h;
            Rectangle bounds;
            long ticket;
            lock (gate)
            {
                if (!running || disposed || busy) return;
                busy = true; token = generation; ticket = ++sequence;
                bounds = desktop; w = width; h = height;
            }
            try
            {
                Native.POINT point;
                if (!Native.GetCursorPos(out point)) return;
                back.Capture(bounds, new Point(point.X, point.Y), w, h);
                lock (gate)
                {
                    if (running && token == generation && ticket > frontTicket)
                    {
                        ScreenCapture temp = ready; ready = back; back = temp;
                        readyTicket = ticket; failures = 0; error = null;
                    }
                }
            }
            catch (Exception ex)
            {
                lock (gate) if (running && token == generation && ++failures >= 3) error = ex.Message;
            }
            finally
            {
                lock (gate)
                {
                    busy = false;
                    if (disposed) back.Dispose();
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                Stop(); disposed = true; timer.Dispose();
                front.Dispose(); ready.Dispose();
                if (!busy) back.Dispose();
            }
        }
    }
}
