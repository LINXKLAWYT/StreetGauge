using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GaugeMod
{
    /// <summary>A text of the skin: where it goes (from the centre, 1 = width of the dial), its height and colour.</summary>
    internal struct SkinText
    {
        public bool Used;
        public float X, Y, Height;
        public Color Colour;
    }

    /// <summary>A gauge made of images: a folder with PNG files of the same size and the file skin.txt.</summary>
    internal sealed class GaugeSkin
    {
        public string Name, Needle, Shift;
        public string[] Background = new string[0], Night = new string[0], Mph = new string[0], Health = new string[0];
        public float From, To, Full;
        public SkinText Gear, Speed, Unit, ShiftPlace;

        public IEnumerable<string> Files => Background.Concat(Night).Concat(Mph).Concat(Health).Concat(new[] { Needle, Shift }).Where(f => f != null);

        /// <summary>Reads every skin of the folder. The ones with something wrong are left out and explained in the list of problems.</summary>
        public static List<GaugeSkin> Load(string folder, List<string> problems)
        {
            var all = new List<GaugeSkin>();
            if (!Directory.Exists(folder))
                return all;
            foreach (string path in Directory.GetDirectories(folder).OrderBy(d => d))
            {
                string name = Path.GetFileName(path), text = TextData.Read(Path.Combine(path, "skin.txt"));
                Section s = TextData.Parse(text).FirstOrDefault(x => x.Name == "skin");
                if (s == null)
                {
                    problems.Add(name + ": skin.txt");
                    continue;
                }
                string[] List(string key) => s.Text(key).Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).Select(f => Path.Combine(path, f)).ToArray();
                var skin = new GaugeSkin
                {
                    Name = TextData.Clean(s.Text("name", name), 30), Background = List("background"), Night = List("night"), Mph = List("background_mph"), Health = List("health"),
                    Needle = List("needle").FirstOrDefault(), Shift = List("shift_image").FirstOrDefault(),
                    From = s.Real("angle_from", -360, 360, -135), To = s.Real("angle_to", -360, 360, 135), Full = s.Real("needle_full", 0.1f, 1f, 1f),
                    Gear = Place(s.Text("gear")), Speed = Place(s.Text("speed")), Unit = Place(s.Text("unit")), ShiftPlace = Place(s.Text("shift")),
                };
                string missing = skin.Files.FirstOrDefault(f => !File.Exists(f));
                if (missing != null || skin.Background.Length == 0)
                    problems.Add(name + ": " + (missing == null ? "background" : Path.GetFileName(missing)));
                else
                    all.Add(skin);
            }
            return all;
        }

        /// <summary>"x y height RRGGBB"</summary>
        private static SkinText Place(string text)
        {
            string[] p = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            float[] n = p.Take(3).Select(v => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && Math.Abs(f) <= 2 ? f : float.NaN).ToArray();
            if (n.Length < 3 || n.Any(float.IsNaN) || n[2] <= 0)
                return default(SkinText);
            int rgb = p.Length > 3 && int.TryParse(p[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int c) ? c & 0xFFFFFF : 0xFFFFFF;
            return new SkinText { Used = true, X = n[0], Y = n[1], Height = n[2], Colour = Color.FromArgb(255, Color.FromArgb(rgb)) };
        }
    }
}
