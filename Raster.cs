// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;

namespace FollowLens
{
    internal static class Raster
    {
        [ThreadStatic] private static Template cached;

        internal static Rectangle Footprint(Settings s, Point cursor)
        {
            Size size = LensEngine.LensSize(s);
            int spread = s.Rim.Strength == 0 ? 0 : s.Rim.Radius;
            int pad = Math.Max(s.Feather + 7, spread + (s.Rim.Width + 1) / 2 + 3);
            return Rectangle.Inflate(new Rectangle(cursor.X - size.Width / 2, cursor.Y - size.Height / 2, size.Width, size.Height), pad, pad);
        }

        internal static Rectangle DirtyUnion(Rectangle a, Rectangle b, Rectangle desktop)
        {
            if (a.IsEmpty) return Rectangle.Intersect(b, desktop);
            if (b.IsEmpty) return Rectangle.Intersect(a, desktop);
            return Rectangle.Intersect(Rectangle.Union(a, b), desktop);
        }

        // All geometry is relative to the pointer. Build the premultiplied overlay
        // once, including the rim and feather. Movement then costs a row copy or
        // a resample, with no per-frame bitmap or coordinate array allocations.
        private sealed class Template
        {
            public readonly Settings S;
            public readonly bool Custom;
            public readonly uint[] Layers;
            public readonly byte[] Weights;
            public readonly int[] Index, Fraction;
            public readonly uint Outside;
            public bool Matches(Settings s, bool custom)
            {
                return Custom == custom && S.Mode == s.Mode && S.Shape == s.Shape && S.Width == s.Width &&
                    S.Height == s.Height && S.Feather == s.Feather && S.Dim == s.Dim && S.Rim.Same(s.Rim);
            }

            public Template(Settings s, bool custom)
            {
                S = s.Clone(); Custom = custom;
                Rectangle rect = Footprint(s, Point.Empty);
                Size lens = LensEngine.LensSize(s);
                double rx = lens.Width * .5, ry = lens.Height * .5;
                int dim = s.Mode == 1 ? 0 : s.Dim * 255 / 100;
                Outside = (uint)dim << 24;
                Layers = new uint[checked(rect.Width * rect.Height)];
                Weights = new byte[Layers.Length];
                Index = new int[rect.Width]; Fraction = new int[rect.Width];
                // Mirror the first quadrant. An odd diameter uses the same symmetry.
                for (int y = 0; y <= -rect.Top; y++)
                for (int x = 0; x <= -rect.Left; x++)
                {
                    double distance = SignedDistance(s.Shape, x, y, rx, ry);
                    uint glow = GlowPixel(distance, s.Rim);
                    int ga = (int)(glow >> 24);
                    int w = (int)Math.Round((255 - ga) * Coverage(distance, s.Feather));
                    int alpha = ga + (custom ? w : 0) + (dim * (255 - ga - w) + 127) / 255;
                    uint layer = ((uint)alpha << 24) | (glow & 0xffffff);
                    int i = (-y - rect.Top) * rect.Width - rect.Left - x;
                    Put(i, layer, w);
                    if (x < rect.Right) Put(i + 2 * x, layer, w);
                    if (y < rect.Bottom)
                    {
                        i += 2 * y * rect.Width;
                        Put(i, layer, w);
                        if (x < rect.Right) Put(i + 2 * x, layer, w);
                    }
                }
            }
            private void Put(int i, uint layer, int w) { Layers[i] = layer; Weights[i] = (byte)w; }
        }

