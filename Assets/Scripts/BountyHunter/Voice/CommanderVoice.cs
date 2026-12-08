using System;
using System.Collections.Generic;
using Fortal.Arena;
using Fortal.Displays;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The one place the commander's radio lines are played: on an AudioSource of its own (2D, never
    // shared with the sound effects), one line at a time, in the game's language (GameLanguage).
    // Say queues a line that must be heard (the rule cards, the end of a part, the result);
    // TrySayNow plays one only when he is free and reports whether it did. While a line plays the
    // music and the sound effects dip (VoiceDuck): the dip starts voicePreDuckSeconds before the
    // line, falls fast and comes back slowly, all on unscaled time as the rule cards stop the clock.
    // The radio crackle is already in the recordings. CommanderVoiceAutoWire fills in the clips.
    // Console lines start with [CommanderVoice].
    public sealed class CommanderVoice : MonoBehaviour
    {
        [Serializable]
        private sealed class LineClips
        {
            [SerializeField] private CommanderLine line;
            [SerializeField] private AudioClip thai;
            [SerializeField] private AudioClip english;

            public CommanderLine Line => line;

            public AudioClip Clip => GameLanguage.IsThai && thai != null ? thai : english != null ? english : thai;
        }

        [SerializeField] private LineClips[] lines = Array.Empty<LineClips>();

        private readonly Queue<CommanderLine> queued = new Queue<CommanderLine>();
        private AudioSource source;
        private VoiceSettings settings;
        private float duckLevel;
        private bool speaking;
        private CommanderLine current;
        private float currentEndsAt;

        // Raised as a line has finished playing.
        public event Action<CommanderLine> Finished;

        public VoiceSettings Settings => settings;

        // True while a line plays, is about to (the dip before it), or more wait their turn.
        public bool IsBusy => speaking || queued.Count > 0;

        private void Awake()
        {
            settings = VoiceSettings.Load();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
        }

        private void OnDisable()
        {
            if (source != null) source.Stop();
            queued.Clear();
            speaking = false;
            duckLevel = 0f;
            VoiceDuck.SetLevels(1f, 1f);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (speaking && now >= currentEndsAt) EndLine();
            if (!speaking && queued.Count > 0) Play(queued.Dequeue());

            if (speaking) source.volume = Volume();
            UpdateDuck();
        }

        // Plays line after any before it. The same line already playing or waiting is not added again.
        public void Say(CommanderLine line)
        {
            if ((speaking && current == line) || queued.Contains(line))
            {
                LogSkip(line, "already playing or queued");
                return;
            }

            if (!speaking && queued.Count == 0) Play(line);
            else queued.Enqueue(line);
        }

        // Plays line only when nothing is playing or waiting; true when it started.
        public bool TrySayNow(CommanderLine line)
        {
            if (IsBusy) return false;

            return Play(line);
        }

        // Writes a skipped line to the console with why, so a session's Player.log shows every line.
        public void LogSkip(CommanderLine line, string reason)
        {
            Debug.Log($"[CommanderVoice] skip {line.Code()}: {reason}", this);
        }

        private bool Play(CommanderLine line)
        {
            AudioClip clip = ClipOf(line);
            if (clip == null)
            {
                LogSkip(line, "no recording");
                return false;
            }

            current = line;
            speaking = true;
            float lead = settings.PreDuckSeconds;
            currentEndsAt = Time.unscaledTime + lead + clip.length;
            source.clip = clip;
            source.volume = Volume();
            source.PlayDelayed(lead);
            Debug.Log($"[CommanderVoice] {line.Code()} ({clip.name})", this);
            return true;
        }

        private void EndLine()
        {
            speaking = false;
            Finished?.Invoke(current);
        }

        private AudioClip ClipOf(CommanderLine line)
        {
            foreach (LineClips clips in lines)
            {
                if (clips != null && clips.Line == line) return clips.Clip;
            }

            return null;
        }

        // Turning the launcher's effects down does not lose him: he follows the louder of the two.
        private float Volume()
        {
            return settings.VoiceVolume * Mathf.Max(FortalArenaSettings.Sfx, FortalArenaSettings.Music);
        }

        // 0 is no dip, 1 the full dip; it falls over voiceDuckDownSeconds and recovers over voiceDuckUpSeconds.
        private void UpdateDuck()
        {
            float target = IsBusy ? 1f : 0f;
            float seconds = target > duckLevel ? settings.DuckDownSeconds : settings.DuckUpSeconds;
            duckLevel = Mathf.MoveTowards(duckLevel, target, Time.unscaledDeltaTime / seconds);
            VoiceDuck.SetLevels(Mathf.Lerp(1f, settings.DuckMusic, duckLevel), Mathf.Lerp(1f, settings.DuckSfx, duckLevel));
        }
    }
}
