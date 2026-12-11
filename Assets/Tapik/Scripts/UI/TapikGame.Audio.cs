// Connects the game to TapikAudio: the music mood follows the screen, screen changes get a cue, and changes to
// the run's resources (Barya, relics, cards, HP outside a fight) are heard however they happened.
using System.Linq;
using Tapik.Core;
using UnityEngine;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        Run watchedRun;
        int wBarya, wRelics, wDeck, wHp;

        void UpdateMood()
        {
            if (introPlaying) { TapikAudio.SetMood(AudioMood.Silent); return; }
            if (run == null || run.Screen == Tapik.Core.Screen.CharacterSelect) { TapikAudio.SetMood(AudioMood.Menu); return; }
            switch (run.Screen)
            {
                case Tapik.Core.Screen.Combat:
                    bool boss = run.Combat != null && run.Combat.Alive.Any(e => e.IsBoss);
                    TapikAudio.SetMood(boss ? AudioMood.Boss : AudioMood.Combat); break;
                case Tapik.Core.Screen.Rest: case Tapik.Core.Screen.Merchant: case Tapik.Core.Screen.Sanctuary:
                case Tapik.Core.Screen.Event: case Tapik.Core.Screen.Treasure:
                    TapikAudio.SetMood(AudioMood.Calm); break;
                case Tapik.Core.Screen.GameOver: case Tapik.Core.Screen.Victory:
                    TapikAudio.SetMood(AudioMood.End); break;
                default: TapikAudio.SetMood(AudioMood.Map); break;
            }
        }

        /// <summary>The cue for arriving on a new screen.</summary>
        void ScreenCue(string baseKey)
        {
            if (lastBaseKey == null) return;   // first screen after launch: no cue
            if (baseKey.StartsWith("Combat")) TapikAudio.Play("battle");
            else if (baseKey.StartsWith("Victory")) TapikAudio.Play("victory");
            else if (baseKey.StartsWith("GameOver")) TapikAudio.Play("defeat");
            else TapikAudio.Play("page", 1f, 0.8f);
        }

        void AudioWatch()
        {
            if (run == null) { watchedRun = null; return; }
            if (watchedRun != run)
            {
                watchedRun = run;
                wBarya = run.Barya; wRelics = run.Relics.Count; wDeck = run.Deck.Count; wHp = run.Player.Hp;
                return;
            }
            bool inFight = run.Screen == Tapik.Core.Screen.Combat;
            if (run.Barya > wBarya) TapikAudio.Play("coin");
            if (run.Relics.Count > wRelics) TapikAudio.Play("relic");
            if (run.Deck.Count > wDeck && !inFight) TapikAudio.Play("card_draw", 0.9f);
            if (run.Player.Hp > wHp && !inFight) TapikAudio.Play("heal");
            wBarya = run.Barya; wRelics = run.Relics.Count; wDeck = run.Deck.Count; wHp = run.Player.Hp;
        }
    }
}
