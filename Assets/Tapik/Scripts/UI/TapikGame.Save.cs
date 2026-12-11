// Run persistence: the run in progress survives closing the game or the app.
// Core makes the checkpoint text (Run.Checkpoint, see Core/RunSave.cs); this writes it to
// persistentDataPath/run.sav whenever it changes, deletes it when the run ends, and offers Continue on the menu.
// The write goes to a temp file first, so a crash mid-write never corrupts the save.
using System;
using System.IO;
using Tapik.Core;
using UnityEngine;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        static string SavePath { get { return Path.Combine(Application.persistentDataPath, "run.sav"); } }
        string writtenCheckpoint;
        bool confirmNewRun;

        static bool HasSave { get { try { return File.Exists(SavePath); } catch (Exception) { return false; } } }

        /// <summary>"Kapre · Act 2 · HP 45/80" for the Continue button, or null.</summary>
        static string SaveSummary()
        {
            try
            {
                if (!HasSave) return null;
                var d = Run.Describe(File.ReadAllText(SavePath));
                if (d == null) return null;
                var p = d.Split('|');
                return p[0] + "  ·  Act " + p[1] + "  ·  HP " + p[2];
            }
            catch (Exception) { return null; }
        }

        /// <summary>Called every frame: writes a new checkpoint, or removes the save once the run is over.</summary>
        void SaveWatch()
        {
            if (run == null) return;
            if (run.Screen == Tapik.Core.Screen.GameOver || run.Screen == Tapik.Core.Screen.Victory)
            {
                if (writtenCheckpoint != null || HasSave) { DeleteSave(); writtenCheckpoint = null; }
                return;
            }
            var cp = run.Checkpoint;
            if (cp == null || ReferenceEquals(cp, writtenCheckpoint)) return;
            try
            {
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, cp);
                File.Copy(tmp, SavePath, true);
                File.Delete(tmp);
                writtenCheckpoint = cp;
            }
            catch (Exception e) { Debug.LogWarning("Tapik: could not save the run: " + e.Message); writtenCheckpoint = cp; }
        }

        static void DeleteSave()
        {
            try { if (File.Exists(SavePath)) File.Delete(SavePath); } catch (Exception) { }
        }

        void ContinueRun()
        {
            Run loaded = null;
            try { loaded = Run.Load(File.ReadAllText(SavePath)); } catch (Exception) { }
            if (loaded == null)
            {
                DeleteSave();
                Toast("Hindi mabuksan ang naka-save na takbo. The save could not be read.");
                return;
            }
            run = loaded;
            writtenCheckpoint = run.Checkpoint;
            selectedCard = null; selectedPotion = -1; pileView = null; paused = false; plan.Clear(); confirmNewRun = false;
            TapikAudio.Play("battle", 0.8f, 0.6f);
        }

        void OnApplicationPause(bool pausing) { if (pausing) SaveWatch(); }
        void OnApplicationQuit() { SaveWatch(); }
    }
}
