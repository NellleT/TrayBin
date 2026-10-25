using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TrayBin
{
    // Рисованные иконки корзины и запись .ico.
    // Файл ни от чего больше не зависит: build.ps1 подключает его отдельно, чтобы нарисовать иконку exe.
    public static class IconPainter
    {
        static readonly int[] AppIconSizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

        // Пустая корзина — контур, полная — залитая.
        public static Bitmap DrawBin(int size, Color color, bool full)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                PaintBin(g, 0, 0, size, color, full);
            }
            return bmp;
        }

        public static Bitmap DrawAppIcon(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (var tile = RoundedRect(new RectangleF(0, 0, size, size), size * 0.22f))
                using (var brush = new LinearGradientBrush(new PointF(0, 0), new PointF(size, size),
                    Color.FromArgb(0x5C, 0x9D, 0xFF), Color.FromArgb(0x2A, 0x5C, 0xDB)))
                {
                    g.FillPath(brush, tile);
                }
                float glyph = size * 0.8f;
                float offset = (size - glyph) / 2f;
                PaintBin(g, offset, offset, glyph, Color.White, false);
            }
            return bmp;
        }

        public static Icon ToIcon(Bitmap bmp)
        {
            using (var ms = new MemoryStream())
            {
                WriteIco(ms, new[] { bmp });
                ms.Position = 0;
                return new Icon(ms, bmp.Width, bmp.Height);
            }
        }

        public static void SaveAppIcon(string path)
        {
            var images = new List<Bitmap>();
            try
            {
                foreach (int size in AppIconSizes) images.Add(DrawAppIcon(size));
                using (var fs = File.Create(path)) WriteIco(fs, images);
            }
            finally
            {
                foreach (var bmp in images) bmp.Dispose();
            }
        }

        // Корзина в сетке 24×24 (как иконки Fluent), вписанная в квадрат (x, y, size).
        static void PaintBin(Graphics g, float x, float y, float size, Color color, bool full)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float u = size / 24f;
            float w = Math.Max(1f, (float)Math.Round(1.5f * u));
            bool odd = ((int)w) % 2 == 1;
            // Прямые линии притягиваем к пикселям, иначе на 16px значок получается мыльным.
            Func<float, float> snap = v => odd ? (float)Math.Floor(v) + 0.5f : (float)Math.Round(v);
            Func<float, float> X = v => x + v * u;
            Func<float, float> Y = v => y + v * u;

            float lidY = snap(Y(6.5f));
            float handleTop = snap(Y(3.25f));
            float handleL = snap(X(9.25f)), handleR = snap(X(14.75f));
            float bottom = snap(Y(20.75f));
            float line1 = snap(X(10f)), line2 = snap(X(14f));
            float linesTop = Y(10.25f), linesBottom = Y(16.75f);

            using (var pen = new Pen(color, w))
            using (var body = new GraphicsPath())
            using (var handle = new GraphicsPath())
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                float topL = X(5.25f), topR = X(18.75f);
                float botL = X(6.4f), botR = X(17.6f);
                float r = 2f * u;
                body.AddLine(topL, lidY, botL, bottom - r);
                body.AddBezier(botL, bottom - r, botL + r * 0.1f, bottom - r * 0.4f, botL + r * 0.45f, bottom, botL + r, bottom);
                body.AddLine(botL + r, bottom, botR - r, bottom);
                body.AddBezier(botR - r, bottom, botR - r * 0.45f, bottom, botR - r * 0.1f, bottom - r * 0.4f, botR, bottom - r);
                body.AddLine(botR, bottom - r, topR, lidY);

                if (full)
                {
                    // Заливка с двумя прорезями: FillMode.Alternate вырезает вложенные контуры.
                    using (var fill = (GraphicsPath)body.Clone())
                    using (var slot1 = RoundedRect(new RectangleF(line1 - w / 2, linesTop, w, linesBottom - linesTop), w / 2))
                    using (var slot2 = RoundedRect(new RectangleF(line2 - w / 2, linesTop, w, linesBottom - linesTop), w / 2))
                    using (var brush = new SolidBrush(color))
                    {
                        fill.CloseFigure();
                        fill.AddPath(slot1, false);
                        fill.AddPath(slot2, false);
                        g.FillPath(brush, fill);
                    }
                }
                g.DrawPath(pen, body);

                if (!full)
                {
                    g.DrawLine(pen, line1, linesTop, line1, linesBottom);
                    g.DrawLine(pen, line2, linesTop, line2, linesBottom);
                }

                float hr = Math.Min(1.25f * u, (handleR - handleL) / 2);
                handle.AddLine(handleL, lidY, handleL, handleTop + hr);
                handle.AddArc(handleL, handleTop, hr * 2, hr * 2, 180, 90);
                handle.AddArc(handleR - hr * 2, handleTop, hr * 2, hr * 2, 270, 90);
                handle.AddLine(handleR, handleTop + hr, handleR, lidY);
                g.DrawPath(pen, handle);

                g.DrawLine(pen, X(3.5f), lidY, X(20.5f), lidY);
            }
        }

        static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            if (d <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ICO: размеры до 255 — 32-битный DIB с маской, 256 — PNG (так делает и сама Windows).
        static void WriteIco(Stream stream, IList<Bitmap> images)
        {
            var blobs = new List<byte[]>();
            foreach (var bmp in images) blobs.Add(bmp.Width >= 256 ? PngBytes(bmp) : DibBytes(bmp));

            using (var bw = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                bw.Write((short)0);
                bw.Write((short)1);
                bw.Write((short)images.Count);
                int offset = 6 + 16 * images.Count;
                for (int i = 0; i < images.Count; i++)
                {
                    bw.Write((byte)(images[i].Width >= 256 ? 0 : images[i].Width));
                    bw.Write((byte)(images[i].Height >= 256 ? 0 : images[i].Height));
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((short)1);
                    bw.Write((short)32);
                    bw.Write(blobs[i].Length);
                    bw.Write(offset);
                    offset += blobs[i].Length;
                }
                foreach (var blob in blobs) bw.Write(blob);
            }
        }

        static byte[] PngBytes(Bitmap bmp)
        {
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }

        static byte[] DibBytes(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            var pixels = new byte[w * h * 4];
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int row = 0; row < h; row++)
                    Marshal.Copy(data.Scan0 + row * data.Stride, pixels, row * w * 4, w * 4);
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            int maskStride = (w + 31) / 32 * 4;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                // BITMAPINFOHEADER: высота удвоена — цвет + маска.
                bw.Write(40);
                bw.Write(w);
                bw.Write(h * 2);
                bw.Write((short)1);
                bw.Write((short)32);
                bw.Write(0);
                bw.Write(w * h * 4 + maskStride * h);
                bw.Write(0);
                bw.Write(0);
                bw.Write(0);
                bw.Write(0);

                // Строки снизу вверх, порядок байт BGRA совпадает с Format32bppArgb.
                for (int row = h - 1; row >= 0; row--) bw.Write(pixels, row * w * 4, w * 4);

                var mask = new byte[maskStride];
                for (int row = h - 1; row >= 0; row--)
                {
                    Array.Clear(mask, 0, mask.Length);
                    for (int col = 0; col < w; col++)
                        if (pixels[(row * w + col) * 4 + 3] == 0) mask[col / 8] |= (byte)(0x80 >> (col % 8));
                    bw.Write(mask);
                }
                bw.Flush();
                return ms.ToArray();
            }
        }
    }
}
