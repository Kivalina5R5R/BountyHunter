using System.Collections.Generic;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // Decides whether a line said while the game plays (G, P, M, X-01, X-02, X-05) may play now, so
    // the commander helps all game long without chattering: each line can have a most-times and a
    // least time since it was last said, and after any of these lines ends the next waits
    // hintGapSeconds. Should he be speaking, the line waits up to hintWaitSeconds (only the newest
    // waits) and is dropped after that. Reset clears it all for a new game; ResetStage only the
    // counts kept per stage. Call Update every frame. Every drop is logged with why.
    public sealed class CommanderHints : System.IDisposable
    {
        // maxCount 0 is no limit; perStage counts afresh each stage.
        private readonly struct Rule
        {
            public Rule(float cooldown, int maxCount, bool perStage)
            {
                Cooldown = cooldown;
                MaxCount = maxCount;
                PerStage = perStage;
            }

            public float Cooldown { get; }
            public int MaxCount { get; }
            public bool PerStage { get; }
        }

        private readonly CommanderVoice voice;
        private readonly VoiceSettings settings;
        private readonly Dictionary<CommanderLine, Rule> rules = new Dictionary<CommanderLine, Rule>();
        private readonly Dictionary<CommanderLine, float> lastSaidAt = new Dictionary<CommanderLine, float>();
        private readonly Dictionary<CommanderLine, int> timesSaid = new Dictionary<CommanderLine, int>();
        private readonly HashSet<CommanderLine> said = new HashSet<CommanderLine>();
        private float lastHintEndedAt = float.NegativeInfinity;
        private bool hasPending;
        private CommanderLine pending;
        private float pendingUntil;

        // voice plays the lines and settings gives the gaps and the cooldowns.
        public CommanderHints(CommanderVoice voice, VoiceSettings settings)
        {
            this.voice = voice;
            this.settings = settings;
            rules[CommanderLine.G01] = new Rule(0f, 1, false);
            rules[CommanderLine.G02] = new Rule(0f, 1, true);
            rules[CommanderLine.G03] = new Rule(settings.WrongCatchCooldown, 0, false);
            rules[CommanderLine.P01] = new Rule(0f, 1, false);
            rules[CommanderLine.M01] = new Rule(0f, 1, false);
            rules[CommanderLine.M02] = new Rule(settings.CuffsSlippingCooldown, 0, false);
            rules[CommanderLine.X01] = new Rule(settings.BossVanishCooldown, 0, false);
            voice.Finished += OnFinished;
        }

        public void Dispose()
        {
            voice.Finished -= OnFinished;
        }

        // A new game: every count, cooldown and the gap start over.
        public void Reset()
        {
            lastSaidAt.Clear();
            timesSaid.Clear();
            lastHintEndedAt = float.NegativeInfinity;
            DropPending();
        }

        // A new stage: the lines counted per stage may be said again.
        public void ResetStage()
        {
            foreach (KeyValuePair<CommanderLine, Rule> rule in rules)
            {
                if (rule.Value.PerStage) timesSaid.Remove(rule.Key);
            }
        }

        // Something that must be heard is coming (a rule card): a waiting line is let go.
        public void DropPending()
        {
            hasPending = false;
        }

        public void TrySay(CommanderLine line)
        {
            if (!Allowed(line, out string reason))
            {
                voice.LogSkip(line, reason);
                return;
            }

            if (voice.TrySayNow(line))
            {
                Mark(line);
                return;
            }

            if (hasPending) voice.LogSkip(pending, $"replaced by {line.Code()}");
            hasPending = true;
            pending = line;
            pendingUntil = Time.unscaledTime + settings.HintWaitSeconds;
        }

        public void Update()
        {
            if (!hasPending) return;

            if (Time.unscaledTime > pendingUntil)
            {
                hasPending = false;
                voice.LogSkip(pending, "busy-timeout");
                return;
            }

            if (!Allowed(pending, out _) || !voice.TrySayNow(pending)) return;

            hasPending = false;
            Mark(pending);
        }

        private bool Allowed(CommanderLine line, out string reason)
        {
            float now = Time.unscaledTime;
            if (rules.TryGetValue(line, out Rule rule))
            {
                timesSaid.TryGetValue(line, out int count);
                if (rule.MaxCount > 0 && count >= rule.MaxCount)
                {
                    reason = "max";
                    return false;
                }

                if (lastSaidAt.TryGetValue(line, out float at) && now - at < rule.Cooldown)
                {
                    reason = "cooldown";
                    return false;
                }
            }

            if (now - lastHintEndedAt < settings.HintGapSeconds)
            {
                reason = "gap";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private void Mark(CommanderLine line)
        {
            lastSaidAt[line] = Time.unscaledTime;
            timesSaid.TryGetValue(line, out int count);
            timesSaid[line] = count + 1;
            said.Add(line);
        }

        private void OnFinished(CommanderLine line)
        {
            if (!said.Remove(line)) return;

            lastHintEndedAt = Time.unscaledTime;
        }
    }
}
