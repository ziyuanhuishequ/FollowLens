// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace FollowLens
{
    internal static class Checks
    {
        private static int passed, failed;

        public static int Run(string[] args)
        {
            passed = failed = 0;
            Check("user-friendly portable defaults", DefaultPreferences);
            Check("portable settings round-trip", SettingsRoundTrip);
            Check("hold shortcut closes when any key is released", HoldShortcutState);
            Check("migrate previous settings once", Migration);
            Check("single-instance window restore signal", ShowSignalRoundTrip);
            Check("quoted login command and tray mode", delegate {
                Assert(LoginStart.Command(@"C:\演示 目录\FollowLens.exe") == "\"C:\\演示 目录\\FollowLens.exe\" --tray", "invalid command");
            });
            Check("embedded GNU GPL v3", delegate {
                string license = LicenseInfo.Read();
                Assert(license.Contains("Version 3, 29 June 2007") && license.Contains("END OF TERMS AND CONDITIONS"), "incomplete license");
            });
            Check("independent stroke, glow and neon controls", RimLayers);
            Check("rim cache refresh, clipping and movement", RimMovement);
            Check("feather gradients for four shapes", FeatherGradients);
            Check("extreme ellipse corners fade outside the shape", ExtremeEllipseFade);
            Check("focus and magnifier mode composition", ModeComposition);
            Check("old cursor footprint restoration", MovementRestoresOldFootprint);
            Check("magnified clicks map to visible source", MagnifiedClickMapping);
            Check("premultiplied pixels contain no white fringes", PremultipliedInvariant);
            Check("sharpness strengthens a scaled edge", SharpnessContrast);
            Check("one-times sampling stays pixel aligned", PixelAlignedSampling);
            Check("sharpness interpolation remains smooth", SmoothSharpnessMapping);
            Check("lens raster movement timing", RasterTiming);
            Check("desktop DIB allocation", DibAllocation);
            Console.WriteLine("Summary: {0} passed, {1} failed", passed, failed);
            return failed == 0 ? 0 : 1;
        }

        private static void Check(string name, Action test)
        {
            try { test(); passed++; Console.WriteLine("PASS  " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + "  " + ex.Message); }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void SettingsRoundTrip()
        {
            string path = Path.Combine(Path.GetTempPath(), "FollowLens-check-" + Guid.NewGuid().ToString("N") + ".ini");
            try
            {
                Settings s = new Settings(); s.Mode = 2; s.Shape = 0; s.Width = 360; s.Height = 240; s.Zoom = 1.35f;
                s.Dim = 63; s.Modifiers = 2; s.Key = 81; s.Feather = 24; s.Sharpness = 45;
                s.Animate = true; s.HoldToShow = true;
                s.Rim = new RimStyle(0x0000FA,0xDEBC45,11,47,53,76,22);
                s.Write(path);
                Settings got = Settings.Read(path);
                Assert(got.Rim.Same(s.Rim), "rim style changed");
                Assert(got.Mode == 2 && got.Shape == 0 && got.Width == 360 && got.Height == 240, "lens dimensions changed");
                Assert(Math.Abs(got.Zoom - 1.35f) < .001f && got.Dim == 63, "zoom or dim changed");
                Assert(got.Modifiers == 2 && got.Key == 81 && got.HoldToShow, "shortcuts changed");
                Assert(got.Feather == 24 && got.Sharpness == 45 && got.Animate, "new render preferences changed");
                string saved = File.ReadAllText(path);
                Assert(!saved.Contains("MouseButton=") && !saved.Contains("ConsumeMouse="), "removed mouse-button settings were written");
            }
            finally { if (File.Exists(path)) File.Delete(path); if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); }
        }

        private static void HoldShortcutState()
        {
            Settings s = new Settings { Modifiers = 2, Key = (uint)System.Windows.Forms.Keys.Q };
            Func<uint, bool> ctrlAndQ = delegate(uint key)
            {
                return key == (uint)System.Windows.Forms.Keys.ControlKey || key == (uint)System.Windows.Forms.Keys.Q;
            };
            Func<uint, bool> qOnly = delegate(uint key) { return key == (uint)System.Windows.Forms.Keys.Q; };
            Func<uint, bool> ctrlOnly = delegate(uint key) { return key == (uint)System.Windows.Forms.Keys.ControlKey; };
            Assert(AppContext.ShortcutKeysAreDown(s, ctrlAndQ), "held chord was not recognized");
            Assert(!AppContext.ShortcutKeysAreDown(s, qOnly), "releasing the modifier did not close the chord");
            Assert(!AppContext.ShortcutKeysAreDown(s, ctrlOnly), "releasing the main key did not close the chord");
        }

        private static void ShowSignalRoundTrip()
        {
            string name = "Local\\FollowLens-check-" + Guid.NewGuid().ToString("N");
            bool created;
            using (var owner = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, name, out created))
            using (var client = System.Threading.EventWaitHandle.OpenExisting(name))
            {
                Assert(created, "event unexpectedly existed");
                client.Set();
                Assert(owner.WaitOne(1000), "second instance signal was lost");
            }
        }

        private static void Migration()
        {
            string root = Path.Combine(Path.GetTempPath(), "FollowLens-check-" + Guid.NewGuid().ToString("N"));
            string current = Path.Combine(root, "profile", "FollowLens.ini");
            string legacy = Path.Combine(root, "FollowLens.ini");
            try
            {
                new Settings { Width = 412 }.Write(legacy);
                Settings s = Settings.Load(current, legacy);
                Assert(s.Width == 412, "legacy not imported");
                s.Width = 500;
                s.Write(current);
                Assert(Settings.Load(current, legacy).Width == 500 && Settings.Read(legacy).Width == 412, "legacy changed");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        private static void RimLayers()
        {
            var style = new RimStyle(0xff0000,0x0000ff,4,100,32,85,0);
            Assert(Raster.GlowPixel(0,style) == 0xffff0000, "stroke color");
            uint halo = Raster.GlowPixel(-9,style);
            Assert((halo & 0xffff00) == 0 && (halo & 255) > 0, "glow color");
            style.Neon = 100;
            Assert(Raster.GlowPixel(0,style) == 0xffffffff, "neon core");
            style.Width = 0;
            Assert((Raster.GlowPixel(0,style) & 0xffffff) == 217, "halo only");
            foreach (var preset in RimStyle.Presets)
                for (int i = -720; i <= 720; i++)
                {
                    uint pixel = Raster.GlowPixel(i / 10.0,preset);
                    Assert(Raster.IsPremultiplied(pixel), "invalid alpha");
                    if (preset.Same(RimStyle.Presets[5])) Assert(pixel == 0, "hidden rim");
                }
        }
        private static unsafe void RimMovement()
        {
            Rectangle bounds = new Rectangle(-55, -72, 450, 300);
            uint[] data = new uint[bounds.Width*bounds.Height];
            Settings s = new Settings { Mode=0, Width=100, Height=100, Feather=0,
                Rim = new RimStyle(0xff0000, 0x0077ff,12,100,64,100,0) };
            Point a = new Point(80,70), b = new Point(350, 214);
            int index = (a.Y - bounds.Top)*bounds.Width + a.X - bounds.Left + 50;
            fixed (uint* p = data)
            for (int shape=0; shape<4; shape++)
            {
                s.Shape = shape;
                s.Rim.Line = 0xff0000;
                Raster.Render(p,bounds.Width,bounds,bounds,s,a,1,null,false);
                Assert(data[index] == 0xffff0000 && (data[index+44] & 255)>0, "missing outer halo");
                s.Rim.Line = 0xfedcba;
                Raster.Render(p,bounds.Width,bounds,bounds,s,a,1,null,false);
                Assert(data[index] == 0xfffedcba, "stale cached style");
                Raster.Render(p,bounds.Width,bounds,Raster.DirtyUnion(Raster.Footprint(s,a),Raster.Footprint(s,b),bounds),s,b,1,null,false);
                Assert((data[index+44] & 0xffffff)==0, "residual halo");
            }
        }
        private static void DefaultPreferences()
        {
            Settings s = new Settings();
            Assert(s.Mode == 2 && s.Shape == 0 && s.Width == 360 && s.Height == 240,
                "default focus should be a 360-pixel circle");
            Assert(Math.Abs(s.Zoom - 1.35f) < .001f && s.Dim == 63,
                "default magnification or outside dimming changed");
            Assert(s.Modifiers == 2 && s.Key == (uint)System.Windows.Forms.Keys.Q,
                "default keyboard shortcut changed");
            Assert(s.Feather == 24 && s.Sharpness == 45 && s.Animate,
                "default clarity or animation preference changed");
        }

        private static void FeatherGradients()
        {
            for (int shape = 0; shape < 4; shape++)
            {
                double previous = -1;
                for (int x = -30; x <= 0; x++)
                {
                    double value = Raster.TestCoverage(shape, 48, 36, 12, x, 0);
                    Assert(value + 0.00001 >= previous, "shape " + shape + " has a non-monotonic edge");
                    previous = value;
                }
                previous = 2;
                for (int x = 0; x <= 42; x++)
                {
                    double value = Raster.TestCoverage(shape, 48, 36, 12, x, 0);
                    Assert(value <= previous + 0.00001, "shape " + shape + " has a non-monotonic edge");
                    previous = value;
                }
                Assert(Raster.TestCoverage(shape, 48, 36, 12, 0, 0) > .99, "shape " + shape + " center is not clear");
                Assert(Raster.TestCoverage(shape, 48, 36, 12, 42, 0) < .01, "shape " + shape + " outside should fade away");
            }
        }

        private static void ModeComposition()
        {
            Rectangle desktop = new Rectangle(0, 0, 96, 72);
            uint[] sourcePixels = Pattern(128, 96, false);
            using (ScreenCapture source = new ScreenCapture())
            {
                source.LoadTestImage(128, 96, new Point(-16, -12), sourcePixels);
                for (int mode = 0; mode < 3; mode++)
                    for (int shape = 0; shape < 4; shape++)
                    {
                        Settings s = new Settings { Mode = mode, Shape = shape, Width = 44, Height = 32, Zoom = 1.35f,
                            Dim = 63, Feather = 12, Sharpness = 45 };
                        uint[] output = new uint[desktop.Width * desktop.Height];
                        unsafe
                        {
                            fixed (uint* p = output)
                                Raster.Render(p, desktop.Width, desktop, desktop, s, new Point(48, 36), 1, source, false);
                        }
                        int centerAlpha = (int)(output[36 * desktop.Width + 48] >> 24);
                        Assert(mode == 0 ? centerAlpha == 0 : centerAlpha > 245, "mode " + mode + " shape " + shape + " center pixel missing");
                        int outer = (int)(output[2 * desktop.Width + 2] >> 24);
                        int expected = mode == 1 ? 0 : s.Dim * 255 / 100;
                        Assert(Math.Abs(outer - expected) <= 1, "mode " + mode + " outside alpha incorrect");
                    }
            }
        }

        private static void ExtremeEllipseFade()
        {
            Assert(Raster.TestCoverage(1, 1600, 100, 24, 830, 13) == 0,
                "wide ellipse leaves a vertical edge at its far end");
            Assert(Raster.TestCoverage(1, 100, 1600, 24, 13, 830) == 0,
                "tall ellipse leaves a horizontal edge at its far end");
        }

        private static void MovementRestoresOldFootprint()
        {
            Rectangle desktop = new Rectangle(0, 0, 128, 96);
            Settings s = new Settings { Mode = 2, Shape = 0, Width = 22, Height = 22, Zoom = 1.35f, Dim = 60, Feather = 4, Sharpness = 40 };
            using (ScreenCapture source = new ScreenCapture())
            {
                source.LoadTestImage(128, 96, Point.Empty, Pattern(128, 96, true));
                uint[] output = new uint[desktop.Width * desktop.Height];
                Point oldPoint = new Point(20, 20), newPoint = new Point(104, 72);
                unsafe
                {
                    fixed (uint* p = output)
                    {
                        Raster.Render(p, desktop.Width, desktop, desktop, s, oldPoint, 1, source, false);
                        Rectangle dirty = Raster.DirtyUnion(Raster.Footprint(s, oldPoint), Raster.Footprint(s, newPoint), desktop);
                        Raster.Render(p, desktop.Width, desktop, dirty, s, newPoint, 1, source, false);
                    }
                }
                int oldAlpha = (int)(output[oldPoint.Y * desktop.Width + oldPoint.X] >> 24);
                int newAlpha = (int)(output[newPoint.Y * desktop.Width + newPoint.X] >> 24);
                Assert(oldAlpha == s.Dim * 255 / 100, "old lens pixels were not restored to the dim layer");
                Assert(newAlpha == 255, "new lens position is not fully visible");
            }
        }

        private static void MagnifiedClickMapping()
        {
            Rectangle desktop = new Rectangle(0, 0, 1920, 1080);
            Point pointer = new Point(600, 400);
            Point source;
            Assert(LensInput.TryMap(0, pointer, pointer, 360, 360, 2f, desktop, out source) && source == pointer,
                "lens center did not map to the pointer");
            Assert(LensInput.TryMap(0, pointer, new Point(690, 400), 360, 360, 2f, desktop, out source) &&
                source.X == 645 && source.Y == 400, "click inside lens mapped to the wrong source pixel");
            Assert(LensInput.TryMap(0, pointer, new Point(510, 400), 360, 360, 2f, desktop, out source) &&
                source.X == 555, "mirrored click mapped incorrectly");
            Assert(LensInput.TryMap(0, pointer, new Point(780, 400), 360, 360, 2f, desktop, out source),
                "point on lens edge was rejected");
            Point outside;
            Assert(!LensInput.TryMap(0, pointer, new Point(790, 400), 360, 360, 2f, desktop, out outside),
                "click outside the circle must stay unmapped");
            Assert(LensInput.TryMap(1, pointer, new Point(800, 400), 400, 200, 2f, desktop, out source),
                "ellipse edge was rejected");
            Assert(!LensInput.TryMap(1, pointer, new Point(600, 501), 400, 200, 2f, desktop, out outside),
                "point outside the ellipse must stay unmapped");
            Assert(LensInput.TryMap(0, new Point(10, 10), new Point(-170, 10), 360, 360, 2f, desktop, out source) &&
                source.X == 0 && source.Y == 90, "source rectangle was not clamped to the desktop");
            Assert(LensInput.TryMap(3, pointer, pointer, 360, 360, 1f, desktop, out source) && source == pointer,
                "identity zoom changed the click position");
        }

        private static void PremultipliedInvariant()
        {
            Rectangle desktop = new Rectangle(-20, -12, 80, 64);
            for (int mode = 0; mode < 3; mode++)
                for (int shape = 0; shape < 4; shape++)
                {
                    Settings s = new Settings { Mode = mode, Shape = shape, Width = 47, Height = 35, Zoom = 1.35f,
                        Dim = 63, Feather = 24, Sharpness = 100 };
                    using (ScreenCapture source = new ScreenCapture())
                    {
                        source.LoadTestImage(80, 64, desktop.Location, Pattern(80, 64, true));
                        uint[] output = new uint[desktop.Width * desktop.Height];
                        unsafe { fixed (uint* p = output) Raster.Render(p, desktop.Width, desktop, desktop, s, new Point(20, 20), .73f, source, false); }
                        foreach (uint pixel in output) Assert(Raster.IsPremultiplied(pixel), "non-premultiplied BGRA pixel found");
                    }
                }
        }

        private static void SharpnessContrast()
        {
            Rectangle desktop = new Rectangle(0, 0, 128, 96);
            uint[] step = new uint[128 * 96];
            for (int y = 0; y < 96; y++) for (int x = 0; x < 128; x++)
            {
                int value = x < 64 ? 32 : 220;
                step[y * 128 + x] = 0xff000000u | (uint)(value << 16 | value << 8 | value);
            }
            using (ScreenCapture source = new ScreenCapture())
            {
                source.LoadTestImage(128, 96, Point.Empty, step);
                int[] contrast = new int[2];
                for (int variant = 0; variant < 2; variant++)
                {
                    Settings s = new Settings { Mode = 1, Shape = 1, Width = 80, Height = 60, Zoom = 1.35f,
                        Feather = 0, Sharpness = variant == 0 ? 0 : 90 };
                    uint[] output = new uint[128 * 96];
                    unsafe { fixed (uint* p = output) Raster.Render(p, 128, desktop, desktop, s, new Point(64, 48), 1, source, false); }
                    int max = 0;
                    for (int x = 60; x < 69; x++)
                    {
                        int here = (int)((output[48 * 128 + x] >> 16) & 255);
                        int next = (int)((output[48 * 128 + x + 1] >> 16) & 255);
                        max = Math.Max(max, Math.Abs(next - here));
                    }
                    contrast[variant] = max;
                }
                Assert(contrast[1] >= contrast[0], "sharpening reduced the strongest edge contrast");
            }
        }

        private static void PixelAlignedSampling()
        {
            Rectangle desktop = new Rectangle(0, 0, 96, 72);
            uint[] pixels = Pattern(128, 96, false);
            using (ScreenCapture source = new ScreenCapture())
            {
                source.LoadTestImage(128, 96, new Point(-16, -12), pixels);
                Settings s = new Settings { Mode = 1, Shape = 1, Width = 64, Height = 48,
                    Zoom = 1, Feather = 8, Sharpness = 45 };
                uint[] output = new uint[desktop.Width * desktop.Height];
                unsafe { fixed (uint* p = output) Raster.Render(p, desktop.Width, desktop, desktop, s, new Point(48, 36), 1, source, false); }
                for (int x = 44; x <= 52; x++)
                {
                    int sourceX = x - source.Origin.X;
                    int sourceY = 36 - source.Origin.Y;
                    uint expected = pixels[sourceY * source.Width + sourceX] & 0xffffff;
                    uint actual = output[36 * desktop.Width + x] & 0xffffff;
                    Assert(actual == expected, "identity zoom blurred or shifted source pixel " + x);
                }
            }
        }

        private static void SmoothSharpnessMapping()
        {
            foreach (int sharpness in new int[] { 0, 45, 100 })
            {
                int previous = -1;
                for (int i = 0; i <= 4000; i++)
                {
                    int mapped = Raster.TestMappedPosition(i / 40.0, 256, sharpness);
                    Assert(mapped >= previous, "sharpness " + sharpness + " introduced a backwards sample");
                    previous = mapped;
                }
            }
        }

        private static void DibAllocation()
        {
            using (DibSurface surface = new DibSurface(32, 24))
            {
                Assert(surface.Dc != IntPtr.Zero && surface.Bits != IntPtr.Zero && surface.Stride == 128, "DIB surface is incomplete");
                unsafe { surface.Pixels[0] = 0xff123456; Assert(surface.Pixels[0] == 0xff123456, "DIB pixel access failed"); }
            }
        }

        private static void RasterTiming()
        {
            Rectangle desktop = new Rectangle(0, 0, 2560, 1440);
            Settings s = new Settings { Mode = 2, Shape = 0, Width = 360, Height = 360, Zoom = 1.35f,
                Dim = 63, Feather = 24, Sharpness = 45 };
            using (ScreenCapture source = new ScreenCapture())
            {
                source.LoadTestImage(400, 400, new Point(1080, 520), Pattern(400, 400, true));
                uint[] output = new uint[desktop.Width * desktop.Height];
                Point point = new Point(1280, 720);
                Rectangle dirty = Raster.Footprint(s, point);
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < 8; i++)
                {
                    Point moving = new Point(point.X + (i & 1), point.Y + (i & 1));
                    unsafe { fixed (uint* p = output) Raster.Render(p, desktop.Width, desktop, dirty, s, moving, 1, source, false); }
                }
                watch.Stop();
                double average = watch.Elapsed.TotalMilliseconds / 8.0;
                Console.WriteLine("RASTER average_ms=" + average.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                Assert(average < 60, "pixel rendering exceeded the 60 ms fallback threshold");
            }
        }

        private static uint[] Pattern(int width, int height, bool checker)
        {
            uint[] pixels = new uint[width * height];
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                int value = checker ? (((x + y) & 1) == 0 ? 30 : 235) : ((x * 7 + y * 3) & 255);
                pixels[y * width + x] = 0xff000000u | (uint)(value << 16 | value << 8 | value);
            }
            return pixels;
        }
    }
}

