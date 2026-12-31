using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using NativeUI;
using static GaugeMod.Language;

namespace GaugeMod
{
    /// <summary>A key that the player can change.</summary>
    internal sealed class KeySetting
    {
        public readonly string Id, OldId, Label;
        public readonly Keys Default;
        public Keys Key;
        public KeySetting(string id, string oldId, string label, Keys key) { Id = id; OldId = oldId; Label = label; Default = Key = key; }
    }

    /// <summary>Common to my mods: menus that are filled when they open, keys, language, settings and saving.</summary>
    public abstract class ModBase : Script
    {
        /// <summary>A menu whose items are created again every time it opens or something changes.</summary>
        internal sealed class Page
        {
            public UIMenu Menu;
            public Func<string> Title;
            public Action<Page> Fill;
        }

        internal readonly MenuPool Pool = new MenuPool();
        internal readonly Writer Disk = new Writer();
        internal readonly List<Page> Pages = new List<Page>();
        internal readonly List<KeySetting> KeyList = new List<KeySetting>();
        internal Page Main, SettingsPage, KeysPage;

        internal bool Sounds = true, Mouse;
        private string _title;
        private KeySetting _capturing;
        private bool _swallowKeys, _ready;
        private int _saveAt, _lastTick = Environment.TickCount;
        private readonly Dictionary<Keys, int> _held = new Dictionary<Keys, int>();
        private object _armed;
        private int _armedUntil;

        /// <summary>Folder of the mod inside scripts, for its data.</summary>
        internal string Folder { get; private set; }
        internal static string GameFolder => Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
        internal static int Now => Environment.TickCount;
        internal static bool Due(int time) => time == 0 || unchecked(Now - time) >= 0;

        internal void Begin(string title, string folder)
        {
            _title = title;
            Folder = Path.Combine(BaseDirectory, folder);
            Language.Load(Path.Combine(Folder, "Languages"));
            SettingsPage = NewPage(() => T("Settings"), FillSettings);
            KeysPage = NewPage(() => T("Keys"), FillKeys);
            Tick += OnTick;
            KeyDown += OnKeyDown;
            KeyUp += (s, e) => _held.Remove(e.KeyCode);
            Aborted += (s, e) =>
            {
                try
                {
                    if (_saveAt != 0)
                        SaveAll();
                    CleanUp();
                }
                catch (Exception) { /* the game may already be closing */ }
                Disk.Finish(2000);
            };
        }

        // ---------------------------------------------------------------- to be written by each mod

        internal abstract string MenuKeyId { get; }
        internal abstract void Start();
        internal abstract void Update();
        internal abstract void CleanUp();
        internal abstract void KeyPressed(KeySetting key);
        internal abstract void AddSettings(Page page);
        internal abstract void SaveAll();

        // ---------------------------------------------------------------- menus

        internal Page NewPage(Func<string> title, Action<Page> fill)
        {
            var page = new Page { Menu = new UIMenu(_title, title()), Title = title, Fill = fill };
            page.Menu.OnMenuOpen += sender => Refresh(page);
            Pages.Add(page);
            Pool.Add(page.Menu);
            return page;
        }

        /// <summary>Creates the items again, keeping the highlighted one.</summary>
        internal void Refresh(Page page)
        {
            int index = page.Menu.CurrentSelection;
            object tag = page.Menu.SelectedItem?.Tag;
            page.Menu.Clear();
            page.Menu.Title.Caption = T(_title);
            page.Menu.Subtitle.Caption = page.Title();
            // The hints belong to the library, which other mods may be using in another language.
            UIMenu.SelectButtonText = T("Select");
            UIMenu.BackButtonText = T("Back");
            page.Menu.UpdateScaleform();
            page.Fill(page);
            int same = tag == null ? -1 : page.Menu.MenuItems.FindIndex(i => tag.Equals(i.Tag));
            page.Menu.CurrentSelection = same >= 0 ? same : index;
        }
        internal void RefreshCurrent()
        {
            Page page = Pages.FirstOrDefault(p => p.Menu.Visible);
            if (page != null)
                Refresh(page);
        }

        /// <summary>Opens a page; going back returns to the one that was open.</summary>
        internal void Open(Page page)
        {
            UIMenu from = Pool.CurrentMenu;
            if (from != null)
                from.Visible = false;
            page.Menu.ParentMenu = from;
            page.Menu.Visible = true;
        }

