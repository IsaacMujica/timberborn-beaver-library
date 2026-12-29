using System;
using System.Collections.Generic;
using System.Text;
namespace BeaverLibrary
{
    // Player-facing job names. Never returns a raw template id: a live template shows its localized
    // LabeledEntitySpec name; a gone one (old town, removed mod) shows the template name humanised.
    public sealed class JobNames
    {
        private readonly Func<string, string> _locKeyFor;   // template name -> DisplayNameLocKey, null when the template is gone
        private readonly Func<string, string> _translate;
        private readonly Dictionary<string, string> _cache = new Dictionary<string, string>(StringComparer.Ordinal);
        public JobNames(Func<string, string> locKeyFor, Func<string, string> translate) { _locKeyFor = locKeyFor; _translate = translate; }
        public string Get(string template)
        {
            if (string.IsNullOrEmpty(template)) return "";
            if (_cache.TryGetValue(template, out var shown)) return shown;
            string key = _locKeyFor?.Invoke(template), text = string.IsNullOrEmpty(key) ? null : _translate?.Invoke(key);
            // A missing loc entry comes back as the key itself; treat that as no name.
            shown = string.IsNullOrWhiteSpace(text) || text == key || text == template ? Humanise(template) : text;
            _cache.Add(template, shown);
            return shown;
        }
        // "HH_RationWorks.IronTeeth" -> "Ration Works"; "LumberMill.Folktails" -> "Lumber Mill".
        public static string Humanise(string template)
        {
            if (string.IsNullOrEmpty(template)) return "";
            string name = template;
            int dot = name.IndexOf('.');
            if (dot > 0) name = name.Substring(0, dot);
            int bar = name.IndexOf('_');
            if (bar > 0 && bar <= 4 && bar < name.Length - 1 && IsPrefix(name, bar)) name = name.Substring(bar + 1);
            var text = new StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; ++i)
            {
                char c = name[i];
                if (c == '_' || c == '-') { if (text.Length > 0 && text[text.Length - 1] != ' ') text.Append(' '); continue; }
                if (i > 0 && text.Length > 0 && text[text.Length - 1] != ' ' && char.IsUpper(c)
                    && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1]) || (i + 1 < name.Length && char.IsUpper(name[i - 1]) && char.IsLower(name[i + 1]))))
                    text.Append(' ');
                text.Append(c);
            }
            string result = text.ToString().Trim();
            return result.Length == 0 ? template : result;
        }
        private static bool IsPrefix(string name, int bar)
        {
            for (int i = 0; i < bar; ++i) if (!char.IsUpper(name[i]) && !char.IsDigit(name[i])) return false;
            return true;
        }
    }
}
