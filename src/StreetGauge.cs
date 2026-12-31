using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using GaugeMod;
using GTA;
using GTA.Native;
using GTA.UI;
using static GaugeMod.Language;

/// <summary>Rev counter with the gear and the speed.</summary>
public class StreetGauge : ModBase
{
    private static readonly KeyValuePair<string, Color>[] Accents = new[]
    {
        Accent("Blue", 60, 160, 255), Accent("Turquoise", 40, 225, 210), Accent("Green", 90, 230, 90), Accent("Yellow", 255, 215, 50),
        Accent("Orange", 255, 140, 30), Accent("Red", 255, 60, 50), Accent("Pink", 255, 90, 190), Accent("Purple", 175, 95, 255), Accent("White", 255, 255, 255),
    };
    private static KeyValuePair<string, Color> Accent(string name, int r, int g, int b) => new KeyValuePair<string, Color>(name, Color.FromArgb(r, g, b));

    private bool _on = true, _mph, _firstPerson = true, _boats = true, _aircraft = true, _shiftLight = true;
    private int _accent, _size = 100, _x = 90, _y = 78, _opacity = 100;

    // The name of a built-in style or of a skin. If the skin is not there, the first style is used.
    private string _style = "Needle";
    private List<GaugeSkin> _skins = new List<GaugeSkin>();
    private GaugeSkin Skin => _skins.FirstOrDefault(s => s.Name == _style);

    private volatile bool _imagesReady;
    private readonly Dictionary<string, CustomSprite> _sprites = new Dictionary<string, CustomSprite>();
    private readonly List<Shape> _shapes = new List<Shape>();
    private readonly Dictionary<string, int> _lastCopies = new Dictionary<string, int>();
    private float _rpm, _turbo;

    public StreetGauge()
    {
        KeyList.Add(new KeySetting("menu_key", "", "Open the menu", Keys.Oem5));
        Begin("Street Gauge", "StreetGauge");
        Main = SettingsPage;
    }

    internal override string MenuKeyId => "menu_key";
    private string SettingsFile => Path.Combine(Folder, "settings.txt");
    private string Images => Path.Combine(Folder, "Images");
    private string Skins => Path.Combine(Folder, "Skins");

    internal override void Start()
    {
        Section s = TextData.Parse(TextData.Read(SettingsFile)).FirstOrDefault();
        if (s != null)
        {
            ReadCommonSettings(s, false);
            _on = s.Flag("on", true); _style = TextData.Clean(s.Text("style", s.Flag("digital") ? "Digital" : "Needle"), 30); _mph = s.Flag("mph"); _firstPerson = s.Flag("first_person", true);
            _boats = s.Flag("boats", true); _aircraft = s.Flag("aircraft", true); _shiftLight = s.Flag("shift_light", true);
            _accent = s.Number("accent", 0, Accents.Length - 1, 0); _size = s.Number("size", 50, 200, 100); _opacity = s.Number("opacity", 20, 100, 100);
            _x = s.Number("x", 0, 100, 90); _y = s.Number("y", 0, 100, 78);
        }
        var problems = new List<string>();
        _skins = GaugeSkin.Load(Skins, problems);
        foreach (string problem in problems)
            GameTools.Notify(T("Street Gauge: something is missing in the style {0}", problem));
        ThreadPool.QueueUserWorkItem(state =>
        {
            try
            {
                GaugeArt.Create(Images);
                _imagesReady = true;
            }
            catch (Exception e) { Disk.Error = e.Message; }
        });
    }

    internal override void SaveAll()
    {
        Section s = CommonSettings();
        s.Set("on", _on); s.Set("style", _style); s.Set("mph", _mph); s.Set("first_person", _firstPerson);
        s.Set("boats", _boats); s.Set("aircraft", _aircraft); s.Set("shift_light", _shiftLight);
        s.Set("accent", _accent); s.Set("size", _size); s.Set("opacity", _opacity); s.Set("x", _x); s.Set("y", _y);
        Disk.Save(SettingsFile, TextData.Format("Everything here can be changed from the menu of the mod.", new[] { s }));
    }

    internal override void KeyPressed(KeySetting key) { }
    internal override void CleanUp() { }

    // ---------------------------------------------------------------- reading and drawing

    internal override void Update()
    {
        Vehicle v = _on && _imagesReady ? Game.Player.Character.CurrentVehicle : null;
        if (v == null || !Visible(v))
        {
            _rpm = _turbo = 0f;
            _shapes.Clear();
            DrawAll();
            return;
        }
        float time = Math.Min(0.1f, Game.LastFrameTime);
        Reading r = Read(v, time);
        // The menu shows the gauge although the vehicle is stopped, to see the changes.
        float height = GTA.UI.Screen.Height, width = height * GTA.UI.Screen.AspectRatio, size = 235f * _size / 100f;
        Enum.TryParse(_style, out GaugeStyle style);
        var look = new Look
        {
            Style = style, Skin = Skin, Miles = _mph, Accent = Accents[_accent].Value, Size = size, Opacity = _opacity / 100f,
            X = size / 2f + (width - size) * _x / 100f, Y = size / 2f + (height - size) * _y / 100f,
        };
        GaugeView.Build(r, look, _shapes);
        DrawAll();
    }

    private void DrawAll()
    {
        if (_shapes.Count == 0 && _lastCopies.Count == 0)
            return;
        GaugeView.Erase(_shapes, _lastCopies);
        foreach (Shape s in _shapes)
            Draw(s);
    }

