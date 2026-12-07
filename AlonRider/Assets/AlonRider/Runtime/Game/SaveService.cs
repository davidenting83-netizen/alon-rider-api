using System;

namespace AlonRider.Game
{
    /// <summary>
    /// Holds the loaded save and writes it when something changed. Writes are throttled and happen at calm moments:
    /// <see cref="Tick"/> writes at most once per <see cref="MinInterval"/> and only when the rider is not in the air;
    /// <see cref="Flush"/> writes right now (pause, wipeout, game over, app going to the background, quit).
    /// Time is passed in so tests do not need a clock.
    /// </summary>
    public sealed class SaveService
    {
        private readonly SaveStore _store;
        private bool _dirty;
        private double _lastWrite = double.NegativeInfinity;

        public SaveData Data { get; private set; }
        public DecodeStatus LoadStatus { get; private set; }
        public double MinInterval = 1.0;
        public bool IsDirty { get { return _dirty; } }
        public string LastError { get { return _store.LastError; } }

        public SaveService(SaveStore store)
        {
            _store = store;
            Data = new SaveData();
        }

        public void Load()
        {
            DecodeStatus status;
            Data = _store.Load(out status);
            LoadStatus = status;
            _dirty = false;
        }

        public void MarkDirty()
        {
            _dirty = true;
        }

        /// <summary>Writes now if anything changed. Returns true when nothing is left unsaved.</summary>
        public bool Flush(double now)
        {
            if (!_dirty) return true;
            bool ok = _store.Save(Data);
            if (ok) { _dirty = false; _lastWrite = now; }
            else _lastWrite = now;   // do not retry every frame when the disk is full
            return ok;
        }

        /// <summary>Call every frame. Writes when dirty, at a calm moment, at most once per MinInterval.</summary>
        public void Tick(double now, bool calmMoment)
        {
            if (!_dirty || !calmMoment) return;
            if (now - _lastWrite < MinInterval) return;
            Flush(now);
        }
    }
}
