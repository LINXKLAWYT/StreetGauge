using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace GaugeMod
{
    /// <summary>One [section] of a data file, with its values in order.</summary>
    internal sealed class Section
    {
        public readonly string Name;
        public readonly List<KeyValuePair<string, string>> Values = new List<KeyValuePair<string, string>>();
        public Section(string name) => Name = name;

        public string Text(string key, string otherwise = "")
        {
            foreach (KeyValuePair<string, string> v in Values)
                if (v.Key == key)
                    return v.Value;
            return otherwise;
        }
        public IEnumerable<string> All(string key) => Values.Where(v => v.Key == key).Select(v => v.Value);
        public bool Has(string key) => Values.Any(v => v.Key == key);
        public bool Flag(string key, bool otherwise = false) => Has(key) ? Text(key) == "1" || Text(key) == "true" : otherwise;

        public int Number(string key, int low, int high, int otherwise) =>
            int.TryParse(Text(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= low && v <= high ? v : otherwise;
        public uint Unsigned(string key) => uint.TryParse(Text(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint v) ? v : 0;
        public float Real(string key, float low, float high, float otherwise) =>
            float.TryParse(Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && v >= low && v <= high ? v : otherwise;

        // Always with a point: the decimal separator of Windows must not change the files.
        public void Set(string key, string value) => Values.Add(new KeyValuePair<string, string>(key, value));
        public void Set(string key, int value) => Set(key, value.ToString(CultureInfo.InvariantCulture));
        public void Set(string key, uint value) => Set(key, value.ToString(CultureInfo.InvariantCulture));
        public void Set(string key, bool value) => Set(key, value ? "1" : "0");
        public void Set(string key, float value) => Set(key, value.ToString("0.####", CultureInfo.InvariantCulture));
    }

    internal static class TextData
    {
        /// <summary>One line, without the characters that would break the file or the text of the game.</summary>
        public static string Clean(string text, int max = 60)
        {
            var clean = new StringBuilder();
            foreach (char c in text ?? "")
                clean.Append(c < ' ' ? ' ' : c == '~' ? '-' : c == '<' ? '(' : c == '>' ? ')' : c);
            string result = clean.ToString().Trim();
            if (result.Length > max)
                result = result.Substring(0, char.IsHighSurrogate(result[max - 1]) ? max - 1 : max).Trim();
            return result;
        }

        /// <param name="text">Contents of the file.</param>
        /// <param name="names">Old names of sections and keys, to read the files of the first versions.</param>
        public static List<Section> Parse(string text, IDictionary<string, string> names = null)
        {
            string Name(string old) => names != null && names.TryGetValue(old, out string now) ? now : old;
            var all = new List<Section>();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim('\r', ' ', '\t', '\uFEFF');
                if (line.Length == 0 || line[0] == ';')
                    continue;
                int equal = line.IndexOf('=');
                if (line[0] == '[' && line[line.Length - 1] == ']')
                    all.Add(new Section(Name(line.Substring(1, line.Length - 2))));
                else if (equal > 0 && all.Count > 0)
                    all[all.Count - 1].Set(Name(line.Substring(0, equal).Trim()), line.Substring(equal + 1).Trim());
            }
            return all;
        }

        public static string Format(string comment, IEnumerable<Section> sections)
        {
            var text = new StringBuilder("; " + comment + "\r\n");
            foreach (Section s in sections)
            {
                text.Append("\r\n[" + s.Name + "]\r\n");
                foreach (KeyValuePair<string, string> v in s.Values)
                    text.Append(v.Key + " = " + v.Value + "\r\n");
            }
            return text.ToString();
        }

        /// <summary>The text of a file, or null if it does not exist.</summary>
        public static string Read(string path)
        {
            // If it exists but cannot be read, this fails: going on without the data would end up overwriting it.
            for (int attempt = 0; ; attempt++)
            {
                try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null; }
                catch (IOException) when (attempt < 10) { Thread.Sleep(100); }
            }
        }
    }

    /// <summary>
    /// Writes files in another thread, so that the game never waits for the disk. Every file is written
    /// apart and then replaced, so a crash cannot leave half of it.
    /// </summary>
    internal sealed class Writer
    {
        private readonly Dictionary<string, string> _pending = new Dictionary<string, string>();
        private bool _working;
        public volatile string Error;

        public void Save(string path, string text)
        {
            lock (_pending)
            {
                _pending[path] = text;
                if (_working)
                    return;
                _working = true;
            }
            ThreadPool.QueueUserWorkItem(state => Work());
        }

        private void Work()
        {
            while (true)
            {
                KeyValuePair<string, string> job;
                lock (_pending)
                {
                    if (_pending.Count == 0)
                    {
                        _working = false;
                        Monitor.PulseAll(_pending);
                        return;
                    }
                    job = _pending.First();
                    _pending.Remove(job.Key);
                }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(job.Key));
                    string temporary = job.Key + ".tmp";
                    File.WriteAllText(temporary, job.Value, new UTF8Encoding(false));
                    if (File.Exists(job.Key))
                        File.Replace(temporary, job.Key, null);
                    else
                        File.Move(temporary, job.Key);
                }
                catch (Exception e) { Error = e.Message; }
            }
        }

        /// <summary>Waits until everything is on the disk.</summary>
        public void Finish(int milliseconds)
        {
            lock (_pending)
                if (_working)
                    Monitor.Wait(_pending, milliseconds);
        }
    }
}
