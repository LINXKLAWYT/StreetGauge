using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;

namespace GaugeMod
{
    /// <summary>
    /// Draws the images of the gauge the first time. Existing files are not touched, so they can be
    /// replaced by others with the same name.
    /// </summary>
    internal static class GaugeArt
    {
        public const string Symbols = "0123456789RNP";
        /// <summary>Angles of 0 and of the last number, clockwise from the top.</summary>
        public const float From = -135f, To = 135f;
        public const int Top = 8;                  // x1000 rpm
        public const float RedLine = 7f / Top;
        public const float DigitRatio = 0.62f;     // width / height
        private const int Dial = 768;

        public static float Angle(float rpm) => From + (To - From) * rpm;

        public static void Create(string folder)
        {
            Directory.CreateDirectory(folder);
            Save(folder, "needle_dial", Dial, Dial, g => Face(g, true));
            Save(folder, "digital_dial", Dial, Dial, g => Face(g, false));
            Save(folder, "classic_dial", Dial, Dial, ClassicFace);
            Save(folder, "race_panel", Dial, 300, RacePanel);
            Save(folder, "needle", Dial, Dial, Needle);
            Save(folder, "shift", Dial, Dial, Shift);
            Save(folder, "segment", 32, 96, g => { using (GraphicsPath p = Round(3, 3, 26, 90, 7)) g.FillPath(Brushes.White, p); });
            Save(folder, "bar", 256, 32, g => { using (GraphicsPath p = Round(1, 1, 254, 30, 14)) g.FillPath(Brushes.White, p); });
            foreach (char c in Symbols)
                Save(folder, "symbol_" + c, (int)(256 * DigitRatio), 256, g => Text(g, c.ToString(), 250, (int)(256 * DigitRatio), 256));
            Save(folder, "unit_kmh", 256, 80, g => Text(g, "KM/H", 66, 256, 80));
            Save(folder, "unit_mph", 256, 80, g => Text(g, "MPH", 66, 256, 80));
        }

