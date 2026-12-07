using System;

namespace AlonRider.Core
{
    /// <summary>
    /// Growable char buffer for building HUD text without creating strings. Append numbers and cached strings, then hand
    /// <see cref="Chars"/> / <see cref="Length"/> to TMP_Text.SetCharArray. After the first few uses it never allocates
    /// (it only grows when a text is longer than anything seen before).
    /// Read <see cref="Chars"/> fresh every time: growing replaces the array.
    /// </summary>
    public sealed class TextBuffer
    {
        private char[] _chars;
        private int _length;

        public TextBuffer(int capacity = 64)
        {
            _chars = new char[Math.Max(8, capacity)];
        }

        public char[] Chars { get { return _chars; } }
        public int Length { get { return _length; } }

        public TextBuffer Clear()
        {
            _length = 0;
            return this;
        }

        private void Ensure(int extra)
        {
            int need = _length + extra;
            if (need <= _chars.Length) return;
            int size = _chars.Length * 2;
            while (size < need) size *= 2;
            Array.Resize(ref _chars, size);
        }

        public TextBuffer Append(char c)
        {
            Ensure(1);
            _chars[_length++] = c;
            return this;
        }

        public TextBuffer Append(string s)
        {
            if (string.IsNullOrEmpty(s)) return this;
            Ensure(s.Length);
            s.CopyTo(0, _chars, _length, s.Length);
            _length += s.Length;
            return this;
        }

        public TextBuffer Append(TextBuffer other)
        {
            if (other == null || other._length == 0) return this;
            Ensure(other._length);
            Array.Copy(other._chars, 0, _chars, _length, other._length);
            _length += other._length;
            return this;
        }

        /// <summary>Plain integer, e.g. 1234 or -5.</summary>
        public TextBuffer Append(int value)
        {
            return AppendNumber(value, false);
        }

        /// <summary>Integer with a comma every three digits, like the prototype's toLocaleString("en-US"): 1,234,567.</summary>
        public TextBuffer AppendGrouped(int value)
        {
            return AppendNumber(value, true);
        }

        private TextBuffer AppendNumber(int value, bool group)
        {
            long v = value;
            if (v < 0) { Append('-'); v = -v; }
            int digits = 1;
            for (long t = v; t >= 10; t /= 10) digits++;
            int commas = group ? (digits - 1) / 3 : 0;
            int total = digits + commas;
            Ensure(total);
            int pos = _length + total - 1;
            int run = 0;
            for (int i = 0; i < digits; i++)
            {
                if (group && run == 3) { _chars[pos--] = ','; run = 0; }
                _chars[pos--] = (char)('0' + (int)(v % 10));
                v /= 10;
                run++;
            }
            _length += total;
            return this;
        }

        /// <summary>One decimal, rounded half away from zero like JS toFixed(1) on ordinary values: 1.75 gives 1.8.</summary>
        public TextBuffer AppendFixed1(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return Append('0').Append('.').Append('0');
            long tenths = (long)Math.Round((double)value * 10.0, MidpointRounding.AwayFromZero);
            if (tenths < 0) { Append('-'); tenths = -tenths; }
            Append((int)(tenths / 10));
            Append('.');
            Append((char)('0' + (int)(tenths % 10)));
            return this;
        }

        /// <summary>m:ss, like the prototype's fmtT: 75 gives 1:15.</summary>
        public TextBuffer AppendClock(int totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            Append(totalSeconds / 60);
            Append(':');
            int s = totalSeconds % 60;
            Append((char)('0' + s / 10));
            Append((char)('0' + s % 10));
            return this;
        }

        public bool ContentEquals(TextBuffer other)
        {
            if (other == null || other._length != _length) return false;
            for (int i = 0; i < _length; i++) if (_chars[i] != other._chars[i]) return false;
            return true;
        }

        public bool ContentEquals(string s)
        {
            if (s == null) return _length == 0;
            if (s.Length != _length) return false;
            for (int i = 0; i < _length; i++) if (_chars[i] != s[i]) return false;
            return true;
        }

        /// <summary>Allocates. For tests and logs only.</summary>
        public override string ToString()
        {
            return new string(_chars, 0, _length);
        }
    }
}