        internal static UIMenuItem Button(Page page, string text, string help, Action action, string right = null)
        {
            var item = new UIMenuItem(text, help) { Tag = text };
            if (right != null)
                item.SetRightLabel(right);
            item.Activated += (menu, i) => action();
            page.Menu.AddItem(item);
            return item;
        }
        internal static UIMenuCheckboxItem Check(Page page, string text, string help, bool value, Action<bool> action)
        {
            var item = new UIMenuCheckboxItem(text, value, help) { Tag = text };
            item.CheckboxEvent += (i, on) => action(on);
            page.Menu.AddItem(item);
            return item;
        }
        internal static UIMenuListItem Choice(Page page, string text, string help, IEnumerable<string> values, int index, Action<int> action)
        {
            var item = new UIMenuListItem(text, values, index, help) { Tag = text };
            item.OnListChanged += (i, n) => action(n);
            page.Menu.AddItem(item);
            return item;
        }
        /// <summary>True the second time that it is called for the same thing: deleting asks first.</summary>
        internal bool Confirmed(object what)
        {
            bool sure = what.Equals(_armed) && !Due(_armedUntil);
            _armed = sure ? null : what;
            _armedUntil = unchecked(Now + 5000);
            if (sure)
                GTA.UI.Screen.ShowSubtitle(" ", 1);     // removes the question
            return sure;
        }

        // ---------------------------------------------------------------- settings

        private void FillSettings(Page page)
        {
            List<string> languages = Language.Names;
            UIMenuListItem language = Choice(page, T("Language"), T("Changes at once. More languages can be added as text files."), languages,
                Math.Max(0, languages.IndexOf(Language.Current)), n =>
                {
                    Language.Use(languages[n]);
                    ApplyMenuSettings();
                    Changed();
                    Refresh(SettingsPage);
                });
            language.Tag = "language";             // its text changes with the language
            Button(page, T("Keys"), T("Change the keys of the mod."), () => Open(KeysPage));
            AddSettings(page);
            Check(page, T("Mouse in the menu"), T("Without it, the mouse moves the camera as usual."), Mouse, on => { Mouse = on; ApplyMenuSettings(); Changed(); });
            Check(page, T("Sounds"), T("Sounds of the menu."), Sounds, on => { Sounds = on; ApplyMenuSettings(); Changed(); });
        }

        private void FillKeys(Page page)
        {
            foreach (KeySetting key in KeyList)
                Button(page, T(key.Label), T("Press Enter and then the new key."), () =>
                {
                    _capturing = key;
                    GTA.UI.Screen.ShowSubtitle(T("Press the new key for: {0} (Esc to cancel)", T(key.Label)), 8000);
                }, GameTools.KeyName(key.Key));
            Button(page, T("Restore the keys"), T("Goes back to the original ones."), () =>
            {
                foreach (KeySetting key in KeyList)
                    key.Key = key.Default;
                Changed();
                Refresh(KeysPage);
            });
        }

        internal void ApplyMenuSettings()
        {
            Pool.MouseControlsEnabled = Mouse;
            foreach (UIMenu menu in Pool.ToList())
                menu.AUDIO_LIBRARY = Sounds ? "HUD_FRONTEND_DEFAULT_SOUNDSET" : "";
        }

        /// <summary>Settings that every mod has.</summary>
        internal Section CommonSettings()
        {
            var s = new Section("settings");
            s.Set("language", Language.Current);
            foreach (KeySetting key in KeyList)
                s.Set(key.Id, key.Key.ToString());
            s.Set("mouse", Mouse);
            s.Set("sounds", Sounds);
            return s;
        }
        internal void ReadCommonSettings(Section s, bool old)
        {
            Language.Use(s.Text("language", Language.Default));
            foreach (KeySetting key in KeyList)
            {
                if (old)
                    key.Key = (Keys)s.Number(key.OldId, 1, 254, (int)key.Default);
                else if (Enum.TryParse(s.Text(key.Id), true, out Keys read) && read != Keys.None)
                    key.Key = read;
            }
            // The same key for two things would make one of them impossible to use.
            if (KeyList.Select(k => k.Key).Distinct().Count() != KeyList.Count)
                foreach (KeySetting key in KeyList)
                    key.Key = key.Default;
            Mouse = s.Flag("mouse");
            Sounds = s.Flag(old ? "sonidos" : "sounds", true);
        }