        private static void Save(string folder, string name, int width, int height, Action<Graphics> draw)
        {
            string path = Path.Combine(folder, name + ".png");
            if (File.Exists(path))
                return;
            using (var image = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(image))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    draw(g);
                }
                // Transparent pixels are black, which would leave a dark edge when the game scales the image.
                Whiten(image, name);
                image.Save(path, ImageFormat.Png);
            }
        }

        private static void Whiten(Bitmap image, string name)
        {
            if (name.EndsWith("dial") || name.EndsWith("panel"))
                return;
            for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                {
                    Color c = image.GetPixel(x, y);
                    if (c.R != 255 || c.G != 255 || c.B != 255)
                        image.SetPixel(x, y, Color.FromArgb(c.A, 255, 255, 255));
                }
        }

        private static Font Typeface(float size)
        {
            string[] names = { "Bahnschrift SemiBold Condensed", "Bahnschrift", "Arial Narrow", "Segoe UI" };
            string found = names.FirstOrDefault(n => FontFamily.Families.Any(f => f.Name == n)) ?? "Arial";
            return new Font(found, size, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        // As a shape, to centre what is really drawn and not the line of text.
        private static void Text(Graphics g, string text, float size, float width, float height, Brush brush = null, float x = 0, float y = 0)
        {
            using (Font font = Typeface(size))
            using (var path = new GraphicsPath(FillMode.Winding))   // some letters are made of parts that overlap
            {
                path.AddString(text, font.FontFamily, (int)font.Style, size, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF b = path.GetBounds();
                float scale = Math.Min(1f, Math.Min((width - 6) / b.Width, (height - 6) / b.Height));
                using (var m = new Matrix())
                {
                    m.Translate(x + width / 2, y + height / 2);
                    m.Scale(scale, scale);
                    m.Translate(-b.X - b.Width / 2, -b.Y - b.Height / 2);
                    path.Transform(m);
                }
                g.FillPath(brush ?? Brushes.White, path);
            }
        }

        private static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            p.AddArc(x, y, 2 * r, 2 * r, 180, 90);
            p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
            p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90);
            p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static PointF At(float angle, float radius)
        {
            double a = angle * Math.PI / 180;
            return new PointF(Dial / 2f + (float)Math.Sin(a) * radius, Dial / 2f - (float)Math.Cos(a) * radius);
        }
        private static void Arc(Graphics g, Pen pen, float radius, float from, float to) =>
            g.DrawArc(pen, Dial / 2f - radius, Dial / 2f - radius, radius * 2, radius * 2, from - 90, to - from);

        private static void Face(Graphics g, bool needle)
        {
            const float c = Dial / 2f, edge = c - 12;
            using (var disc = new GraphicsPath())
            {
                disc.AddEllipse(c - edge, c - edge, edge * 2, edge * 2);
                using (var fill = new PathGradientBrush(disc) { CenterColor = Color.FromArgb(215, 10, 12, 18), SurroundColors = new[] { Color.FromArgb(150, 10, 12, 18) }, FocusScales = new PointF(0.72f, 0.72f) })
                    g.FillPath(fill, disc);
            }
            using (var ring = new Pen(Color.FromArgb(70, 255, 255, 255), 3))
                g.DrawEllipse(ring, c - edge, c - edge, edge * 2, edge * 2);

            float red = Angle(RedLine), track = needle ? edge - 14 : edge - 8;
            using (var white = new Pen(Color.FromArgb(needle ? 190 : 90, 255, 255, 255), needle ? 8 : 4))
            using (var hot = new Pen(Color.FromArgb(255, 235, 45, 45), needle ? 14 : 6))
            {
                Arc(g, white, track, From, red);
                Arc(g, hot, track, red, To);
            }
            for (int i = 0; i <= Top * 5; i++)
            {
                bool big = i % 5 == 0;
                if (!needle && !big)
                    continue;
                float a = Angle(i / (float)(Top * 5)), length = !needle ? 12 : big ? 40 : 20;
                bool inRed = i >= Top * 5 * RedLine;
                using (var pen = new Pen(inRed ? Color.FromArgb(255, 255, 80, 70) : Color.FromArgb(big ? 255 : 150, 255, 255, 255), big ? 7 : 4))
                    g.DrawLine(pen, At(a, track - 4), At(a, track - 4 - length));
                if (!big)
                    continue;
                PointF p = At(a, needle ? track - 82 : track - 112);
                using (var brush = new SolidBrush(inRed ? Color.FromArgb(255, 255, 90, 80) : Color.FromArgb(235, 255, 255, 255)))
                    Text(g, (i / 5).ToString(), needle ? 62 : 44, 80, 80, brush, p.X - 40, p.Y - 40);
            }
        }

        // A light dial with a metal ring, as in old cars.
        private static void ClassicFace(Graphics g)
        {
            const float c = Dial / 2f, edge = c - 8;
            using (var metal = new LinearGradientBrush(new RectangleF(0, 0, Dial, Dial), Color.FromArgb(250, 250, 252), Color.FromArgb(95, 98, 105), 65f))
                g.FillEllipse(metal, c - edge, c - edge, edge * 2, edge * 2);
            using (var dark = new SolidBrush(Color.FromArgb(40, 40, 44)))
                g.FillEllipse(dark, c - edge + 26, c - edge + 26, (edge - 26) * 2, (edge - 26) * 2);
            const float inner = edge - 32;
            using (var disc = new GraphicsPath())
            {
                disc.AddEllipse(c - inner, c - inner, inner * 2, inner * 2);
                using (var paper = new PathGradientBrush(disc) { CenterColor = Color.FromArgb(252, 248, 236), SurroundColors = new[] { Color.FromArgb(222, 214, 194) }, FocusScales = new PointF(0.55f, 0.55f) })
                    g.FillPath(paper, disc);
            }
            float red = Angle(RedLine), track = inner - 14;
            using (var hot = new Pen(Color.FromArgb(200, 30, 30), 16)) Arc(g, hot, track - 8, red, To);
            for (int i = 0; i <= Top * 10; i++)
            {
                bool big = i % 10 == 0, half = i % 5 == 0;
                float a = Angle(i / (float)(Top * 10));
                using (var pen = new Pen(Color.FromArgb(35, 35, 40), big ? 8 : half ? 5 : 2.5f))
                    g.DrawLine(pen, At(a, track), At(a, track - (big ? 38 : half ? 28 : 16)));
                if (!big)
                    continue;
                PointF p = At(a, track - 78);
                using (var ink = new SolidBrush(i >= Top * 10 * RedLine ? Color.FromArgb(190, 25, 25) : Color.FromArgb(35, 35, 40)))
                    Text(g, (i / 10).ToString(), 60, 80, 80, ink, p.X - 40, p.Y - 40);
            }
        }

        private static void RacePanel(Graphics g)
        {
            using (GraphicsPath p = Round(4, 4, Dial - 8, 292, 34))
            using (var fill = new LinearGradientBrush(new RectangleF(0, 0, Dial, 300), Color.FromArgb(225, 24, 26, 32), Color.FromArgb(225, 8, 9, 12), 90f))
            using (var line = new Pen(Color.FromArgb(110, 255, 255, 255), 4))
            {
                g.FillPath(fill, p);
                g.DrawPath(line, p);
            }
        }

        // Pointing up, from the edge to near the numbers: the centre is for the gear and the speed.
        private static void Needle(Graphics g)
        {
            const float c = Dial / 2f;
            var shape = new[] { new PointF(c - 3, 26), new PointF(c + 3, 26), new PointF(c + 11, 190), new PointF(c - 11, 190) };
            using (var glow = new Pen(Color.FromArgb(60, 255, 255, 255), 16) { LineJoin = LineJoin.Round })
                g.DrawPolygon(glow, shape);
            g.FillPolygon(Brushes.White, shape);
        }

        private static void Shift(Graphics g)
        {
            for (int i = 0; i < 9; i++)
                using (var pen = new Pen(Color.FromArgb(34, 255, 255, 255), 4 + i * 5))
                    Arc(g, pen, Dial / 2f - 30, 0, 360);
        }
    }
}
