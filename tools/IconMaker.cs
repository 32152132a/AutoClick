using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class IconMaker
{
    public static void Save(string iconPath, string headerPath)
    {
        int[] sizes = { 64, 48, 32, 24, 16 };
        byte[][] frames = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            using (var bitmap = Draw(sizes[i]))
            using (var png = new MemoryStream())
            {
                bitmap.Save(png, ImageFormat.Png);
                frames[i] = png.ToArray();
            }
        }
        File.WriteAllBytes(headerPath, frames[0]);

        using (var writer = new BinaryWriter(File.Create(iconPath)))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                writer.Write((byte)sizes[i]);
                writer.Write((byte)sizes[i]);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(frames[i].Length);
                writer.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var frame in frames) writer.Write(frame);
        }
    }

    static Bitmap Draw(int size)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var art = Graphics.FromImage(bitmap))
        using (var shape = new GraphicsPath())
        using (var background = new SolidBrush(Color.FromArgb(204, 240, 214)))
        using (var limbs = new Pen(Color.FromArgb(32, 87, 68), 4))
        {
            art.SmoothingMode = SmoothingMode.AntiAlias;
            art.ScaleTransform(size / 100f, size / 100f);
            shape.AddArc(1, 1, 46, 46, 180, 90);
            shape.AddArc(53, 1, 46, 46, 270, 90);
            shape.AddArc(53, 53, 46, 46, 0, 90);
            shape.AddArc(1, 53, 46, 46, 90, 90);
            shape.CloseFigure();
            art.FillPath(background, shape);

            limbs.StartCap = limbs.EndCap = LineCap.Round;
            art.DrawLine(limbs, 22, 57, 19, 66);
            art.DrawLine(limbs, 36, 61, 34, 71);
            art.DrawLine(limbs, 52, 63, 50, 73);
            DrawDot(art, 28, 54, 12, 0x64AD83);
            DrawDot(art, 42, 55, 13, 0x4A966F);
            DrawDot(art, 57, 53, 14, 0x398260);

            art.DrawLine(limbs, 67, 42, 64, 26);
            art.DrawLine(limbs, 76, 41, 82, 27);
            DrawDot(art, 64, 26, 3.6f, 0x205744);
            DrawDot(art, 82, 27, 3.6f, 0x205744);
            DrawDot(art, 72, 49, 17, 0x27684F);

            float eyeRadius = size <= 24 ? 3.5f : 2.5f;
            DrawDot(art, 68, 46, eyeRadius, 0xF8FFF9);
            DrawDot(art, 78, 46, eyeRadius, 0xF8FFF9);
            if (size > 24)
            {
                using (var smile = new Pen(Color.FromArgb(248, 255, 249), 1.7f))
                {
                    smile.StartCap = smile.EndCap = LineCap.Round;
                    art.DrawLines(smile, new[] { new Point(70, 53), new Point(73, 55), new Point(76, 53) });
                }
            }
        }
        return bitmap;
    }
    static void DrawDot(Graphics art, float x, float y, float radius, int rgb)
    {
        using (var brush = new SolidBrush(Color.FromArgb(255, Color.FromArgb(rgb))))
            art.FillEllipse(brush, x - radius, y - radius, 2 * radius, 2 * radius);
    }
}
