using Fortal.Arena;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // How loud the music and the sound effects are while the commander speaks (CommanderVoice moves
    // the two levels down as a line starts and back up to 1 after it). Every music script multiplies
    // its volume by Music and every sound effect by Sfx in place of the launcher's own levels
    // (FortalArenaSettings), so they all dip together. The floor countdown and the character cards'
    // confirm sounds keep FortalArenaSettings.Sfx: the players must always hear the beat.
    public static class VoiceDuck
    {
        private static float musicLevel = 1f;
        private static float sfxLevel = 1f;

        // The launcher's music level, lowered while the commander speaks.
        public static float Music => FortalArenaSettings.Music * musicLevel;

        // The launcher's sound effects level, lowered while the commander speaks.
        public static float Sfx => FortalArenaSettings.Sfx * sfxLevel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            musicLevel = 1f;
            sfxLevel = 1f;
        }

        // music and sfx: 1 is full, 0 silent.
        public static void SetLevels(float music, float sfx)
        {
            musicLevel = Mathf.Clamp01(music);
            sfxLevel = Mathf.Clamp01(sfx);
        }
    }
}
