using System;
using System.IO;

namespace AlonRider.Game
{
    /// <summary>
    /// The save file on disk, safe against being killed in the middle of a write.
    /// Files next to each other: <c>save.json</c> (current), <c>save.json.tmp</c> (being written), <c>save.json.bak</c> (previous good copy).
    /// A write goes to .tmp first, then replaces the main file; the old main file is kept as .bak.
    /// A load reads all three, ignores the ones that do not decode, and uses the one with the highest saveCounter,
    /// so every crash window gives either the new or the previous data, never a half file.
    /// </summary>
    public sealed class SaveStore
    {
        public const string FileName = "alonrider_save.json";

        private readonly string _path;
        private readonly string _tmp;
        private readonly string _bak;

        /// <summary>Last problem seen (a message for the log), or null.</summary>
        public string LastError { get; private set; }

        public SaveStore(string path)
        {
            _path = path;
            _tmp = path + ".tmp";
            _bak = path + ".bak";
        }

        public string Path { get { return _path; } }

        public static string DefaultPath(string persistentDataPath)
        {
            return System.IO.Path.Combine(persistentDataPath, FileName);
        }

        /// <summary>Never throws, never returns null. First run and total corruption give defaults.</summary>
        public SaveData Load(out DecodeStatus mainStatus)
        {
            LastError = null;
            DecodeStatus sMain, sTmp, sBak;
            SaveData dMain = ReadOne(_path, out sMain);
            SaveData dTmp = ReadOne(_tmp, out sTmp);
            SaveData dBak = ReadOne(_bak, out sBak);
            mainStatus = sMain;

            SaveData best = null;
            Consider(ref best, dMain, sMain);
            Consider(ref best, dTmp, sTmp);
            Consider(ref best, dBak, sBak);

            if (sMain == DecodeStatus.Corrupt) QuarantineMain();
            return best ?? new SaveData();
        }

        private static void Consider(ref SaveData best, SaveData candidate, DecodeStatus status)
        {
            if (status != DecodeStatus.Ok && status != DecodeStatus.Migrated && status != DecodeStatus.FromFuture) return;
            if (best == null || candidate.saveCounter > best.saveCounter) best = candidate;
        }

        private SaveData ReadOne(string file, out DecodeStatus status)
        {
            string text = null;
            try
            {
                if (File.Exists(file)) text = File.ReadAllText(file);
            }
            catch (Exception e)
            {
                LastError = "read " + file + ": " + e.Message;
            }
            return SaveCodec.Decode(text, out status);
        }

        /// <summary>A main file that cannot be read is moved aside (kept for debugging) so the next save does not overwrite the evidence.</summary>
        private void QuarantineMain()
        {
            try
            {
                string bad = _path + ".corrupt";
                if (File.Exists(bad)) File.Delete(bad);
                File.Move(_path, bad);
            }
            catch (Exception e)
            {
                LastError = "quarantine: " + e.Message;
            }
        }

        /// <summary>Writes the data (saveCounter is increased). Returns false when the disk refused; the game keeps going.</summary>
        public bool Save(SaveData data)
        {
            try
            {
                data.saveCounter++;
                string text = SaveCodec.Encode(data);
                string dir = System.IO.Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                File.WriteAllText(_tmp, text);

                if (File.Exists(_path))
                {
                    try
                    {
                        File.Replace(_tmp, _path, _bak);   // atomic swap, old main becomes .bak
                        return true;
                    }
                    catch (Exception)
                    {
                        // some file systems do not support Replace: do it in steps. The .tmp stays complete until the very end,
                        // and Load prefers the highest counter, so a kill between the steps loses nothing.
                        File.Copy(_path, _bak, true);
                        File.Delete(_path);
                        File.Move(_tmp, _path);
                        return true;
                    }
                }

                File.Move(_tmp, _path);
                return true;
            }
            catch (Exception e)
            {
                LastError = "write: " + e.Message;
                return false;
            }
        }

        /// <summary>Removes every file of this save (Editor menu "Delete Save Data", and tests).</summary>
        public void DeleteAll()
        {
            TryDelete(_path);
            TryDelete(_tmp);
            TryDelete(_bak);
            TryDelete(_path + ".corrupt");
        }

        private static void TryDelete(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); } catch (Exception) { }
        }
    }
}