        internal static unsafe void Render(uint* destination, int stridePixels, Rectangle desktop, Rectangle dirty,
            Settings settings, Point cursor, float opacity, ScreenCapture capture, bool nativeMagnifier)
        {
            Rectangle clip = Rectangle.Intersect(dirty, desktop);
            if (clip.Width <= 0 || clip.Height <= 0) return;
            bool custom = settings.Mode != 0 && !nativeMagnifier && capture != null && capture.Pixels != null;
            if (cached == null || !cached.Matches(settings, custom)) cached = new Template(settings, custom);
            Template t = cached;
            Rectangle lens = Footprint(settings, cursor);
            Rectangle area = Rectangle.Intersect(lens, clip);
            int alpha = Math.Min(255, Math.Max(0, (int)Math.Round(opacity * 255)));
            uint backdrop = (uint)(((t.Outside >> 24) * alpha + 127) / 255) << 24;
            int sw = custom ? capture.Width : 0, sh = custom ? capture.Height : 0;
            uint* src = custom ? capture.Pixels : null;
            double scale = 1.0 / settings.Zoom;
            if (custom)
                for (int x = 0; x < area.Width; x++)
                    Map(cursor.X - capture.Origin.X + (area.Left + x - cursor.X) * scale, sw,
                        settings.Sharpness, out t.Index[x], out t.Fraction[x]);

            fixed (uint* layers = t.Layers)
            fixed (byte* weights = t.Weights)
            fixed (int* xs = t.Index, fx = t.Fraction)
            for (int y = clip.Top; y < clip.Bottom; y++)
            {
                uint* row = destination + (y - desktop.Top) * stridePixels - desktop.Left;
                if (area.Width <= 0 || y < area.Top || y >= area.Bottom)
                {
                    for (int x = clip.Left; x < clip.Right; x++) row[x] = backdrop;
                    continue;
                }
                for (int x = clip.Left; x < area.Left; x++) row[x] = backdrop;
                for (int x = area.Right; x < clip.Right; x++) row[x] = backdrop;

                int offset = (y - lens.Top) * lens.Width + area.Left - lens.Left;
                uint* target = row + area.Left;
                uint* overlay = layers + offset;
                if (!custom)
                {
                    Buffer.MemoryCopy(overlay, target, area.Width * 4L, area.Width * 4L);
                }
                else
                {
                    int iy, fy;
                    Map(cursor.Y - capture.Origin.Y + (y - cursor.Y) * scale, sh, settings.Sharpness, out iy, out fy);
                    uint* top = src + sw * iy;
                    uint* bottom = iy + 1 < sh ? top + sw : top;
                    byte* mix = weights + offset;
                    int next = sw > 1 ? 1 : 0;
                    for (int x = 0; x < area.Width; x++)
                    {
                        int w = mix[x];
                        if (w == 0) { target[x] = overlay[x]; continue; }
                        int ix = xs[x], f = fx[x];
                        uint upper = Lerp(top[ix], top[ix + next], f);
                        uint lower = Lerp(bottom[ix], bottom[ix + next], f);
                        uint rgb = Lerp(upper, lower, fy);
                        target[x] = w == 255 ? 0xff000000 | rgb : overlay[x] + MultiplyRgb(rgb, w);
                    }
                }
                // Actual windows fade via SourceConstantAlpha, leaving the cached
                // canvas unchanged. This path is for software previews and tests.
                if (alpha != 255)
                    for (int x = 0; x < area.Width; x++)
                        target[x] = MultiplyRgb(target[x], alpha) | ((((target[x] >> 24) * (uint)alpha + 127) / 255) << 24);
            }
        }

        // Interpolate R and B in separate 16-bit lanes. Ignore the undefined
        // fourth byte in GDI screen pixels. This never overshoots either input.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private static uint Lerp(uint a, uint b, int fraction)
        {
            uint f = (uint)fraction, g = 256 - f;
            uint rb = ((a & 0xff00ff) * g + (b & 0xff00ff) * f + 0x800080) >> 8;
            uint green = ((a & 0xff00) * g + (b & 0xff00) * f + 0x8000) >> 8;
            return (rb & 0xff00ff) | (green & 0xff00);
        }

        private static uint MultiplyRgb(uint rgb, int weight)
        {
            uint r = (((rgb >> 16 & 255) * (uint)weight + 127) / 255);
            uint g = (((rgb >> 8 & 255) * (uint)weight + 127) / 255);
            uint b = (((rgb & 255) * (uint)weight + 127) / 255);
            return (r << 16) | (g << 8) | b;
        }

        private static void Map(double coordinate, int length, int sharpness, out int index, out int fraction)
        {
            if (coordinate <= 0 || length <= 1) { index = fraction = 0; return; }
            if (coordinate >= length - 1) { index = length - 2; fraction = 256; return; }
            index = (int)coordinate;
            double t = coordinate - index;
            // Smooth monotonic weights increase local contrast without jumping
            // to a nearest neighbour half way across a pixel.
            t += (sharpness * .01) * t * (1 - t) * (2 * t - 1);
            fraction = (int)Math.Round(256 * t);
        }

