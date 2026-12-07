using TMPro;
using UnityEngine;
using AlonRider.Core;
using AlonRider.Game;

namespace AlonRider.UI
{
    /// <summary>
    /// A TMP label that only touches the text when the value changed, and never creates a string while playing:
    /// numbers go through a reusable TextBuffer and SetCharArray. Comparing is cheap (an int or a few chars).
    /// </summary>
    public sealed class CachedLabel
    {
        public readonly TextMeshProUGUI Text;
        private readonly TextBuffer _scratch = new TextBuffer(48);
        private readonly TextBuffer _last = new TextBuffer(48);
        private int _intValue = int.MinValue;
        private int _intAux = int.MinValue;
        private Str _str = (Str)(-1);
        private Color _color = new Color(-1f, -1f, -1f, -1f);
        private bool _active = true;

        public CachedLabel(TextMeshProUGUI text)
        {
            Text = text;
        }

        public GameObject GameObject { get { return Text.gameObject; } }

        public void SetActive(bool on)
        {
            if (_active == on) return;
            _active = on;
            Text.gameObject.SetActive(on);
        }

        public void SetColor(Color c)
        {
            if (c == _color) return;
            _color = c;
            Text.color = c;
        }

        /// <summary>Copies the buffer into the label when its characters differ from what is shown.</summary>
        public void Set(TextBuffer b)
        {
            if (_last.ContentEquals(b)) return;
            _last.Clear().Append(b);
            Text.SetCharArray(b.Chars, 0, b.Length);
        }

        /// <summary>A cached string from the localization table.</summary>
        public void Set(Str id)
        {
            if (_str == id) return;
            _str = id;
            _last.Clear();
            string s = Loc.Get(id);
            _last.Append(s);
            Text.SetCharArray(_last.Chars, 0, _last.Length);
        }

        /// <summary>"Best 1,234" (optional prefix text from the table, optional leading "+"). Rebuilt only when the number changes.</summary>
        public void SetGrouped(int value, Str prefix = Str.None, bool plus = false)
        {
            int aux = (int)prefix + (plus ? 5000 : 0);
            if (_intValue == value && _intAux == aux) return;
            _intValue = value;
            _intAux = aux;
            _scratch.Clear();
            if (prefix != Str.None) _scratch.Append(Loc.Get(prefix)).Append(' ');
            if (plus) _scratch.Append('+');
            _scratch.AppendGrouped(value);
            _last.Clear().Append(_scratch);
            Text.SetCharArray(_scratch.Chars, 0, _scratch.Length);
        }

        /// <summary>"120%".</summary>
        public void SetPercent(int percent)
        {
            if (_intValue == percent && _intAux == -3) return;
            _intValue = percent;
            _intAux = -3;
            _scratch.Clear().Append(percent).Append('%');
            _last.Clear().Append(_scratch);
            Text.SetCharArray(_scratch.Chars, 0, _scratch.Length);
        }

        /// <summary>"x3".</summary>
        public void SetMultiplier(int mult)
        {
            if (_intValue == mult && _intAux == -2) return;
            _intValue = mult;
            _intAux = -2;
            _scratch.Clear().Append('x').Append(mult);
            _last.Clear().Append(_scratch);
            Text.SetCharArray(_scratch.Chars, 0, _scratch.Length);
        }

        /// <summary>"Oras 02:15" (prefix then m:ss, whole seconds only).</summary>
        public void SetClock(int totalSeconds, Str prefix)
        {
            if (_intValue == totalSeconds && _intAux == (int)prefix + 1000) return;
            _intValue = totalSeconds;
            _intAux = (int)prefix + 1000;
            _scratch.Clear();
            if (prefix != Str.None) _scratch.Append(Loc.Get(prefix)).Append(' ');
            _scratch.AppendClock(totalSeconds);
            _last.Clear().Append(_scratch);
            Text.SetCharArray(_scratch.Chars, 0, _scratch.Length);
        }
    }
}
