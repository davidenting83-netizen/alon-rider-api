using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using AlonRider.Game;

namespace AlonRider.Tests
{
    /// <summary>Save data: codec (versions, corruption) and store (kill in the middle of a write).</summary>
    public sealed class SaveTests
    {
        private string _dir;
        private string _file;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "alonrider_save_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _file = Path.Combine(_dir, SaveStore.FileName);
        }

        [TearDown]
        public void TearDown()
        {
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (Exception) { }
        }

        private static SaveData Sample(int best, int counter)
        {
            var d = new SaveData();
            d.bestScore = best;
            d.saveCounter = counter;
            d.LastMode = GameMode.Score;
            d.SetFlag(TutorialFlags.Controls);
            d.settings.camera = 2;
            d.settings.sensitivity = 1.3f;
            d.settings.haptics = false;
            d.settings.Stance = Stance.Goofy;
            d.settings.QualityChoice = QualityChoice.High;
            d.settings.soundOn = false;
            return d;
        }

        // ------------------------------------------------------------ codec
        [Test]
        public void Round_trip_keeps_every_field()
        {
            string json = SaveCodec.Encode(Sample(12345, 7));
            DecodeStatus st;
            SaveData d = SaveCodec.Decode(json, out st);
            Assert.AreEqual(DecodeStatus.Ok, st);
            Assert.AreEqual(12345, d.bestScore);
            Assert.AreEqual(7, d.saveCounter);
            Assert.AreEqual(GameMode.Score, d.LastMode);
            Assert.IsTrue(d.HasFlag(TutorialFlags.Controls));
            Assert.IsFalse(d.HasFlag(TutorialFlags.ScoreTip));
            Assert.AreEqual(2, d.settings.camera);
            Assert.AreEqual(1.3f, d.settings.sensitivity, 1e-6f);
            Assert.IsFalse(d.settings.haptics);
            Assert.IsFalse(d.settings.soundOn);
            Assert.AreEqual(Stance.Goofy, d.settings.Stance);
            Assert.AreEqual(QualityChoice.High, d.settings.QualityChoice);
            Assert.IsTrue(d.settings.assist);
        }

        [Test]
        public void Empty_text_is_a_first_run_with_defaults()
        {
            DecodeStatus st;
            SaveData d = SaveCodec.Decode("", out st);
            Assert.AreEqual(DecodeStatus.Empty, st);
            Assert.AreEqual(0, d.bestScore);
            Assert.AreEqual(GameMode.Chill, d.LastMode);
            Assert.IsNotNull(SaveCodec.Decode(null, out st));
        }

        [TestCase("garbage")]
        [TestCase("{")]
        [TestCase("{\"magic\":\"ALONRIDER\",\"version\":1,\"bestScore\":12")]       // cut off in the middle
        [TestCase("{}")]
        [TestCase("{\"magic\":\"SOMETHINGELSE\",\"version\":1,\"bestScore\":99}")]
        [TestCase("[1,2,3]")]
        [TestCase("\u0000\u0000\u0000\u0000")]
        public void Damaged_text_gives_defaults_and_never_throws(string text)
        {
            DecodeStatus st = DecodeStatus.Ok;
            SaveData d = null;
            Assert.DoesNotThrow(() => d = SaveCodec.Decode(text, out st));
            Assert.IsNotNull(d);
            Assert.AreNotEqual(DecodeStatus.Ok, st);
            Assert.AreEqual(0, d.bestScore, "a foreign or damaged file must not leak values");
        }

        [Test]
        public void Truncating_a_real_file_at_every_length_never_throws_or_returns_garbage()
        {
            string json = SaveCodec.Encode(Sample(4000, 3));
            for (int len = 0; len < json.Length; len++)
            {
                DecodeStatus st;
                SaveData d = null;
                string part = json.Substring(0, len);
                Assert.DoesNotThrow(() => d = SaveCodec.Decode(part, out st), "length " + len);
                Assert.IsNotNull(d);
            }
        }

