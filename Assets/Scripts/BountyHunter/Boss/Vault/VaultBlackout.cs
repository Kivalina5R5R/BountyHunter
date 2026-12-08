using System;
using System.Collections.Generic;
using Fortal.Displays;
using Fortal.Players;
using TMPro;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // The vault's blackout (boss phase 1, Balance Note v4): the boss cuts the lights first at FirstAt,
    // for Seconds, then every EverySeconds from the last. WarnSeconds before, the wall warns that the
    // lights are about to go (Warned, for the siren). In the dark the floor goes dark (VaultDarkness),
    // light switches glow at switchesShown of their spots picked at random each time (switchSpots,
    // the floor's corners: Balance Note v5) with arrows on the floor from the diamond to
    // them, and the wall says to stand on a switch (the boss cannot be caught till the lights are
    // on). A player standing on a switch for switchHoldSeconds switches it on; with fewer than bothSwitchesFromPlayers players one switch is enough, else all are needed.
    // The lights also come back by themselves after Seconds. Words follow the game's language.
    public sealed class VaultBlackout : MonoBehaviour
    {
        // The dark sheet over the characters (players 20), the arrows over the dark.
        private const int DarkOrder = 24;
        private const int ArrowOrder = 26;
        // The arrows start clear        // The arrows start clear of the diamond and stop short of the switch's ring.
        private const float ArrowClearOfDiamond = 0.7f;

        private const string SoonTitle = "LIGHTS OUT SOON!";
        private const string SoonTitleThai = "ไฟกำลังจะดับ!";
        private const string DarkTitle = "LIGHTS OUT!";
        private const string DarkTitleThai = "ไฟดับ!";
        private const string OneSwitch = "STAND ON A LIGHT SWITCH";
        private const string OneSwitchThai = "เหยียบสวิตช์เพื่อเปิดไฟ";
        private const string AllSwitches = "STAND ON EVERY LIGHT SWITCH";
        private const string AllSwitchesThai = "เหยียบสวิตช์ทุกอันเพื่อเปิดไฟ";
        private const string OneMoreTitle = "ONE MORE SWITCH!";
        private const string OneMoreTitleThai = "อีกสวิตช์เดียว!";
        private const string OneMore = "STAND ON THE OTHER LIGHT SWITCH";
        private const string OneMoreThai = "เหยียบสวิตช์อีกอัน";

        // What the vault sets in the inspector.
        [Serializable]
        public sealed class Settings
        {
            [SerializeField, Min(0f)] private float firstAt = 16f;
            [SerializeField, Min(1f)] private float seconds = 8f;
            [SerializeField, Min(1f)] private float everySeconds = 26f;
            [SerializeField, Min(0f)] private float warnSeconds = 3f;
            // The dark sheet's material (Assets/ART/Vault/VaultDarkness.mat, the Vault Darkness shader).
            [SerializeField] private Material darknessMaterial;
            // Round each player the dark lifts a little (flashlightLift of it), enough to see
            // themselves; round each light switch it lifts fully, out to lampRadius.
            [SerializeField, Min(0.2f)] private float flashlightRadius = 0.9f;
            [SerializeField, Range(0f, 1f)] private float flashlightLift = 0.35f;
            [SerializeField, Min(0.2f)] private float lampRadius = 1.1f;
            [SerializeField, Range(0.5f, 1f)] private float darkAlpha = 0.94f;
            // Where switches may go (Balance Note v5: the floor's 4 corners); each blackout picks
            // switchesShown of them at random, never the same set as the last time when there is another.
            [SerializeField] private Vector2[] switchSpots =
            {
                new Vector2(-4.6f, -1.75f), new Vector2(4.6f, 1.75f), new Vector2(-4.6f, 1.75f), new Vector2(4.6f, -1.75f)
            };
            [SerializeField, Min(1)] private int switchesShown = 2;
            [SerializeField, Min(0.1f)] private float switchRadius = 0.8f;
            [SerializeField, Min(0.1f)] private float switchHoldSeconds = 1f;
            // From this many players on every switch must be on; past the most players (8), so one
            // switch always does.
            [SerializeField, Min(1)] private int bothSwitchesFromPlayers = 9;
            // The switch while it waits in the dark (off), and once a player has switched it on.
            [SerializeField] private Sprite lightSwitch;
            [SerializeField] private Sprite lightSwitchOn;
            [SerializeField, Min(0.1f)] private float switchWidth = 1.2f;
            [SerializeField] private Sprite[] sparkles = new Sprite[0];
            // The wall's banner for the words, and the font for them in Thai.
            [SerializeField] private Sprite hintBanner;
            [SerializeField] private Font thaiFont;
            [SerializeField] private Color arrowColour = new Color(1f, 0.85f, 0.2f, 1f);

            public float FirstAt => firstAt;
            public float Seconds => seconds;
            public float EverySeconds => everySeconds;
            public float WarnSeconds => warnSeconds;
            public Material DarknessMaterial => darknessMaterial;
            public float FlashlightRadius => flashlightRadius;
            public float FlashlightLift => flashlightLift;
            public float LampRadius => lampRadius;
            public float DarkAlpha => darkAlpha;
            public IReadOnlyList<Vector2> SwitchSpots => switchSpots;
            public int SwitchesShown => switchesShown;
            public float SwitchRadius => switchRadius;
            public float SwitchHoldSeconds => switchHoldSeconds;
            public int BothSwitchesFromPlayers => bothSwitchesFromPlayers;
            public Sprite LightSwitch => lightSwitch;
            public Sprite LightSwitchOn => lightSwitchOn;
            public float SwitchWidth => switchWidth;
            public Sprite[] Sparkles => sparkles;
            public Sprite HintBanner => hintBanner;
            public Font ThaiFont => thaiFont;
            public Color ArrowColour => arrowColour;
        }

        // What the wall says now (title and line in each language), so it can change language.
        private readonly struct Words
        {
            public Words(string title, string titleThai, string line, string lineThai)
            {
                Title = title;
                TitleThai = titleThai;
                Line = line;
                LineThai = lineThai;
            }

            public string Title { get; }
            public string TitleThai { get; }
            public string Line { get; }
            public string LineThai { get; }
        }

        private readonly List<FloorSwitch> switches = new List<FloorSwitch>();
        private readonly List<VaultSwitchArrow> arrows = new List<VaultSwitchArrow>();
        private Settings settings;
        private UWBPlayerSpawner players;
        private Sprite ringSprite;
        private Material radialFill;
        private Vector3 diamond;
        private VaultDarkness darkness;
        private VaultLightsHint hint;
        private Words shownWords;
        private bool hintUp;
        private int switchesNeeded;
        // The switch spots (indices, in order) of the last blackout.
        private List<int> lastSwitches = new List<int>();
        private float nextBlackoutAt = float.MaxValue;
        private float lightsBackAt = float.MaxValue;
        private bool warned;

        // Dark now.
        public bool Dark => darkness != null && darkness.Dark;

        // The wall warned that the lights go out soon; the lights went out (false) or came back (true).
        public event Action Warned;
        public event Action<bool> LightsChanged;

        // Over the floor (floorSize across, its middle the diamond) under parent; the words on wall
        // (may be null for none) in font with fontMaterial; the switches' rings drawn from ring with
        // radialFill.
        public static VaultBlackout Create(Transform parent, Settings settings, Vector2 floorSize, Vector3 diamond, UWBPlayerSpawner players,
            RectTransform wall, TMP_FontAsset font, Material fontMaterial, Sprite ring, Material radialFill)
        {
            var holder = new GameObject("Vault Blackout");
            holder.transform.SetParent(parent, false);
            var blackout = holder.AddComponent<VaultBlackout>();
            blackout.settings = settings;
            blackout.players = players;
            blackout.diamond = diamond;
            blackout.ringSprite = ring;
            blackout.radialFill = radialFill;
            blackout.darkness = VaultDarkness.Create(holder.transform, floorSize, DarkOrder, settings.DarknessMaterial, players, settings.FlashlightRadius,
                settings.FlashlightLift, settings.LampRadius, settings.DarkAlpha);
            if (wall != null) blackout.hint = VaultLightsHint.Create(wall, settings.HintBanner, font, fontMaterial, settings.ThaiFont);
            return blackout;
        }

        // The schedule counts from startedAt (when the boss comes in).
        public void StartSchedule(float startedAt)
        {
            nextBlackoutAt = startedAt + settings.FirstAt;
            lightsBackAt = float.MaxValue;
            warned = false;
        }

        // Whether a point on the floor can be seen now (always with the lights on).
        public bool Lit(Vector3 point)
        {
            return darkness == null || darkness.Lit(point);
        }

        // One frame of the vault: warns, cuts the lights, or brings them back when it is time.
        public void Tick()
        {
            if (darkness == null) return;

            if (darkness.Dark)
            {
                if (Time.time >= lightsBackAt) LightsOn(null);
                return;
            }

            if (!warned && Time.time >= nextBlackoutAt - settings.WarnSeconds)
            {
                warned = true;
                ShowHint(new Words(SoonTitle, SoonTitleThai, string.Empty, string.Empty));
                Warned?.Invoke();
                Debug.Log("[BossVault] The lights are about to go out", this);
            }

            if (Time.time >= nextBlackoutAt) LightsOut();
        }

        // The vault is over: the lights come on for good and nothing more is scheduled.
        public void Stop()
        {
            nextBlackoutAt = float.MaxValue;
            if (darkness != null && darkness.Dark) LightsOn(null);
            HideHint();
        }

        private void OnEnable()
        {
            GameLanguage.Changed += OnLanguageChanged;
        }

        private void OnDisable()
        {
            GameLanguage.Changed -= OnLanguageChanged;
        }

        private void OnDestroy()
        {
            // The wall's banner hangs on the wall, not under this.
            if (hint != null) Destroy(hint.gameObject);
        }

        private void LightsOut()
        {
            darkness.SetDark(true);
            lightsBackAt = Time.time + settings.Seconds;
            nextBlackoutAt = Time.time + settings.EverySeconds;
            warned = false;
            PutSwitchesDown();
            LightsChanged?.Invoke(false);
            Debug.Log($"[BossVault] The boss cuts the lights ({switchesNeeded} switch(es) to put them back)", this);
        }

        private void LightsOn(UWBPlayerController byPlayer)
        {
            darkness.SetDark(false);
            darkness.SetLamps(Array.Empty<Vector3>());
            lightsBackAt = float.MaxValue;
            foreach (FloorSwitch lights in switches)
            {
                if (lights == null) continue;
                lights.Triggered -= OnSwitched;
                // One just switched on finishes springing up before it goes.
                lights.Vanish(lights.SecondsLeftSwitching);
            }

            switches.Clear();
            ClearArrows();
            HideHint();
            LightsChanged?.Invoke(true);
            string who = byPlayer != null ? $"Player {byPlayer.PlayerId} puts" : "Back come";
            Debug.Log($"[BossVault] {who} the lights on", this);
        }

        private void PutSwitchesDown()
        {
            var spots = new List<Vector3>();
            List<Vector2> picked = PickSwitchSpots();
            int count = picked.Count;
            switchesNeeded = ActivePlayers() >= settings.BothSwitchesFromPlayers ? count : Mathf.Min(1, count);
            foreach (Vector2 spot in picked)
            {
                var at = new Vector3(spot.x, 0f, spot.y);
                spots.Add(at);
                FloorSwitch lights = FloorSwitch.Create(transform, "Light Switch", at, settings.LightSwitch, settings.SwitchWidth, null, ringSprite, radialFill,
                    Color.white, settings.SwitchRadius, settings.SwitchHoldSeconds, settings.Seconds, players, settings.Sparkles);
                lights.Triggered += OnSwitched;
                switches.Add(lights);
                PointTo(at);
            }

            darkness.SetLamps(spots);
            ShowHint(switchesNeeded > 1
                ? new Words(DarkTitle, DarkTitleThai, AllSwitches, AllSwitchesThai)
                : new Words(DarkTitle, DarkTitleThai, OneSwitch, OneSwitchThai));
        }

        // SwitchesShown of the switch spots at random, not the same set as the last blackout when the
        // spots allow another.
        private List<Vector2> PickSwitchSpots()
        {
            IReadOnlyList<Vector2> all = settings.SwitchSpots;
            int shown = Mathf.Min(settings.SwitchesShown, all.Count);
            var picked = new List<int>();
            for (int tries = 0; tries < 8; tries++)
            {
                picked = RandomIndices(all.Count, shown);
                if (!SameSet(picked, lastSwitches)) break;
            }

            lastSwitches = picked;
            Debug.Log($"[BossVault] Light switches at {string.Join(", ", picked.ConvertAll(index => all[index].ToString("0.0")))}", this);
            return picked.ConvertAll(index => all[index]);
        }

        private static List<int> RandomIndices(int count, int take)
        {
            var indices = new List<int>();
            for (int i = 0; i < count; i++) indices.Add(i);
            for (int i = 0; i < take; i++)
            {
                int swap = UnityEngine.Random.Range(i, count);
                (indices[i], indices[swap]) = (indices[swap], indices[i]);
            }

            indices.RemoveRange(take, count - take);
            indices.Sort();
            return indices;
        }

        private static bool SameSet(List<int> a, List<int> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i]) return false;
            }

            return true;
        }

        // An arrow on the floor from the diamond to the switch at spot.
        private void PointTo(Vector3 spot)
        {
            Vector3 way = spot - diamond;
            way.y = 0f;
            float length = way.magnitude;
            if (length <= ArrowClearOfDiamond + settings.SwitchRadius) return;

            Vector3 along = way / length;
            Vector3 start = diamond + along * ArrowClearOfDiamond;
            Vector3 end = spot - along * settings.SwitchRadius;
            arrows.Add(VaultSwitchArrow.Create(transform, start, end, settings.ArrowColour, ArrowOrder));
        }

        private void ClearArrows()
        {
            foreach (VaultSwitchArrow arrow in arrows)
            {
                if (arrow != null) Destroy(arrow.gameObject);
            }

            arrows.Clear();
        }

        // A switch on rests for the rest of the blackout, so each counts once, and shows it is on.
        private void OnSwitched(FloorSwitch lights, UWBPlayerController player)
        {
            lights.ShowUsed(settings.LightSwitchOn);
            switchesNeeded--;
            if (switchesNeeded <= 0)
            {
                LightsOn(player);
                return;
            }

            ShowHint(new Words(OneMoreTitle, OneMoreTitleThai, OneMore, OneMoreThai));
            Debug.Log($"[BossVault] Player {player?.PlayerId} switches one on, {switchesNeeded} to go", this);
        }

        private void ShowHint(Words words)
        {
            shownWords = words;
            hintUp = true;
            if (hint != null) hint.Show(GameLanguage.Pick(words.Title, words.TitleThai), GameLanguage.Pick(words.Line, words.LineThai));
        }

        private void HideHint()
        {
            hintUp = false;
            if (hint != null) hint.Hide();
        }

        private void OnLanguageChanged()
        {
            if (hintUp) ShowHint(shownWords);
        }

        private int ActivePlayers()
        {
            if (players == null) return 0;

            int count = 0;
            foreach (UWBPlayerController player in players.SpawnedPlayers)
            {
                if (player != null && player.isActiveAndEnabled) count++;
            }

            return count;
        }
    }
}
