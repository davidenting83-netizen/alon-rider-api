using System;
using UnityEngine;

namespace AlonRider.Game
{
    public enum DecodeStatus
    {
        /// <summary>Valid file of the current version.</summary>
        Ok,
        /// <summary>No text at all (first run).</summary>
        Empty,
        /// <summary>Not JSON, cut off, or not our file. The data returned is a fresh default.</summary>
        Corrupt,
        /// <summary>Older version: upgraded in memory.</summary>
        Migrated,
        /// <summary>Written by a newer build of the game. Values we know are used; the file is not rewritten until the next save.</summary>
        FromFuture
    }

    /// <summary>Text to SaveData and back, with versioning. No file access here (see SaveStore), so every corruption case is testable.</summary>
    public static class SaveCodec
    {
        [Serializable]
        private sealed class Probe
        {
            public string magic;
            public int version;
        }

        public static string Encode(SaveData data)
        {
            if (data == null) data = new SaveData();
            data.magic = SaveData.Magic;
            data.version = SaveData.CurrentVersion;
            data.Sanitize();
            return JsonUtility.ToJson(data, false);
        }

        /// <summary>Never throws and never returns null: on any problem the result is a fresh default with status Corrupt.</summary>
        public static SaveData Decode(string json, out DecodeStatus status)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                status = DecodeStatus.Empty;
                return new SaveData();
            }

            Probe probe;
            try
            {
                json = json.Trim();
                if (json[0] != '{' || json[json.Length - 1] != '}') throw new FormatException("not a JSON object");
                probe = JsonUtility.FromJson<Probe>(json);
            }
            catch (Exception)
            {
                status = DecodeStatus.Corrupt;
                return new SaveData();
            }

            if (probe == null || probe.magic != SaveData.Magic)
            {
                status = DecodeStatus.Corrupt;
                return new SaveData();
            }

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception)
            {
                status = DecodeStatus.Corrupt;
                return new SaveData();
            }
            if (data == null)
            {
                status = DecodeStatus.Corrupt;
                return new SaveData();
            }

            bool hasMusicKey = json.IndexOf("\"musicOn\"", StringComparison.Ordinal) >= 0;
            if (!hasMusicKey && data.settings != null) data.settings.musicOn = true;

            if (probe.version > SaveData.CurrentVersion)
            {
                data.Sanitize();
                status = DecodeStatus.FromFuture;
                return data;
            }

            if (probe.version < SaveData.CurrentVersion)
            {
                // version 0 or a missing/zero version field: unknown layout from before versioning. Nothing to carry except the best score.
                data = Migrate(data, probe.version);
                data.Sanitize();
                status = DecodeStatus.Migrated;
                return data;
            }

            data.Sanitize();
            status = DecodeStatus.Ok;
            return data;
        }

        /// <summary>
        /// One step per version, oldest first. There is only version 1 today, so this only normalises ancient files.
        /// When version 2 exists: add "if (from &lt; 2) { ...upgrade fields... }" here and bump SaveData.CurrentVersion.
        /// </summary>
        private static SaveData Migrate(SaveData data, int from)
        {
            data.version = SaveData.CurrentVersion;
            return data;
        }
    }
}
