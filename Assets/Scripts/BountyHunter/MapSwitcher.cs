using System;
using System.Collections;
using Fortal.Displays;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BountyHunter.Thieves
{
    // Switches between maps with the N key: each map has its own floor painting, hiding spot art
    // (bushes, bins, ...) and the bits thrown out when a thief dives in (leaves, trash). A switch
    // lays out new hiding spots and starts the next stage from round 1 (BountyRounds). The first map is applied before anything spawns, so it decides what Play starts with.
    // The stage's clock running out (StageTimer.TimeUp) moves on to the next map the same way, and N
    // or the clock running out on the last map, once the game is under way, ends the game and brings
    // up the result screen. A map can have a mini game after it (Interlude After, a StageInterlude):
    // the screen fades to black, the floor is cleared (BountyRounds.ClearFloor) and the stage's
    // pieces in hideDuringInterlude are put away, the mini game plays, and after another fade the
    // next map starts. N goes straight to the next map, passing over the mini game (and cuts short
    // one that is playing); M jumps straight to the next mini game.
    // The finale (the boss chase) plays the same way once the last map is done, but on that map's
    // floor with the stage's pieces left up (the score tags count along), and the result follows it.
    // With a boss transition set, the stage freezes the moment it ends (its clock, thieves and
    // passers-by stop where they are) and the wall plays the boss cut-in instead of the fade.
    // A mini game or the finale that faults is logged and wound up, so the game goes on instead of
    // staying dark; N and M wait while one is going in or out, until the next stage is in sight.
    [DefaultExecutionOrder(-100)]
    public sealed class MapSwitcher : MonoBehaviour
    {
        [Serializable]
        private sealed class MapTheme
        {
            [SerializeField] private string name = "Map";
            [SerializeField] private Texture2D floor;
            [SerializeField] private Sprite[] hidingSpots;
            // Random turn of each hiding spot either way: 180 for top-down bushes, small for upright bins.
            [SerializeField, Range(0f, 180f)] private float maxTiltDegrees = 180f;
            // Size as a multiple of the player width on the art's narrowest side, picked in this range.
            [SerializeField] private Vector2 sizeVsPlayer = new Vector2(1.15f, 2.3f);
            // Thrown out when a thief dives in or runs out; leave empty for none.
            [SerializeField] private Sprite[] burstSprites;
            // Spots on this map no hiding spot may cover (the market's police cars): x, world z and
            // the radius kept clear.
            [SerializeField] private Vector3[] keepClear;
            // Played once this map's stage is over, before the next map; leave empty for none.
            [SerializeField] private StageInterlude interludeAfter;

            public string Name => name;
            public Texture2D Floor => floor;
            public Sprite[] HidingSpots => hidingSpots;
            public float MaxTiltDegrees => maxTiltDegrees;
            public Vector2 SizeVsPlayer => sizeVsPlayer;
            public Sprite[] BurstSprites => burstSprites;
            public Vector3[] KeepClear => keepClear;
            public StageInterlude InterludeAfter => interludeAfter;
        }

        [SerializeField] private RawImage floorImage;
        [SerializeField] private BushScatter hidingSpots;
        [SerializeField] private ThiefSpawner thieves;
        // Puts up the posters, spawns their thieves and restarts the timer for every new stage.
        [SerializeField] private BountyRounds rounds;
        // Ends the game when N is pressed on the last map.
        [SerializeField] private ResultSequence result;
        // Each stage lasts as long as its clock; when it runs out the next map starts.
        [SerializeField] private StageTimer timer;
        [SerializeField] private MapTheme[] maps;

        [Header("Mini games between maps")]
        [SerializeField] private FadeCurtain curtain;
        // Put away while a mini game plays (the hiding spots, the game wall with its posters and dogs),
        // back on before the next map fades in.
        [SerializeField] private GameObject[] hideDuringInterlude;
        [SerializeField, Min(0f)] private float fadeOutSeconds = 0.45f;
        [SerializeField, Min(0f)] private float fadeInSeconds = 0.6f;
        // Played after the last map, before the result; leave empty to go straight to the result.
        [SerializeField] private StageInterlude finale;
        // The cut-in on the wall into the finale (the floor fades dark under it); leave empty to
        // fade into the finale like a mini game.
        [SerializeField] private BossTransition bossTransition;

        private int current;
        private bool finalePlayed;
        private StageInterlude playing;
        // True while the stage is frozen under the boss cut-in.
        private bool frozen;
        // From the start of the way into a mini game or the finale until the stage after it is in
        // sight: N and M do nothing then (no second switch or mini game on top of this one).
        private bool transitioning;
        // Whether what is playing has begun; N before that is kept for when it does.
        private bool begun;
        private bool skipOnBegin;
        // Set when a guarded run (Guarded) faulted.
        private bool faulted;

        // Which map is on now (0 first), and when the game moves on to another one.
        public int CurrentMap => current;
        public event Action<int> MapSwitched;

        // A mini game was set up behind its cut-in (its name is on the wall), just before it plays.
        public event Action<StageInterlude> InterludeBegun;
        // A mini game between maps is on, from its way in until it has paid out; not the finale.
        public bool MiniGamePlaying => playing != null && playing != finale;

        private void Awake()
        {
            if (maps == null || maps.Length == 0) return;
            Apply(maps[0]);
        }

        private void Start()
        {
            if (timer != null) timer.TimeUp += OnTimeUp;
            if (result != null) result.GameEnded += OnGameEnded;
        }

        private void OnDestroy()
        {
            if (timer != null) timer.TimeUp -= OnTimeUp;
            if (result != null) result.GameEnded -= OnGameEnded;
            Unfreeze();
        }

        // The game ended some other way (R) while the finale plays: it winds up at once.
        private void OnGameEnded()
        {
            if (playing != null && playing == finale) finale.Skip();
        }

        private void Update()
        {
            if (Keyboard.current == null) return;
            if (Keyboard.current.mKey.wasPressedThisFrame) JumpToInterlude();
            if (Keyboard.current.nKey.wasPressedThisFrame) SkipAhead();
        }

        // N, and the admin menu's NEXT: on to the next map, or the next step of the mini game or the
        // finale that is playing.
        public void SkipAhead()
        {
            if (playing != null) SkipPlayingStep();
            else if (!transitioning) Advance(false);
        }

        // N while a mini game or the finale is on: on to its next step, or, before it has begun (on
        // its way in), as soon as it begins.
        private void SkipPlayingStep()
        {
            if (!begun)
            {
                skipOnBegin = true;
                return;
            }

            try
            {
                playing.SkipStep();
            }
            catch (Exception fault)
            {
                Debug.LogException(fault, this);
            }
        }

        // M, for trying the game out: ends the stage now and plays the next mini game, from this map
        // or the first later map that has one, then carries on from the map after it as usual.
        // Only once the game is under way (the clock lives on the game wall), never during the intro.
        // The admin menu's MINI GAME NOW calls it too.
        public void JumpToInterlude()
        {
            if (playing != null || transitioning || (result != null && result.Ended) || maps == null) return;
            if (timer != null && !timer.isActiveAndEnabled) return;

            for (int map = current; map < maps.Length - 1; map++)
            {
                if (maps[map].InterludeAfter == null) continue;

                if (map != current)
                {
                    current = map;
                    Apply(maps[map]);
                }

                Debug.Log($"[MapSwitcher] M: straight to {maps[map].InterludeAfter.name}", this);
                StartCoroutine(PlayThenSwitch(maps[map].InterludeAfter));
                return;
            }

            Debug.Log("[MapSwitcher] M: no mini game left to jump to", this);
        }

        private void OnTimeUp()
        {
            Advance(true);
        }

        // The next map, after the current map's mini game when withInterlude; the finale or the
        // result once the last map is done.
        private void Advance(bool withInterlude)
        {
            if (playing != null || transitioning || (result != null && result.Ended)) return;
            bool lastMap = maps == null || maps.Length < 2 || current == maps.Length - 1;
            if (lastMap && finale != null && !finalePlayed && GameUnderWay())
            {
                StartCoroutine(PlayFinale());
                return;
            }

            if (lastMap && result != null && result.TryEndGame()) return;
            if (maps == null || maps.Length < 2) return;

            StageInterlude interlude = withInterlude ? maps[current].InterludeAfter : null;
            if (interlude != null)
            {
                StartCoroutine(PlayThenSwitch(interlude));
                return;
            }

            current = (current + 1) % maps.Length;
            SwitchTo(maps[current]);
            // A straight switch has no transition to wait for.
            if (rounds != null) rounds.Reveal();
        }

        // The mini game after the current map, between two fades, then the next map.
        private IEnumerator PlayThenSwitch(StageInterlude interlude)
        {
            transitioning = true;
            bool started = false;
            yield return Enter(interlude, ok => started = ok);
            // One that failed to set up is not run (it could wait for ever); it is wound up at once.
            if (started) yield return Guarded(interlude.Run());

            // Back to the stage while the screen is covered (by the mini game's own way out, or dark):
            // its pieces come back on first, so the mini game can hand them what it settled (the
            // money won) as it ends.
            WallTransition way = interlude.ExitTransition;
            if (way != null && way.WipesOver && interlude.WallPanel != null)
            {
                yield return WipeOff(interlude, way);
                transitioning = false;
                yield break;
            }

            if (way != null)
            {
                Coroutine floorDark = curtain != null ? StartCoroutine(curtain.CloseFloor(fadeOutSeconds)) : null;
                yield return way.Close();
                if (floorDark != null) yield return floorDark;
            }
            else if (curtain != null)
            {
                yield return curtain.Close(fadeOutSeconds);
            }

            SetStagePieces(true);
            EndSafely(interlude);
            playing = null;
            current = (current + 1) % maps.Length;
            SwitchTo(maps[current]);
            if (way != null)
            {
                // The floor stays dark until the way out has shown the new map on the wall.
                yield return way.Open();
                if (curtain != null) yield return curtain.OpenFloor(fadeInSeconds);
            }
            else if (curtain != null)
            {
                yield return curtain.Open(fadeInSeconds);
            }

            if (rounds != null) rounds.Reveal();
            transitioning = false;
        }

        // The way out starts wiping the mini game's wall panel off at once, the stage's wall pieces
        // showing behind it; the floor keeps the mini game's look as it fades dark over the first half
        // of the wipe, and only then do the stage's floor pieces come back with the next map. Once the
        // wipe is done the mini game ends (handing over what it settled) and the floor comes back.
        private IEnumerator WipeOff(StageInterlude interlude, WallTransition way)
        {
            Transform wall = interlude.WallPanel.parent;
            SetStagePieces(true, piece => wall != null && piece.transform.IsChildOf(wall));
            Coroutine wipe = StartCoroutine(way.Wipe(interlude.WallPanel));
            float floorDark = way.WipeSeconds > 0f ? way.WipeSeconds * 0.5f : fadeOutSeconds;
            if (curtain != null) yield return curtain.CloseFloor(floorDark);
            SetStagePieces(true);
            current = (current + 1) % maps.Length;
            SwitchTo(maps[current]);
            yield return wipe;
            EndSafely(interlude);
            playing = null;

            if (curtain != null) yield return curtain.OpenFloor(fadeInSeconds);
            if (rounds != null) rounds.Reveal();
        }

        // The game is past the intro (the clock lives on the game wall).
        private bool GameUnderWay()
        {
            return timer == null || timer.isActiveAndEnabled;
        }

        // The finale, faded or cut in, then the result.
        private IEnumerator PlayFinale()
        {
            playing = finale;
            finalePlayed = true;
            begun = false;
            skipOnBegin = false;
            transitioning = true;
            bool cutIn = bossTransition != null && bossTransition.IsSetUp;
            if (cutIn) yield return CoverWithCutIn();
            else if (curtain != null) yield return curtain.Close(fadeOutSeconds);

            if (timer != null) timer.Stop();
            if (rounds != null) rounds.ClearFloor();
            // The stage is gone from the floor, so nothing is left to act; time runs again for the chase.
            Unfreeze();
            // Ended some other way (R) on the way in: the finale is not played at all.
            if (GameEndedMeanwhile())
            {
                yield return GiveUpFinale(cutIn);
                yield break;
            }

            // A fault setting it up must not leave the screen dark: it is logged and the game goes on.
            yield return Guarded(finale.Prepare());
            if (GameEndedMeanwhile())
            {
                yield return GiveUpFinale(cutIn);
                yield break;
            }

            bool started = TryBegin(finale);
            Debug.Log($"[MapSwitcher] {finale.name} plays", this);

            if (cutIn)
            {
                if (curtain != null) StartCoroutine(curtain.OpenFloor(fadeInSeconds));
                yield return bossTransition.Close();
            }
            else if (curtain != null)
            {
                yield return curtain.Open(fadeInSeconds);
            }

            if (started) yield return Guarded(finale.Run());
            playing = null;
            // The finale is wound up in the dark before the result comes up, so putting the stage's
            // floor and pieces back cannot show over the result. Ended some other way (R) meanwhile,
            // the result is already up and keeps the screen.
            if (!GameEndedMeanwhile() && curtain != null && !curtain.IsClosed) yield return curtain.Close(fadeOutSeconds);
            EndSafely(finale);
            // Whatever froze the game for a film is over.
            Time.timeScale = 1f;
            transitioning = false;
            if (result != null && !result.TryEndGame()) result.KeepResultLook();
        }

        private bool GameEndedMeanwhile()
        {
            return result != null && result.Ended;
        }

        // The game ended (R) before the finale began: the cut-in leaves the result in sight and the
        // finale's preparation is undone.
        private IEnumerator GiveUpFinale(bool cutIn)
        {
            Unfreeze();
            if (cutIn) yield return bossTransition.Close();
            EndSafely(finale);
            playing = null;
            transitioning = false;
            if (result != null) result.KeepResultLook();
        }

        // Begins interlude, keeping a fault from stopping the game; true when it began. An N pressed
        // on its way in is passed on now.
        private bool TryBegin(StageInterlude interlude)
        {
            begun = true;
            try
            {
                interlude.Begin();
                if (skipOnBegin) interlude.SkipStep();
                return true;
            }
            catch (Exception fault)
            {
                Debug.LogException(fault, this);
                return false;
            }
            finally
            {
                skipOnBegin = false;
            }
        }

        private void EndSafely(StageInterlude interlude)
        {
            try
            {
                interlude.End();
            }
            catch (Exception fault)
            {
                Debug.LogException(fault, this);
            }
        }

        // Runs routine (and every routine it waits on) as it is, but a fault anywhere in it is logged
        // and ends the whole of it as if it had finished; faulted tells afterwards.
        private IEnumerator Guarded(IEnumerator routine)
        {
            faulted = false;
            yield return Steps(routine);
        }

        private IEnumerator Steps(IEnumerator routine)
        {
            while (true)
            {
                bool more;
                try
                {
                    more = routine.MoveNext();
                }
                catch (Exception fault)
                {
                    Debug.LogException(fault, this);
                    faulted = true;
                    more = false;
                }

                if (!more) yield break;

                if (routine.Current is IEnumerator inner)
                {
                    yield return Steps(inner);
                    if (faulted) yield break;
                }
                else
                {
                    yield return routine.Current;
                }
            }
        }

        // Freezes the stage where it is and plays the boss cut-in on the wall until it covers it, the
        // floor fading dark meanwhile.
        private IEnumerator CoverWithCutIn()
        {
            if (timer != null) timer.Stop();
            Time.timeScale = 0f;
            frozen = true;
            Coroutine floorDark = curtain != null ? StartCoroutine(curtain.CloseFloor(fadeOutSeconds)) : null;
            yield return bossTransition.Open();
            if (floorDark != null) yield return floorDark;
        }

        private void Unfreeze()
        {
            if (!frozen) return;

            Time.timeScale = 1f;
            frozen = false;
        }

        // Fades out of the stage (its clock stopped, its floor cleared and its pieces put away) into
        // the mini game.
        // Into a mini game: its cut-in covers the wall (the floor fading dark under it) or the screen
        // fades to black, the stage is cleared and the mini game set up out of sight, then the cut-in
        // goes back out (the floor coming back in step) or the screen fades in.
        private IEnumerator Enter(StageInterlude interlude, Action<bool> started)
        {
            playing = interlude;
            begun = false;
            skipOnBegin = false;

            WallTransition way = interlude.EntryTransition;
            if (way != null)
            {
                Coroutine floorDark = curtain != null ? StartCoroutine(curtain.CloseFloor(fadeOutSeconds)) : null;
                yield return way.Close();
                if (floorDark != null) yield return floorDark;
            }
            else if (curtain != null)
            {
                yield return curtain.Close(fadeOutSeconds);
            }

            if (timer != null) timer.Stop();
            if (rounds != null) rounds.ClearFloor();
            SetStagePieces(false);
            yield return Guarded(interlude.Prepare());
            bool begunOk = TryBegin(interlude);
            started(begunOk);
            if (begunOk) InterludeBegun?.Invoke(interlude);
            Debug.Log($"[MapSwitcher] {interlude.name} plays", this);

            if (way != null)
            {
                yield return way.Hold();
                if (curtain != null) StartCoroutine(curtain.OpenFloor(fadeInSeconds));
                yield return way.Open();
            }
            else if (curtain != null)
            {
                yield return curtain.Open(fadeInSeconds);
            }
        }

        // Shows or hides the stage's pieces, or only those which picks.
        private void SetStagePieces(bool shown, Func<GameObject, bool> which = null)
        {
            if (hideDuringInterlude == null) return;
            foreach (GameObject piece in hideDuringInterlude)
            {
                if (piece != null && (which == null || which(piece))) piece.SetActive(shown);
            }
        }

        private void SwitchTo(MapTheme map)
        {
            if (thieves != null) thieves.RemoveThieves();
            Apply(map);
            if (hidingSpots != null) hidingSpots.Scatter();
            if (rounds != null) rounds.StartStage(current + 1);
            MapSwitched?.Invoke(current);
            Debug.Log($"[MapSwitcher] Switched to {map.Name}", this);
        }

        private void Apply(MapTheme map)
        {
            if (floorImage != null && map.Floor != null)
            {
                floorImage.texture = map.Floor;
                AspectRatioFitter fitter = floorImage.GetComponent<AspectRatioFitter>();
                if (fitter != null) fitter.aspectRatio = (float)map.Floor.width / map.Floor.height;
            }

            if (hidingSpots != null)
            {
                hidingSpots.UseSprites(map.HidingSpots, map.MaxTiltDegrees, map.SizeVsPlayer);
                hidingSpots.UseKeepClear(map.KeepClear);
            }

            if (thieves != null) thieves.UseBurstSprites(map.BurstSprites);
        }
    }
}