        private static double SignedDistance(int shape, double x, double y, double rx, double ry)
        {
            if (shape == 0) return rx - Math.Sqrt(x * x + y * y);
            if (shape == 1)
            {
                double nx = x / Math.Max(1, rx), ny = y / Math.Max(1, ry);
                double radius = Math.Sqrt(nx * nx + ny * ny);
                if (radius < 0.000001) return Math.Min(rx, ry);
                double gradient = Math.Sqrt((x / (rx * rx)) * (x / (rx * rx)) + (y / (ry * ry)) * (y / (ry * ry)));
                double distance = (1.0 - radius) * radius / Math.Max(0.000001, gradient);
                // The first-order ellipse approximation can underestimate the
                // outside distance near the ends of very narrow ellipses.
                // Keep the fade bounded by the nearest axis-aligned edge.
                if (radius > 1) distance = Math.Min(distance,
                    Math.Min(rx - Math.Abs(x), ry - Math.Abs(y)));
                return distance;
            }
            if (shape == 2)
            {
                double radius = Math.Min(32, Math.Min(rx, ry) * 0.28);
                double qx = Math.Abs(x) - (rx - radius), qy = Math.Abs(y) - (ry - radius);
                double outside = Math.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0));
                double conventional = outside + Math.Min(Math.Max(qx, qy), 0) - radius;
                return -conventional;
            }
            return Math.Min(rx - Math.Abs(x), ry - Math.Abs(y));
        }

        private static double Coverage(double signedDistance, int feather)
        {
            if (feather <= 0) return Smooth(0.5 - 0.75, 0.5 + 0.75, signedDistance);
            return Smooth(-feather, 0, signedDistance);
        }

        private static double Smooth(double a, double b, double value)
        {
            if (value <= a) return 0;
            if (value >= b) return 1;
            double t = (value - a) / (b - a);
            return t * t * (3 - 2 * t);
        }

        internal static uint GlowPixel(double sd, RimStyle style)
        {
            double distance = Math.Abs(sd);
            double half = style.Width * .5;
            double gap = Math.Max(0, distance - half);
            // Shorter falloff inside keeps small lenses readable even at full spread.
            double radius = sd <= 0 ? style.Radius : Math.Min(28, style.Radius * .65);
            if (gap >= Math.Max(1, radius)) return 0;
            double line = style.Width == 0 ? 0 : .01 * style.Opacity *
                (1 - Smooth(half - .65, half + .65, distance));
            double halo = radius > gap ? 1 - gap / radius : 0;
            halo = halo * halo * style.Strength * .01 * (1 - line);
            int a = (int)Math.Round(255 * (line + halo));
            if (a <= 0) return 0;
            // A narrow, bright core sits inside the colored stroke.
            double core = line * style.Neon * .01 * (1 - Smooth(0, half * .8 + .45, distance));
            line -= core;
            uint rgb = 0;
            for (int shift = 0; shift < 24; shift += 8)
            {
                int channel = (int)Math.Round(((style.Line >> shift) & 255) * line +
                    ((style.Halo >> shift) & 255) * halo + core * 255);
                rgb |= (uint)Math.Min(a, channel) << shift;
            }
            return ((uint)a << 24) | rgb;
        }

        internal static unsafe bool IsPremultiplied(uint pixel)
        {
            int a = (int)(pixel >> 24);
            return ((pixel >> 16) & 255) <= a && ((pixel >> 8) & 255) <= a && (pixel & 255) <= a;
        }

        internal static double TestCoverage(int shape, int width, int height, int feather, double x, double y)
        {
            return Coverage(SignedDistance(shape, x, y, width / 2.0, height / 2.0), feather);
        }

        internal static int TestMappedPosition(double coordinate, int length, int sharpness)
        {
            int index, fraction;
            Map(coordinate, length, sharpness, out index, out fraction);
            return index * 256 + fraction;
        }
    }
}
