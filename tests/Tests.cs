// Tests.exe <src folder> <folder for the preview> [folder with skins]
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GaugeMod;

internal static class Tests
{
    private static int _checks, _failed;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (ok) return;
        _failed++;
        Console.WriteLine("FAILED: " + what);
    }

    private static int Main(string[] args)
    {
        string images = Path.Combine(args[1], "Images");
        GaugeArt.Create(images);
        DateTime first = File.GetLastWriteTimeUtc(Path.Combine(images, "needle.png"));
        GaugeArt.Create(images);
        Check(File.GetLastWriteTimeUtc(Path.Combine(images, "needle.png")) == first, "existing images are not touched");

        var shapes = new List<Shape>();
        // A skin with everything, one without a file and one without skin.txt
        string skinFolder = Path.Combine(args[1], "TestSkins");
        foreach (string n in new[] { "Good", "Incomplete", "Empty" }) Directory.CreateDirectory(Path.Combine(skinFolder, n));
        File.Copy(Path.Combine(images, "needle.png"), Path.Combine(skinFolder, "Good", "a.png"), true);
        File.WriteAllText(Path.Combine(skinFolder, "Good", "skin.txt"), "[skin]\nname = My skin\nbackground = a.png, a.png\nnight = a.png\nneedle = a.png\nhealth = a.png, a.png\nangle_from = -100\nangle_to = 100\n" +
            "needle_full = 0.5\ngear = 0 -0.2 0.1 FF0000\nspeed = 0 0.1 0.12\nunit = 0 0.3 0.05\nshift_image = a.png\nshift = 0 0.2 0.05");
        File.WriteAllText(Path.Combine(skinFolder, "Incomplete", "skin.txt"), "[skin]\nbackground = no.png");
        var problems = new List<string>();
        List<GaugeSkin> skins = GaugeSkin.Load(skinFolder, problems);
        Check(skins.Count == 1 && problems.Count == 2 && skins[0].Name == "My skin", "skins: one good and two with problems");
        Check(skins[0].Gear.Colour.ToArgb() == Color.Red.ToArgb() && skins[0].Speed.Height == 0.12f && !default(SkinText).Used, "values of a skin");
        GaugeView.Build(new Reading { Rpm = 1f, Gear = "3", Speed = 90 }, new Look { Skin = skins[0], Size = 1, Opacity = 1 }, shapes);
        Check(Math.Abs(shapes.Last().Angle) < 0.001f, "needle of a skin at half of the scale");

        foreach (int look in Enumerable.Range(0, 5))
            for (int i = -2; i <= 12; i++)
            {
                var r = new Reading { Rpm = i / 10f, Gear = i % 3 == 0 ? "" : i % 3 == 1 ? "10" : "R", Speed = i * 120, Health = i / 5f, Turbo = i / 10f, ShiftLight = i % 2 == 0 };
                GaugeView.Build(r, new Look { Style = (GaugeStyle)(look % 4), Skin = look == 4 ? skins[0] : null, Miles = i % 2 == 0, Accent = Color.Red, X = 500, Y = 300, Size = 200, Opacity = 0.5f }, shapes);
                Check(shapes.All(s => File.Exists(Path.IsPathRooted(s.Image) ? s.Image : Path.Combine(images, s.Image + ".png"))), "every image exists");
                Check(shapes.All(s => s.X >= 400 && s.X <= 600 && s.Y >= 200 && s.Y <= 400 && s.Width > 0 && s.Height > 0), "inside the dial");
                // ScriptHookV can draw each image up to 64 times in a frame.
                Check(shapes.GroupBy(s => s.Image).All(g => g.Count() < 60), "repetitions of an image");
            }
        GaugeView.Build(new Reading { Rpm = 0f }, new Look { Size = 1 }, shapes);
        Check(shapes.Single(s => s.Image == "needle").Angle == -135f, "needle at 0");
        GaugeView.Build(new Reading { Rpm = 1f }, new Look { Size = 1 }, shapes);
        Check(shapes.Single(s => s.Image == "needle").Angle == 135f, "needle at the end");

        // What stays on the screen with ScriptHookV: the last drawing of each copy of each image.
        var screen = new Dictionary<string, Shape>();
        var last = new Dictionary<string, int>();
        var random = new Random(1);
        bool clean = true;
        for (int frame = 0; frame < 3000; frame++)
        {
            var r = new Reading { Rpm = (float)random.NextDouble(), Gear = random.Next(9).ToString(), Speed = random.Next(300), Turbo = random.Next(2) - 0.5f, Health = 1, ShiftLight = random.Next(2) == 0 };
            if (frame % 50 == 49) shapes.Clear();           // out of the car
            else GaugeView.Build(r, new Look { Style = (GaugeStyle)(frame / 100 % 4), Skin = frame / 100 % 5 == 4 ? skins[0] : null, Accent = Color.Blue, Size = 1, Opacity = 1 }, shapes);
            int wanted = shapes.Count;
            GaugeView.Erase(shapes, last);
            var copies = new Dictionary<string, int>();
            foreach (Shape s in shapes)
            {
                copies.TryGetValue(s.Image, out int n);
                screen[s.Image + "#" + n] = s;
                copies[s.Image] = n + 1;
            }
            clean = clean && screen.Values.Count(s => s.Colour.A > 0) == wanted;
        }
        Check(clean, "nothing of the last frame stays on the screen");

        Dictionary<string, string> spanish = Language.Parse(File.ReadAllText(Path.Combine(args[0], "Shared", "Languages", "Spanish.txt")));
        var used = new HashSet<string>();
        foreach (string file in Directory.GetFiles(args[0], "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("\\obj\\")))
            foreach (string pattern in new[] { @"\bT\(""([^""]+)""", @"Begin\(""([^""]+)""", @"Accent\(""([^""]+)""", @"new KeySetting\(""\w+"", ""\w*"", ""([^""]+)""" })
                foreach (Match m in Regex.Matches(File.ReadAllText(file), pattern))
                    used.Add(m.Groups[1].Value);
        foreach (string text in used) Check(spanish.ContainsKey(text), "without translation: " + text);
        foreach (string text in spanish.Keys) Check(used.Contains(text), "translation never used: " + text);

        Preview(images, Path.Combine(args[1], "preview.png"), new List<GaugeSkin>());
        if (args.Length > 2)
        {
            problems.Clear();
            List<GaugeSkin> extra = GaugeSkin.Load(args[2], problems);
            Check(problems.Count == 0, string.Join(", ", problems));
            Preview(images, Path.Combine(args[1], "preview_skins.png"), extra);
        }
        Console.WriteLine(_checks + " checks, " + _failed + " failed");
        return _failed;
    }

    private static void Preview(string images, string path, List<GaugeSkin> skins)
    {
        Color blue = Color.FromArgb(60, 160, 255);
        Tuple<Reading, Look> One(Reading r, Look k) => Tuple.Create(r, k);
        var calm = new Reading { Rpm = 0.62f, Gear = "4", Speed = 138, Turbo = 0.7f, Health = 0.9f };
        var fast = new Reading { Rpm = 0.96f, Gear = "3", Speed = 121, Turbo = 1f, Health = 0.4f, ShiftLight = true };
        var examples = new List<Tuple<Reading, Look>>
        {
            One(calm, new Look { Accent = blue }), One(new Reading { Rpm = 0.45f, Gear = "2", Speed = 57, Turbo = -1, Health = 1 }, new Look { Style = GaugeStyle.Digital, Accent = Color.FromArgb(40, 225, 210) }),
            One(calm, new Look { Style = GaugeStyle.Classic, Accent = blue }), One(calm, new Look { Style = GaugeStyle.Race, Accent = Color.FromArgb(255, 140, 30) }),
            One(fast, new Look { Accent = Color.FromArgb(255, 140, 30) }), One(fast, new Look { Style = GaugeStyle.Race, Accent = blue }),
        };
        if (skins.Count > 0)
        {
            examples.Clear();
            foreach (GaugeSkin k in skins)
            {
                examples.Add(One(calm, new Look { Skin = k }));
                Reading night = fast; night.Lights = true;
                examples.Add(One(night, new Look { Skin = k, Miles = true }));
                examples.Add(One(new Reading { Rpm = 0f, Gear = "P", Speed = 0, Turbo = -1, Health = 1 }, new Look { Skin = k }));
            }
        }
        var cache = new Dictionary<string, Bitmap>();
        using (var canvas = new Bitmap(1200, 800))
        {
            using (Graphics g = Graphics.FromImage(canvas))
            {
                using (var road = new LinearGradientBrush(new Rectangle(0, 0, 1200, 800), Color.FromArgb(150, 170, 190), Color.FromArgb(45, 45, 50), 50f)) g.FillRectangle(road, 0, 0, 1200, 800);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                var shapes = new List<Shape>();
                for (int i = 0; i < examples.Count; i++)
                {
                    var e = examples[i];
                    Look k = e.Item2;
                    k.X = 200 + i % 3 * 400; k.Y = 200 + i / 3 * 400; k.Size = 360; k.Opacity = 1;
                    GaugeView.Build(e.Item1, k, shapes);
                    foreach (Shape s in shapes)
                    {
                        if (!cache.TryGetValue(s.Image, out Bitmap b)) cache[s.Image] = b = new Bitmap(Path.IsPathRooted(s.Image) ? s.Image : Path.Combine(images, s.Image + ".png"));
                        var tint = new ColorMatrix { Matrix00 = s.Colour.R / 255f, Matrix11 = s.Colour.G / 255f, Matrix22 = s.Colour.B / 255f, Matrix33 = s.Colour.A / 255f };
                        using (var a = new ImageAttributes())
                        {
                            a.SetColorMatrix(tint);
                            g.TranslateTransform(s.X, s.Y);
                            g.RotateTransform(s.Angle);
                            g.DrawImage(b, new[] { new PointF(-s.Width / 2, -s.Height / 2), new PointF(s.Width / 2, -s.Height / 2), new PointF(-s.Width / 2, s.Height / 2) },
                                new RectangleF(0, 0, b.Width, b.Height), GraphicsUnit.Pixel, a);
                            g.ResetTransform();
                        }
                    }
                }
            }
            canvas.Save(path, ImageFormat.Png);
        }
        foreach (Bitmap b in cache.Values) b.Dispose();
    }
}
