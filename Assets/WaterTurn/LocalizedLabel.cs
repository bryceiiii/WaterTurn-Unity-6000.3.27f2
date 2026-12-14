using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    // Keep the original copy on the label so paused and hidden panels can switch in place.
    public sealed class LocalizedLabel : MonoBehaviour
    {
        const string Preference = "WaterTurn.English";
        static bool? english;
        static readonly Dictionary<string, string> words = new Dictionary<string, string>();
        static readonly List<(Regex pattern, string format)> templates = new List<(Regex, string)>();
        static readonly List<string> fragments = new List<string>();
        Text label;
        string source;

        internal static bool English => english ??= PlayerPrefs.GetInt(Preference, 0) == 1;

        public static void Toggle()
        {
            english = !English;
            PlayerPrefs.SetInt(Preference, English ? 1 : 0);
            PlayerPrefs.Save();
            foreach (var item in FindObjectsByType<LocalizedLabel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (item.label != null) item.label.text = Translate(item.source);
        }

        static bool NeedsTranslation(string value)
        {
            if (value == "English") return true;
            if (value != null)
                foreach (char c in value)
                    if (c >= '\u4e00' && c <= '\u9fff') return true;
            return false;
        }

        public static void Set(Text target, string value)
        {
            if (Application.isPlaying)
            {
                if (!target.TryGetComponent(out LocalizedLabel binding) && NeedsTranslation(value))
                    binding = target.gameObject.AddComponent<LocalizedLabel>();
                if (binding != null)
                {
                    binding.label = target;
                    binding.source = value;
                    value = Translate(value);
                }
            }
            target.text = value;
        }

        static void Load()
        {
            foreach (string row in Resources.Load<TextAsset>("English").text.Split('\n'))
            {
                var pair = row.TrimEnd('\r').Replace("\\n", "\n").Split('\t');
                if (pair.Length != 2) continue;
                if (pair[0].Contains("{0}"))
                {
                    string pattern = Regex.Replace(Regex.Escape(pair[0]), @"\\\{\d}", "(.+?)");
                    templates.Add((new Regex("^" + pattern + "$"), pair[1]));
                }
                else
                {
                    words[pair[0]] = pair[1].Replace("\\s", " ").Replace("\\0", "");
                    if (pair[0] != "English") fragments.Add(pair[0]);
                }
            }
            fragments.Sort((a, b) => b.Length.CompareTo(a.Length));
        }

        public static string Translate(string value)
        {
            if (!NeedsTranslation(value) || !English) return value;
            if (words.Count == 0) Load();
            if (words.TryGetValue(value, out string result)) return result;

            foreach (var template in templates)
            {
                var match = template.pattern.Match(value);
                if (!match.Success) continue;
                var args = new object[match.Groups.Count - 1];
                for (int i = 0; i < args.Length; i++)
                    args[i] = Translate(match.Groups[i + 1].Value);
                return string.Format(template.format, args);
            }

            // Composed labels include level numbers, key glyphs and rich-text tags.
            foreach (string key in fragments)
                if (value.Contains(key)) value = value.Replace(key, words[key]);
            return value.Replace("：", ": ");
        }
    }
}