        [Test]
        public void Values_out_of_range_are_repaired()
        {
            string json = "{\"magic\":\"ALONRIDER\",\"version\":1,\"saveCounter\":-4,\"bestScore\":-50,\"lastMode\":9,\"tutorialFlags\":-1," +
                          "\"settings\":{\"camera\":9,\"assist\":true,\"sensitivity\":99,\"haptics\":true,\"quality\":42,\"stance\":-3,\"soundOn\":true}}";
            DecodeStatus st;
            SaveData d = SaveCodec.Decode(json, out st);
            Assert.AreEqual(DecodeStatus.Ok, st);
            Assert.AreEqual(0, d.bestScore);
            Assert.AreEqual(GameMode.Chill, d.LastMode);
            Assert.AreEqual(0, d.saveCounter);
            Assert.AreEqual(0, d.settings.camera);
            Assert.AreEqual(1f, d.settings.sensitivity, 1e-6f);
            Assert.AreEqual(QualityChoice.Auto, d.settings.QualityChoice);
            Assert.AreEqual(Stance.Regular, d.settings.Stance);
        }

        [Test]
        public void A_newer_file_is_read_but_flagged_and_an_older_one_is_migrated()
        {
            DecodeStatus st;
            SaveData d = SaveCodec.Decode("{\"magic\":\"ALONRIDER\",\"version\":99,\"bestScore\":555,\"somethingNew\":1}", out st);
            Assert.AreEqual(DecodeStatus.FromFuture, st);
            Assert.AreEqual(555, d.bestScore);

            d = SaveCodec.Decode("{\"magic\":\"ALONRIDER\",\"version\":0,\"bestScore\":321}", out st);
            Assert.AreEqual(DecodeStatus.Migrated, st);
            Assert.AreEqual(321, d.bestScore);
            Assert.AreEqual(SaveData.CurrentVersion, d.version);
        }

        // ------------------------------------------------------------ store
        [Test]
        public void First_load_with_no_file_gives_defaults()
        {
            var store = new SaveStore(_file);
            DecodeStatus st;
            SaveData d = store.Load(out st);
            Assert.AreEqual(DecodeStatus.Empty, st);
            Assert.AreEqual(0, d.bestScore);
        }

        [Test]
        public void Save_then_load_in_a_new_store_object_is_the_kill_and_restart_case()
        {
            var a = new SaveStore(_file);
            var data = Sample(2222, 0);
            Assert.IsTrue(a.Save(data));
            Assert.IsTrue(File.Exists(_file));
            Assert.IsFalse(File.Exists(_file + ".tmp"), "the temporary file is gone after a normal write");

            var b = new SaveStore(_file);          // "the app was killed; a new process starts"
            DecodeStatus st;
            SaveData back = b.Load(out st);
            Assert.AreEqual(DecodeStatus.Ok, st);
            Assert.AreEqual(2222, back.bestScore);
            Assert.AreEqual(GameMode.Score, back.LastMode);
            Assert.AreEqual(Stance.Goofy, back.settings.Stance);
        }

        [Test]
        public void Second_write_keeps_the_previous_good_copy_as_bak()
        {
            var store = new SaveStore(_file);
            var d = Sample(100, 0);
            store.Save(d);
            d.bestScore = 200;
            store.Save(d);
            Assert.IsTrue(File.Exists(_file + ".bak"));
            DecodeStatus st;
            Assert.AreEqual(200, new SaveStore(_file).Load(out st).bestScore);
            Assert.AreEqual(100, SaveCodec.Decode(File.ReadAllText(_file + ".bak"), out st).bestScore);
        }

        [Test]
        public void Killed_after_the_tmp_was_written_but_before_the_swap_the_newer_data_wins()
        {
            var store = new SaveStore(_file);
            var d = Sample(100, 0);
            store.Save(d);                                  // main: counter 1
            var newer = Sample(777, 5);                     // a complete tmp with a higher counter
            File.WriteAllText(_file + ".tmp", SaveCodec.Encode(newer));
            DecodeStatus st;
            Assert.AreEqual(777, new SaveStore(_file).Load(out st).bestScore);
        }

        [Test]
        public void Killed_in_the_middle_of_writing_the_tmp_the_old_main_is_used()
        {
            var store = new SaveStore(_file);
            var d = Sample(100, 0);
            store.Save(d);
            string full = SaveCodec.Encode(Sample(999, 9));
            File.WriteAllText(_file + ".tmp", full.Substring(0, full.Length / 2));
            DecodeStatus st;
            Assert.AreEqual(100, new SaveStore(_file).Load(out st).bestScore);
        }

