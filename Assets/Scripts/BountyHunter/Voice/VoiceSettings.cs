using System;
using System.IO;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The commander's tuning numbers, read from Assets/StreamingAssets/VoiceConfig.json when the game
    // starts so they can be changed on site without a new build. A key left out of the file keeps the
    // value below; a missing or broken file keeps them all. Console lines start with [VoiceSettings].
    [Serializable]
    public sealed class VoiceSettings
    {
        private const string FileName = "VoiceConfig.json";

        // How loud the commander is, times the louder of the launcher's music and effects levels.
        [SerializeField] private float voiceVolume = 1f;
        // How far the music and the sound effects dip while he speaks (1 is no dip).
        [SerializeField] private float voiceDuckMusic = 0.4f;
        [SerializeField] private float voiceDuckSfx = 0.5f;
        // How fast they dip and come back up.
        [SerializeField] private float voiceDuckDownSeconds = 0.15f;
        [SerializeField] private float voiceDuckUpSeconds = 0.6f;
        // The dip starts this long before the line, so its first word is not covered.
        [SerializeField] private float voicePreDuckSeconds = 0.25f;
        // After a line said while playing ends, the next one waits at least this long.
        [SerializeField] private float hintGapSeconds = 6f;
        // A line said while playing waits at most this long for him to be free, then is dropped.
        [SerializeField] private float hintWaitSeconds = 3f;
        // The least time between two of the same line (G-03, M-02, X-01).
        [SerializeField] private float wrongCatchCooldown = 20f;
        [SerializeField] private float cuffsSlippingCooldown = 15f;
        [SerializeField] private float bossVanishCooldown = 10f;
        // A-01 is said this often while the intro waits for START.
        [SerializeField] private float introCallSeconds = 30f;
        // R-03 comes this long after the winner's score has landed.
        [SerializeField] private float thanksAfterWinnerSeconds = 5f;

        public float VoiceVolume => Mathf.Max(0f, voiceVolume);
        public float DuckMusic => Mathf.Clamp01(voiceDuckMusic);
        public float DuckSfx => Mathf.Clamp01(voiceDuckSfx);
        public float DuckDownSeconds => Mathf.Max(0.01f, voiceDuckDownSeconds);
        public float DuckUpSeconds => Mathf.Max(0.01f, voiceDuckUpSeconds);
        public float PreDuckSeconds => Mathf.Max(0f, voicePreDuckSeconds);
        public float HintGapSeconds => Mathf.Max(0f, hintGapSeconds);
        public float HintWaitSeconds => Mathf.Max(0f, hintWaitSeconds);
        public float WrongCatchCooldown => Mathf.Max(0f, wrongCatchCooldown);
        public float CuffsSlippingCooldown => Mathf.Max(0f, cuffsSlippingCooldown);
        public float BossVanishCooldown => Mathf.Max(0f, bossVanishCooldown);
        public float IntroCallSeconds => Mathf.Max(1f, introCallSeconds);
        public float ThanksAfterWinnerSeconds => Mathf.Max(0f, thanksAfterWinnerSeconds);

        public static VoiceSettings Load()
        {
            var settings = new VoiceSettings();
            string path = Path.Combine(Application.streamingAssetsPath, FileName);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[VoiceSettings] {path} not found; using the built-in values");
                return settings;
            }

            try
            {
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path), settings);
                Debug.Log($"[VoiceSettings] Loaded {path}");
            }
            catch (Exception fault)
            {
                Debug.LogWarning($"[VoiceSettings] {path} could not be read ({fault.Message}); using the built-in values");
            }

            return settings;
        }
    }
}
