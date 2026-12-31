using System;
using System.Collections.Generic;
using System.Drawing;

namespace GaugeMod
{
    /// <summary>What the gauge shows in one frame.</summary>
    internal struct Reading
    {
        public float Rpm;                          // 0 to 1, the end of the dial
        public string Gear;                        // empty: without gears
        public int Speed;
        public float Turbo;                        // 0 to 1, or less than 0 without turbo
        public float Health;                       // 0 to 1
        public bool ShiftLight;
        public bool Lights;                        // headlights on
    }

    internal enum GaugeStyle { Needle, Digital, Classic, Race }

    internal struct Look
    {
        public GaugeStyle Style;
        public GaugeSkin Skin;                     // if there is one, the style is not used
        public bool Miles;
        public Color Accent;
        public float X, Y, Size, Opacity;          // centre and diameter, in the units of the screen
    }

    internal struct Shape
    {
        public string Image;
        public float X, Y, Width, Height, Angle;   // centre, size, clockwise degrees
        public Color Colour;
    }

    /// <summary>Decides which images make the gauge and where they go. It knows nothing about the game.</summary>
    internal static class GaugeView
    {
        public const int Segments = 45;
        private static readonly Color Red = Color.FromArgb(255, 60, 50), Off = Color.FromArgb(60, 255, 255, 255);

        public static void Build(Reading r, Look k, List<Shape> shapes)
        {
            shapes.Clear();
            void Add(string image, float x, float y, float w, float h, float angle, Color c) => shapes.Add(new Shape
            {
                Image = image, X = k.X + x * k.Size, Y = k.Y + y * k.Size, Width = w * k.Size, Height = h * k.Size, Angle = angle,
                Colour = Color.FromArgb((int)(c.A * k.Opacity), c),
            });

            float rpm = Math.Max(0f, Math.Min(1f, r.Rpm));
            bool hot = rpm >= GaugeArt.RedLine;
            if (k.Skin != null)
            {
                Skin(Add, r, k, rpm);
                return;
            }
            if (k.Style == GaugeStyle.Classic)
            {
                Classic(Add, r, k, rpm);
                return;
            }
            if (k.Style == GaugeStyle.Race)
            {
                Race(Add, r, k, rpm);
                return;
            }
            bool digital = k.Style == GaugeStyle.Digital;
            Add(digital ? "digital_dial" : "needle_dial", 0, 0, 1, 1, 0, Color.White);
            if (r.ShiftLight)
                Add("shift", 0, 0, 1, 1, 0, Red);
            if (digital)
                for (int i = 0; i < Segments; i++)
                {
                    float at = (i + 0.5f) / Segments, a = GaugeArt.Angle(at);
                    double rad = a * Math.PI / 180;
                    bool on = rpm * Segments > i + 0.25f;
                    Add("segment", (float)Math.Sin(rad) * 0.41f, -(float)Math.Cos(rad) * 0.41f, 0.034f, 0.092f, a,
                        on ? at >= GaugeArt.RedLine ? Red : k.Accent : Off);
                }
            else
                Add("needle", 0, 0, 1, 1, GaugeArt.Angle(rpm), hot ? Red : k.Accent);

            bool gear = !string.IsNullOrEmpty(r.Gear);
            if (gear)
                Write(Add, r.Gear, 0, -0.075f, 0.25f, r.ShiftLight || hot ? Red : k.Accent);
            Write(Add, SpeedText(r), 0, gear ? 0.135f : -0.02f, gear ? 0.13f : 0.22f, Color.White);
            Add(k.Miles ? "unit_mph" : "unit_kmh", 0, gear ? 0.24f : 0.145f, 0.176f, 0.055f, 0, Color.FromArgb(200, 255, 255, 255));

            // In the gap at the bottom: turbo and state of the engine.
            Bars(Add, r, k, 0, 0.325f, 0.05f, 0.26f, Off);
        }

        private static string SpeedText(Reading r) => Math.Max(0, Math.Min(999, r.Speed)).ToString();

        private static void Bars(Adder add, Reading r, Look k, float x, float y, float step, float width, Color empty)
        {
            float health = Math.Max(0f, Math.Min(1f, r.Health));
            Bar(add, x, y + step, width, health, Color.FromArgb(230, (int)(255 * Math.Min(1f, 2f - 2f * health)), (int)(220 * Math.Min(1f, 2f * health)), 60), empty);
            if (r.Turbo >= 0f)
                Bar(add, x, y, width, Math.Min(1f, r.Turbo), k.Accent, empty);
        }

        private static void Classic(Adder add, Reading r, Look k, float rpm)
        {
            Color ink = Color.FromArgb(35, 35, 40), red = Color.FromArgb(200, 25, 25);
            add("classic_dial", 0, 0, 1, 1, 0, Color.White);
            if (r.ShiftLight)
                add("shift", 0, 0, 1, 1, 0, Red);
            bool gear = !string.IsNullOrEmpty(r.Gear);
            if (gear)
                Write(add, r.Gear, 0, -0.08f, 0.2f, r.ShiftLight || rpm >= GaugeArt.RedLine ? red : ink);
            Write(add, SpeedText(r), 0, gear ? 0.115f : -0.02f, gear ? 0.115f : 0.2f, ink);
            add(k.Miles ? "unit_mph" : "unit_kmh", 0, gear ? 0.21f : 0.13f, 0.16f, 0.05f, 0, Color.FromArgb(190, ink));
            Bars(add, r, k, 0, 0.285f, 0.04f, 0.22f, Color.FromArgb(70, ink));
            // Shorter than in the other dial, for the metal ring.
            add("needle", 0, 0, 0.88f, 0.88f, GaugeArt.Angle(rpm), red);
        }

