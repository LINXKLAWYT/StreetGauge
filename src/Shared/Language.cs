using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace GaugeMod
{
    /// <summary>
    /// Translations. The English text is the key, so anything without a translation is shown in English.
    /// Each language is a text file with lines "English text = Translated text". Spanish is inside the DLL;
    /// more can be added in the Languages folder of the mod.
    /// </summary>
    internal static class Language
    {
        public const string Default = "English";
        private static readonly Dictionary<string, Dictionary<string, string>> All = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _current = new Dictionary<string, string>();

        public static string Current { get; private set; } = Default;
        public static List<string> Names => new[] { Default }.Concat(All.Keys.Where(n => n != Default).OrderBy(n => n)).ToList();

        public static void Load(string folder)
        {
            All.Clear();
            All[Default] = new Dictionary<string, string>();
            Assembly mod = Assembly.GetExecutingAssembly();
            foreach (string name in mod.GetManifestResourceNames().Where(n => n.StartsWith("Languages.")))
                using (var reader = new StreamReader(mod.GetManifestResourceStream(name)))
                    All[name.Substring("Languages.".Length)] = Parse(reader.ReadToEnd());
            if (!Directory.Exists(folder))
                return;
            foreach (string file in Directory.GetFiles(folder, "*.txt"))
            {
                // A file with the name of an included language changes only the lines that it has.
                string name = Path.GetFileNameWithoutExtension(file);
                if (!All.TryGetValue(name, out Dictionary<string, string> texts))
                    All[name] = texts = new Dictionary<string, string>();
                foreach (KeyValuePair<string, string> t in Parse(TextData.Read(file)))
                    texts[t.Key] = t.Value;
            }
        }

        internal static Dictionary<string, string> Parse(string text)
        {
            var texts = new Dictionary<string, string>();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim('\r', ' ', '\t', '\uFEFF');
                int equal = line.IndexOf(" = ", StringComparison.Ordinal);
                if (line.Length > 0 && line[0] != ';' && equal > 0)
                    texts[line.Substring(0, equal).Trim()] = line.Substring(equal + 3).Trim();
            }
            return texts;
        }

        public static void Use(string name)
        {
            Current = All.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Default;
            _current = All.TryGetValue(Current, out Dictionary<string, string> texts) ? texts : new Dictionary<string, string>();
        }

        public static string T(string english) => _current.TryGetValue(english, out string text) && text.Length > 0 ? text : english;

        /// <summary>A text with values in {0}, {1}... A wrong translation cannot stop the mod.</summary>
        public static string T(string english, params object[] values)
        {
            try { return string.Format(T(english), values); }
            catch (FormatException) { return string.Format(english, values); }
        }
    }
}