        [Test]
        public void Killed_between_the_steps_of_the_fallback_swap_nothing_is_lost()
        {
            // state of the copy/delete/move fallback after "delete main": only .bak (old) and .tmp (new) exist
            var store = new SaveStore(_file);
            var d = Sample(100, 0);
            store.Save(d);
            string oldText = File.ReadAllText(_file);
            File.Delete(_file);
            File.WriteAllText(_file + ".bak", oldText);
            File.WriteAllText(_file + ".tmp", SaveCodec.Encode(Sample(300, 4)));
            DecodeStatus st;
            Assert.AreEqual(300, new SaveStore(_file).Load(out st).bestScore);
            File.Delete(_file + ".tmp");
            Assert.AreEqual(100, new SaveStore(_file).Load(out st).bestScore, "and without the tmp the previous copy still loads");
        }

        [Test]
        public void Damaged_main_falls_back_to_bak_and_is_moved_aside()
        {
            var store = new SaveStore(_file);
            var d = Sample(100, 0);
            store.Save(d);
            d.bestScore = 200;
            store.Save(d);                                  // main 200, bak 100
            File.WriteAllText(_file, "{ this is not a save file");
            var fresh = new SaveStore(_file);
            DecodeStatus st;
            SaveData back = fresh.Load(out st);
            Assert.AreEqual(DecodeStatus.Corrupt, st);
            Assert.AreEqual(100, back.bestScore);
            Assert.IsTrue(File.Exists(_file + ".corrupt"), "the damaged file is kept for debugging");
            Assert.IsFalse(File.Exists(_file));
        }

        [Test]
        public void Everything_damaged_gives_defaults_without_throwing()
        {
            File.WriteAllText(_file, "xxx");
            File.WriteAllText(_file + ".bak", "yyy");
            File.WriteAllText(_file + ".tmp", "zzz");
            DecodeStatus st;
            SaveData d = null;
            Assert.DoesNotThrow(() => d = new SaveStore(_file).Load(out st));
            Assert.AreEqual(0, d.bestScore);
        }

        [Test]
        public void Counter_grows_with_every_write_and_DeleteAll_clears_the_files()
        {
            var store = new SaveStore(_file);
            var d = Sample(1, 0);
            store.Save(d); store.Save(d); store.Save(d);
            Assert.AreEqual(3, d.saveCounter);
            store.DeleteAll();
            Assert.IsFalse(File.Exists(_file));
            Assert.IsFalse(File.Exists(_file + ".bak"));
        }

        [Test]
        public void Write_to_an_impossible_path_returns_false_and_does_not_throw()
        {
            string blocker = Path.Combine(_dir, "blocker");
            File.WriteAllText(blocker, "a file where a folder is needed");
            var store = new SaveStore(Path.Combine(blocker, "sub", SaveStore.FileName));
            bool ok = true;
            Assert.DoesNotThrow(() => ok = store.Save(new SaveData()));
            Assert.IsFalse(ok);
            Assert.IsNotNull(store.LastError);
        }

        // ------------------------------------------------------------ service
        [Test]
        public void Service_writes_only_when_dirty_calm_and_not_more_than_once_per_interval()
        {
            var svc = new SaveService(new SaveStore(_file));
            svc.Load();
            svc.Tick(10.0, true);
            Assert.IsFalse(File.Exists(_file), "nothing changed: no write");

            svc.Data.bestScore = 50; svc.MarkDirty();
            svc.Tick(10.0, false);
            Assert.IsFalse(File.Exists(_file), "not a calm moment");
            svc.Tick(10.0, true);
            Assert.IsTrue(File.Exists(_file));
            Assert.IsFalse(svc.IsDirty);

            svc.Data.bestScore = 60; svc.MarkDirty();
            svc.Tick(10.4, true);
            Assert.IsTrue(svc.IsDirty, "inside the minimum interval");
            svc.Tick(11.1, true);
            Assert.IsFalse(svc.IsDirty);

            svc.Data.bestScore = 70; svc.MarkDirty();
            Assert.IsTrue(svc.Flush(11.2), "Flush ignores the interval");
            DecodeStatus st;
            Assert.AreEqual(70, new SaveStore(_file).Load(out st).bestScore);
        }
    }
}