        private const int Leds = 20;

        private static void Race(Adder add, Reading r, Look k, float rpm)
        {
            add("race_panel", 0, 0, 1, 0.39f, 0, Color.White);
            for (int i = 0; i < Leds; i++)
            {
                float at = (i + 0.5f) / Leds;
                Color c = at >= GaugeArt.RedLine ? Red : at >= 0.65f ? Color.FromArgb(255, 210, 40) : Color.FromArgb(70, 225, 90);
                bool on = r.ShiftLight || rpm * Leds > i + 0.25f;
                add("segment", (at - 0.5f) * 0.92f, -0.115f, 0.034f, 0.085f, 0, r.ShiftLight ? Red : on ? c : Off);
            }
            bool gear = !string.IsNullOrEmpty(r.Gear);
            if (gear)
                Write(add, r.Gear, -0.33f, 0.055f, 0.2f, r.ShiftLight || rpm >= GaugeArt.RedLine ? Red : k.Accent);
            Write(add, SpeedText(r), 0.03f, 0.055f, 0.2f, Color.White);
            add(k.Miles ? "unit_mph" : "unit_kmh", 0.35f, 0.01f, 0.176f, 0.055f, 0, Color.FromArgb(200, 255, 255, 255));
            Bars(add, r, k, 0.35f, 0.08f, 0.045f, 0.18f, Off);
        }

        private static void Skin(Adder add, Reading r, Look k, float rpm)
        {
            GaugeSkin s = k.Skin;
            string[] back = r.Lights && s.Night.Length > 0 ? s.Night : k.Miles && s.Mph.Length > 0 ? s.Mph : s.Background;
            foreach (string image in back)
                add(image, 0, 0, 1, 1, 0, Color.White);
            if (s.Health.Length > 0)
                add(s.Health[(int)Math.Round(Math.Max(0f, Math.Min(1f, r.Health)) * (s.Health.Length - 1))], 0, 0, 1, 1, 0, Color.White);
            if (r.ShiftLight && s.Shift != null && s.ShiftPlace.Used)
                add(s.Shift, s.ShiftPlace.X, s.ShiftPlace.Y, s.ShiftPlace.Height * 1.3f, s.ShiftPlace.Height, 0, Color.White);
            if (s.Speed.Used)
                Write(add, SpeedText(r), s.Speed.X, s.Speed.Y, s.Speed.Height, s.Speed.Colour);
            if (s.Unit.Used)
                add(k.Miles ? "unit_mph" : "unit_kmh", s.Unit.X, s.Unit.Y, s.Unit.Height * 3.2f, s.Unit.Height, 0, s.Unit.Colour);
            if (s.Gear.Used && !string.IsNullOrEmpty(r.Gear))
                Write(add, r.Gear, s.Gear.X, s.Gear.Y, s.Gear.Height, r.ShiftLight ? Red : s.Gear.Colour);
            if (s.Needle != null)
                add(s.Needle, 0, 0, 1, 1, s.From + (s.To - s.From) * rpm * s.Full, Color.White);
        }

        /// <summary>
        /// ScriptHookV keeps each copy of an image on the screen for a while, until the same copy is drawn again.
        /// Copies that were drawn in the last frame and not in this one are drawn once more, invisible: without
        /// this, the old digit stays behind the new one for some frames.
        /// </summary>
        /// <param name="last">How many copies of each image there were in the last frame. It is updated.</param>
        public static void Erase(List<Shape> shapes, Dictionary<string, int> last)
        {
            var now = new Dictionary<string, int>();
            foreach (Shape s in shapes)
                now[s.Image] = now.TryGetValue(s.Image, out int n) ? n + 1 : 1;
            foreach (KeyValuePair<string, int> before in last)
                for (int i = now.TryGetValue(before.Key, out int n) ? n : 0; i < before.Value; i++)
                    shapes.Add(new Shape { Image = before.Key, Colour = Color.FromArgb(0, 0, 0, 0) });
            last.Clear();
            foreach (KeyValuePair<string, int> count in now)
                last.Add(count.Key, count.Value);
        }

        private delegate void Adder(string image, float x, float y, float w, float h, float angle, Color c);

        private static void Write(Adder add, string text, float x, float y, float height, Color c)
        {
            float width = height * GaugeArt.DigitRatio, step = width * 0.8f;
            for (int i = 0; i < text.Length; i++)
                add("symbol_" + text[i], x + (i - (text.Length - 1) / 2f) * step, y, width, height, 0, c);
        }

        private static void Bar(Adder add, float x, float y, float width, float value, Color c, Color empty)
        {
            const float height = 0.022f;
            add("bar", x, y, width, height, 0, empty);
            float w = width * value;
            if (w > height)
                add("bar", x + (w - width) / 2f, y, w, height, 0, c);
        }
    }
}