    private bool Visible(Vehicle v)
    {
        Model m = v.Model;
        if (m.IsBicycle || m.IsTrain || (!_boats && m.IsBoat) || (!_aircraft && (m.IsPlane || m.IsHelicopter)))
            return false;
        if (GTA.UI.Screen.IsFadedOut || Function.Call<bool>(Hash.IS_HUD_HIDDEN) || Function.Call<bool>(Hash.IS_CUTSCENE_PLAYING))
            return false;
        // The phone is in the same corner, and it would be covered.
        if (Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, Game.Player.Character.Handle))
            return false;
        return _firstPerson || Function.Call<int>(Hash.GET_FOLLOW_VEHICLE_CAM_VIEW_MODE) != 4;
    }

    private Reading Read(Vehicle v, float time)
    {
        bool engine = v.IsEngineRunning, road = !v.Model.IsBoat && !v.Model.IsPlane && !v.Model.IsHelicopter;
        // The game uses 0.2 for idling, and 1 for the maximum. Here idling is 0.8 of 8.
        float raw = v.CurrentRPM, target = !engine ? 0f : raw < 0.2f ? raw * 0.5f : 0.1f + (raw - 0.2f) * 1.125f;
        _rpm += (target - _rpm) * (1f - (float)Math.Exp(-14f * time));

        int gear = v.CurrentGear, gears = v.HighGear;
        float speed = Math.Abs(v.Speed);
        bool turbo = road && Function.Call<bool>(Hash.IS_TOGGLE_MOD_ON, v.Handle, 18);
        _turbo += ((turbo && engine ? Math.Max(0f, v.Turbo) : 0f) - _turbo) * (1f - (float)Math.Exp(-10f * time));
        return new Reading
        {
            Rpm = _rpm,
            Gear = !road ? "" : !engine ? "P" : gear == 0 ? "R" : speed < 0.4f && raw < 0.25f ? "N" : gear.ToString(),
            Speed = (int)(speed * (_mph ? 2.236936f : 3.6f) + 0.5f),
            Turbo = turbo ? _turbo : -1f,
            Health = v.EngineHealth / 1000f,
            Lights = v.AreLightsOn,
            // It blinks when it is time to change up.
            ShiftLight = _shiftLight && road && engine && gear > 0 && gear < gears && _rpm > 0.93f && Now / 70 % 2 == 0,
        };
    }

    private void Draw(Shape s)
    {
        if (!_sprites.TryGetValue(s.Image, out CustomSprite sprite))
        {
            string path = Path.IsPathRooted(s.Image) ? s.Image : Path.Combine(Images, s.Image + ".png");
            sprite = File.Exists(path) ? new CustomSprite(path, SizeF.Empty, PointF.Empty, Color.White, 0f, true) : null;
            _sprites[s.Image] = sprite;
        }
        if (sprite == null)
            return;
        sprite.Position = new PointF(s.X, s.Y);
        sprite.Size = new SizeF(s.Width, s.Height);
        sprite.Rotation = s.Angle;
        sprite.Color = s.Colour;
        sprite.ScaledDraw();
    }

    // ---------------------------------------------------------------- menu

    internal override void AddSettings(Page page)
    {
        Check(page, T("Show the gauge"), T("Get in a vehicle to see the changes."), _on, on => { _on = on; Changed(); });
        string[] styles = Enum.GetNames(typeof(GaugeStyle)).Concat(_skins.Select(s => s.Name)).ToArray();
        Choice(page, T("Style"), T("More styles can be added in the Skins folder of the mod."), new[] { T("Needle"), T("Digital"), T("Classic"), T("Race") }.Concat(_skins.Select(s => s.Name)),
            Math.Max(0, Array.IndexOf(styles, _style)), n => { _style = styles[n]; Changed(); });
        Choice(page, T("Colour"), T("The styles of the Skins folder have their own."), Accents.Select(a => T(a.Key)), _accent, n => { _accent = n; Changed(); });
        Choice(page, T("Speed"), T("Unit of the speed."), new[] { "km/h", "mph" }, _mph ? 1 : 0, n => { _mph = n == 1; Changed(); });
        Percent(page, T("Size"), T("Left and right to change it."), 50, 200, 10, _size, n => _size = n);
        Percent(page, T("Horizontal position"), T("0 is the left side, 100 the right side."), 0, 100, 2, _x, n => _x = n);
        Percent(page, T("Vertical position"), T("0 is the top, 100 the bottom."), 0, 100, 2, _y, n => _y = n);
        Percent(page, T("Opacity"), T("The lowest value is almost transparent."), 20, 100, 10, _opacity, n => _opacity = n);
        Check(page, T("Shift light"), T("Blinks in red when it is time to change up."), _shiftLight, on => { _shiftLight = on; Changed(); });
        Check(page, T("In first person"), T("Also when driving from inside."), _firstPerson, on => { _firstPerson = on; Changed(); });
        Check(page, T("In boats"), T("Without gear."), _boats, on => { _boats = on; Changed(); });
        Check(page, T("In planes and helicopters"), T("Without gear."), _aircraft, on => { _aircraft = on; Changed(); });
    }

    private void Percent(Page page, string text, string help, int from, int to, int step, int value, Action<int> set)
    {
        int[] values = Enumerable.Range(0, (to - from) / step + 1).Select(i => from + i * step).ToArray();
        int index = Enumerable.Range(0, values.Length).OrderBy(i => Math.Abs(values[i] - value)).First();
        Choice(page, text, help, values.Select(v => v + " %"), index, n => { set(values[n]); Changed(); });
    }
}
