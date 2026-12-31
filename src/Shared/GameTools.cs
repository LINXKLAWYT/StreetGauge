using System.Runtime.InteropServices;
using System.Windows.Forms;
using GTA.Native;
using static GaugeMod.Language;

namespace GaugeMod
{
    internal static class GameTools
    {
        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint code, uint type);

        public static void Notify(string text) => GTA.UI.Notification.Show(text);

        /// <summary>True while the text box of any mod is open: those letters are not for the menus.</summary>
        public static bool IsTyping => Function.Call<int>(Hash.UPDATE_ONSCREEN_KEYBOARD) == 0;

        public static string KeyName(Keys key)
        {
            switch (key)
            {
                case Keys.Return: return "Enter";
                case Keys.Back: return "Backspace";
                case Keys.Next: return "Page Down";
                case Keys.Divide: return T("Numpad {0}", "/");
                case Keys.Multiply: return T("Numpad {0}", "*");
                case Keys.Subtract: return T("Numpad {0}", "-");
                case Keys.Add: return T("Numpad {0}", "+");
            }
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
                return T("Numpad {0}", key - Keys.NumPad0);
            // Digits and symbols: what is printed on the key, which depends on the keyboard.
            if (key >= Keys.D0 && key <= Keys.D9 || key.ToString().StartsWith("Oem"))
            {
                char c = (char)(MapVirtualKey((uint)key, 2) & 0xFFFF);
                if (c > ' ')
                    return c.ToString();
            }
            return key.ToString();
        }
    }
}