        /// <summary>Saves a little later, so that many changes in a row are written once.</summary>
        internal void Changed(int wait = 500)
        {
            int time = Later(wait);
            if (_saveAt == 0 || unchecked(time - _saveAt) < 0)
                _saveAt = time;
        }
        internal static int Later(int milliseconds)
        {
            int time = unchecked(Now + milliseconds);
            return time == 0 ? 1 : time;
        }

        // ---------------------------------------------------------------- ticks and keys

        private void OnTick(object sender, EventArgs e)
        {
            _swallowKeys = false;
            _lastTick = Now;
            if (!_ready)
            {
                if (Game.IsLoading || Game.Player.Character?.Exists() != true)
                    return;
                _ready = true;
                Start();
                ApplyMenuSettings();
            }
            Update();
            if (_capturing != null)
                Pool.Draw();                       // the menu stays on screen but does not read the keys
            else
                Pool.ProcessMenus();
            if (_saveAt != 0 && Due(_saveAt))
            {
                _saveAt = 0;
                SaveAll();
            }
            if (Disk.Error != null)
            {
                Disk.Error = null;
                GameTools.Notify(T("The data could not be saved to the disk."));
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            // Scripts stop while the game is paused: the keys pressed meanwhile arrive all together afterwards.
            if (unchecked(Now - _lastTick) > 500)
                return;
            // Holding a key sends it again and again: that must not save twice or confirm a deletion.
            bool repeated = _held.TryGetValue(e.KeyCode, out int last) && unchecked(Now - last) < 1100;
            _held[e.KeyCode] = Now;
            if (repeated)
                return;
            if (_capturing != null)
            {
                Capture(e.KeyCode);
                return;
            }
            // Alt + letter belongs to other mods.
            if (!_ready || _swallowKeys || e.Alt || Game.IsPaused || Game.IsLoading || GameTools.IsTyping ||
                Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS))
                return;
            KeySetting key = KeyList.FirstOrDefault(k => k.Key == e.KeyCode);
            if (key == null)
                return;
            if (key.Id != MenuKeyId)
                KeyPressed(key);
            else if (Pool.IsAnyMenuOpen())
                Pool.CloseAllMenus();
            else
                Open(Main);
        }

        private void Capture(Keys pressed)
        {
            KeySetting key = _capturing;
            _capturing = null;
            GTA.UI.Screen.ShowSubtitle(" ", 1);
            KeySetting used = KeyList.FirstOrDefault(k => k != key && k.Key == pressed);
            if (used != null)
                GameTools.Notify(T("{0} is already used for: {1}", GameTools.KeyName(pressed), T(used.Label)));
            else if (pressed != Keys.Escape)
            {
                key.Key = pressed;
                Changed();
            }
            Refresh(KeysPage);
            foreach (Page page in Pages.Where(p => p.Menu.Visible))
            {
                page.Menu.Visible = false;         // opening it again waits until the key is released
                page.Menu.Visible = true;
            }
        }

        /// <summary>The text box of the game. Null if it was cancelled.</summary>
        internal string Ask(string now, int max = 60)
        {
            Function.Call(Hash.DISPLAY_ONSCREEN_KEYBOARD, 1, "FMMC_KEY_TIP8", "", now ?? "", "", "", "", max);
            int state;
            while ((state = Function.Call<int>(Hash.UPDATE_ONSCREEN_KEYBOARD)) == 0)
            {
                Controls.Toggle(false);
                Pump();
            }
            string text = state == 1 ? TextData.Clean(Function.Call<string>(Hash.GET_ONSCREEN_KEYBOARD_RESULT), max) : null;
            for (int end = Later(250); !Due(end);)
            {
                Controls.Toggle(false);            // so that the Enter or Esc that closed it does nothing else
                Pump();
            }
            _swallowKeys = true;                   // the letters typed arrive now as keys
            return text;
        }

        /// <summary>One frame of waiting inside a long action.</summary>
        internal void Pump()
        {
            _lastTick = Now;
            Update();
            Yield();
        }
        internal void PumpUntil(int milliseconds, Func<bool> done)
        {
            for (int end = Later(milliseconds); !Due(end) && !done();)
                Pump();
        }
    }
}
