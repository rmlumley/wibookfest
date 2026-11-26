using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

public static class LogoTool
{
    static byte[] Read(Bitmap b) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var buf = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, buf, 0, buf.Length); b.UnlockBits(d); return buf;
    }
    static void Write(Bitmap b, byte[] buf) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(buf, 0, d.Scan0, buf.Length); b.UnlockBits(d);
    }

    // Bounding box of pixels that are clearly not white, plus dominant colours.
    public static string Analyze(string path) {
        using (var src = new Bitmap(path)) {
            var b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) g.DrawImage(src, 0, 0, src.Width, src.Height);
            var p = Read(b); int w = b.Width, h = b.Height;
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            var bins = new Dictionary<int, List<int[]>>();
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
                int i = (y * w + x) * 4; int B = p[i], G = p[i + 1], R = p[i + 2];
                if (Math.Min(R, Math.Min(G, B)) < 235) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
                if (Math.Min(R, Math.Min(G, B)) < 225) {
                    int key = (R / 24) * 10000 + (G / 24) * 100 + (B / 24);
                    if (!bins.ContainsKey(key)) bins[key] = new List<int[]>();
                    bins[key].Add(new[] { R, G, B });
                }
            }
            var top = bins.OrderByDescending(kv => kv.Value.Count).Take(6).Select(kv => {
                var l = kv.Value; return string.Format("#{0:X2}{1:X2}{2:X2} n={3}",
                    (int)l.Average(c => c[0]), (int)l.Average(c => c[1]), (int)l.Average(c => c[2]), l.Count); });
            return string.Format("size {0}x{1}; content box x{2}-{3} y{4}-{5}\n{6}", w, h, x0, x1, y0, y1, string.Join("\n", top));
        }
    }

    // Crop to box (+pad), turn white into transparency (colour-to-alpha), optionally
    // recolour the grey wordmark, and save PNGs at the requested widths.
    public static void Export(string path, int bx, int by, int bw, int bh, string grey, string outPrefix, int[] widths) {
        using (var src = new Bitmap(path)) {
            var b = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) {
                g.Clear(Color.White);
                g.DrawImage(src, new Rectangle(0, 0, bw, bh), new Rectangle(bx, by, bw, bh), GraphicsUnit.Pixel);
            }
            var p = Read(b);
            if (string.IsNullOrEmpty(grey)) grey = null;
            Color gc = grey == null ? Color.Empty : ColorTranslator.FromHtml(grey);
            int n = Brand.Length / 3;
            Func<int, double[]> C = k => new double[] { Brand[k * 3], Brand[k * 3 + 1], Brand[k * 3 + 2] };
            double[] W = { 255, 255, 255 };
            var alpha = new double[bw * bh]; var col = new double[bw * bh][]; var mixCol = new double[bw * bh][];
            for (int i = 0; i < p.Length; i += 4) {
                double[] P = { p[i + 2], p[i + 1], p[i] };
                double bestRes = 1e18, outA = 0; double[] outC = null;
                // Model 1: brand colour k blended with white at coverage a.
                for (int k = 0; k < n; k++) {
                    var c = C(k); double a = Clamp01(Dot(Sub(W, P), Sub(W, c)) / Dot(Sub(W, c), Sub(W, c)));
                    double res = Dist2(P, Lerp(W, c, a));
                    if (res < bestRes) { bestRes = res; outA = a; outC = (k == GreyIndex && grey != null) ? new double[] { gc.R, gc.G, gc.B } : c; }
                }
                // Model 2: opaque mix of two brand colours (edge between stripes).
                double mixRes = 1e18; double[] mixC = null;
                for (int k = 0; k < n; k++) for (int m = k + 1; m < n; m++) {
                    if (k == GreyIndex || m == GreyIndex) continue;
                    var c1 = C(k); var c2 = C(m); var d = Sub(c1, c2);
                    double t = Clamp01(Dot(Sub(P, c2), d) / Dot(d, d));
                    var mix = Lerp(c2, c1, t); double res = Dist2(P, mix);
                    if (res < mixRes) { mixRes = res; mixC = mix; }
                }
                if (mixRes + 60 < bestRes) { outA = 1; outC = mixC; }
                if (outA < 0.12) outA = 0; else if (outA > 0.96) outA = 1;
                alpha[i / 4] = outA; col[i / 4] = outC; mixCol[i / 4] = mixC;
            }
            // Pass 2: a pixel with solid pixels on both opposite sides is inside a block
            // (a seam between stripes), not an outer edge, so make it solid.
            int bwid = bw;
            Func<int, int, bool> solid = (x, y) => x >= 0 && y >= 0 && x < bwid && y < bh && alpha[y * bwid + x] == 1
                && Math.Max(col[y * bwid + x][0], col[y * bwid + x][2]) - Math.Min(col[y * bwid + x][0], col[y * bwid + x][2]) > 10; // not the grey wordmark
            var fill = new bool[alpha.Length];
            for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) {
                int j = y * bw + x; if (alpha[j] == 1) continue;
                bool h = (solid(x - 1, y) || solid(x - 2, y)) && (solid(x + 1, y) || solid(x + 2, y));
                bool v = (solid(x, y - 1) || solid(x, y - 2)) && (solid(x, y + 1) || solid(x, y + 2));
                if (h || v) fill[j] = true;
            }
            for (int j = 0; j < alpha.Length; j++) {
                if (fill[j]) { alpha[j] = 1; col[j] = mixCol[j]; }
                int i = j * 4; double a = alpha[j]; var c = col[j];
                p[i] = (byte)Math.Round(c[2]); p[i + 1] = (byte)Math.Round(c[1]); p[i + 2] = (byte)Math.Round(c[0]);
                p[i + 3] = (byte)Math.Round(a * 255);
                if (a == 0) p[i] = p[i + 1] = p[i + 2] = 0;
            }
            Write(b, p);
            foreach (int w in widths) {
                int h = (int)Math.Round((double)bh * w / bw);
                using (var o = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(o)) {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    using (var ia = new ImageAttributes()) {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, bw, bh, GraphicsUnit.Pixel, ia);
                    }
                    o.Save(outPrefix + "-" + w + ".png", ImageFormat.Png);
                }
            }
        }
    }
    static readonly int[] Brand = { 0x7A, 0xB4, 0x43, 0xE2, 0x7C, 0x1D, 0x98, 0xD4, 0xD4, 0x88, 0x88, 0x8B };
    const int GreyIndex = 3;
    static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    static double[] Sub(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
    static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
    static double Dist2(double[] a, double[] b) { var d = Sub(a, b); return Dot(d, d); }
    static double[] Lerp(double[] from, double[] to, double t) { return new[] { from[0] + (to[0] - from[0]) * t, from[1] + (to[1] - from[1]) * t, from[2] + (to[2] - from[2]) * t }; }
    static double Clamp(double v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
}

