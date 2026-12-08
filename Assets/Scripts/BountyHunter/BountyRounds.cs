using System.Collections;
using System.Collections.Generic;
using Fortal.Players;
using TMPro;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // Keeps the thieves of a stage coming for as long as its clock runs (StageTimer; when it runs out
    // MapSwitcher moves on to the next map). There is always one thief fewer out than there are
    // players (between fewestThieves and mostThieves), each with its WANTED poster. The player who
    // catches a thief earns the bounty on its poster and the poster is stamped CAUGHT and torn down;
    // newPosterDelay later a new poster goes up in its place with a thief of its own, without waiting
    // for the others to be caught. In the clock's last seconds (StageTimer.WarningSeconds) no more come.
    // The quicker the catches, the more thieves: a catch within fastCatchSeconds of the last one (or
    // of the stage's start) brings one thief more onto the floor, up to the players plus
    // surgeOverPlayers (mostSurging at most, mostThieves on a full floor of fullFloorPlayers); a
    // slower catch takes one back off, down to the stage's opening count (one thief fewer than there
    // are players, between fewestThieves and mostThieves).
    // From the first catch of stage 1 on the thieves drop bombs (BombSquad): a bombed player loses a random fine in bombPenalty
    // (or what they have) and the thief's bounty goes up by the same. Passers-by (NpcCrowd, the sloth)
    // stroll the floor all the while; a player who grabs one pays npcFine (or what they
    // have). On the market (PoliceCuffs) a reached thief is handcuffed instead, and its bounty is
    // paid once it is led to a police car. A thief that stays free grows its bounty by escapeRaise
    // every escapeRaiseSeconds (not while it is being led in handcuffs), on every map.
    // MapSwitcher starts each new stage.
    // Console lines start with [BountyRounds].
    [DefaultExecutionOrder(20)]
    public sealed class BountyRounds : MonoBehaviour
    {
        [SerializeField] private ThiefSpawner spawner;
        [SerializeField] private WantedBoard board;
        [SerializeField] private StageTimer timer;
        [SerializeField] private PlayerScoreTag[] scoreTags;
        [SerializeField] private BombSquad bombs;
        [SerializeField] private NpcCrowd npcs;
        // The market's handcuffs (stage 3): there a thief counts once it is led to a police car, not
        // when it is reached; may be empty.
        [SerializeField] private PoliceCuffs cuffs;
        // The rest before each stage, its rules on the wall while the clock waits and no thief is out;
        // may be empty, for no rest.
        [SerializeField] private WallTutorial tutorial;
        // Handing a thief over at a police car pays deliveryBonus on top of its bounty; handing two or
        // more over at once multiplies the lot by severalAtOnce. Still being led when the clock runs
        // out pays strandedShare of the bounty and no bonus.
        [SerializeField, Min(0)] private int deliveryBonus = 5;
        [SerializeField, Min(1f)] private float severalAtOnce = 1.5f;
        [SerializeField, Range(0f, 1f)] private float strandedShare = 0.5f;
        // What grabbing a passer-by costs, shown at the player's feet like a bomb's fine.
        [SerializeField, Min(0)] private int npcFine = 5;
        // Inclusive range of the random fine for being caught in a blast.
        [SerializeField] private Vector2Int bombPenalty = new Vector2Int(5, 10);
        // The "-7$" shown on the floor at a bombed player's feet.
        [SerializeField] private string damageFormat = "-{0}$";
        [SerializeField] private Color damageColor = new Color(1f, 0.22f, 0.16f, 1f);
        [SerializeField] private TMP_FontAsset damageFont;
        // An outlined material of damageFont keeps the number readable on the busy floor.
        [SerializeField] private Material damageMaterial;
        // How many thieves are out: the players in play less thievesShort, kept in this range.
        [SerializeField, Min(0)] private int thievesShort = 1;
        [SerializeField, Min(1)] private int fewestThieves = 1;
        [SerializeField, Min(1)] private int mostThieves = 6;
        // Catching quickly brings more (see above): the catch window, how many more than the players
        // there may then be and the most that makes, and how many players make a full floor.
        [SerializeField, Min(1f)] private float fastCatchSeconds = 10f;
        [SerializeField, Min(0)] private int surgeOverPlayers = 2;
        [SerializeField, Min(1)] private int mostSurging = 5;
        [SerializeField, Min(1)] private int fullFloorPlayers = 6;

        // Big groups (Balance Note v5) have their own thief counts instead of the rule above: for exactly
        // this many players, the thieves a stage starts with and the most quick catches bring. Past the
        // last entry, the last entry's counts.
        [SerializeField] private GroupThieves[] bigGroups = { new GroupThieves(7, 5, 6), new GroupThieves(8, 6, 7) };

        // From this many players on the passers-by are fewer (NpcCrowd), as the thieves fill the floor.
        [SerializeField, Min(1)] private int crowdPlayers = 5;
        // From this many players on they are fewer still (NpcCrowd.BigGroup).
        [SerializeField, Min(1)] private int bigGroupPlayers = 7;
        // The posters go up this long after the stage title has finished rolling to the new number.
        [SerializeField, Min(0f)] private float postersAfterTitle = 0.2f;
        // Each thief comes out of hiding (or walks onto the floor) this long after its poster starts going up.
        [SerializeField, Min(0f)] private float thiefAfterPoster = 0.5f;
        // A caught thief's poster is replaced this long after the catch, once it has been stamped and
        // torn down; the new thief is out of hiding or over the edge by newThiefWithin after the catch.
        [SerializeField, Min(0f)] private float newPosterDelay = 0.5f;
        [SerializeField, Min(0f)] private float newThiefWithin = 1.5f;
        // A thief still free after every escapeRaiseSeconds has its bounty raised by escapeRaise.
        [SerializeField, Min(1f)] private float escapeRaiseSeconds = 10f;
        [SerializeField, Min(0)] private int escapeRaise = 2;

        private readonly Dictionary<ThiefController, WantedPoster> wanted = new Dictionary<ThiefController, WantedPoster>();
        // How long each wanted thief has been free since its bounty last went up.
        private readonly Dictionary<ThiefController, float> freeFor = new Dictionary<ThiefController, float>();
        // Caught thieves' posters, and when each is replaced by a new one.
        private readonly List<Gap> gaps = new List<Gap>();
        // Thieves each player (by number) caught this stage, for the log.
        private readonly Dictionary<int, int> stageCatches = new Dictionary<int, int>();
        // Thieves out over the stage's opening count for quick catches, and when the last catch was.
        private int surge;
        private float lastCatchAt;

        private int stage = 1;
        // The stage's clock and thieves are on (after its rest, until it is cleared or another starts).
        private bool running;
        private bool bombsArmed;
        // Set by IntroSequence: nothing starts until it calls Begin.
        private bool waitingForIntro;
        // Set once the game is over: no more thieves, catches or fines.
        private bool stopped;
        // The rest before the stage now starting, until its thieves come.
        private Coroutine briefing;
        // Set once the transition into the stage has finished (Reveal), so the rest starts with the
        // stage in sight rather than under the transition.
        private bool revealed;
        // The most the rest waits for Reveal, should a way into a stage never call it.
        private const float MostRevealWaitSeconds = 8f;

        // A big group's thieves: for this many players, how many a stage starts with and the most there may be.
        [System.Serializable]
        private struct GroupThieves
        {
            [SerializeField, Min(1)] private int players;
            [SerializeField, Min(1)] private int opening;
            [SerializeField, Min(1)] private int most;

            public GroupThieves(int players, int opening, int most)
            {
                this.players = players;
                this.opening = opening;
                this.most = most;
            }

            public int Players => players;
            public int Opening => opening;
            public int Most => Mathf.Max(most, opening);
        }

        // A caught thief's poster whose place on the wall is kept for the next one.
        private readonly struct Gap
        {
            public Gap(WantedPoster poster, float fillAt)
            {
                Poster = poster;
                FillAt = fillAt;
            }

            public WantedPoster Poster { get; }
            public float FillAt { get; }
        }

        // A new stage (map) starting, with its number (1 first).
        public event System.Action<int> StageStarted;
        // The thieves, bombs and passers-by taken off the floor (a new stage's rest, a mini game, the
        // finale or the end).
        public event System.Action FloorCleared;
        // A player was paid for this many thieves (caught, or handed over at a police car), for the
        // result's tie-break.
        public event System.Action<UWBPlayerController, int> ThievesCaught;

        private void Start()
        {
            if (spawner != null) spawner.ThiefCaught += OnThiefCaught;
            if (bombs != null) bombs.PlayerBombed += OnPlayerBombed;
            if (npcs != null) npcs.NpcBumped += OnNpcBumped;
            if (cuffs != null)
            {
                cuffs.Delivered += OnDelivered;
                cuffs.Stranded += OnStranded;
            }

            if (!running && briefing == null && !waitingForIntro)
            {
                // Started without the intro (and its transition), so the stage is already in sight.
                StartStage(stage);
                Reveal();
            }
        }

        private void Update()
        {
            if (stopped || !running) return;

            RaiseBounties();
            KeepThievesComing();
        }

        // Every thief still free long enough is worth more.
        private void RaiseBounties()
        {
            if (escapeRaise <= 0) return;

            foreach (KeyValuePair<ThiefController, WantedPoster> pair in wanted)
            {
                ThiefController thief = pair.Key;
                if (thief == null || thief.IsCuffed || thief.State == ThiefState.Caught) continue;

                freeFor.TryGetValue(thief, out float seconds);
                seconds += Time.deltaTime;
                if (seconds >= escapeRaiseSeconds)
                {
                    seconds -= escapeRaiseSeconds;
                    pair.Value.RaiseBounty(escapeRaise);
                }

                freeFor[thief] = seconds;
            }
        }

        // Puts a new poster (and its thief) in the place of each caught one whose time has come, and
        // more at the end of the row when players have joined since or a quick catch wants one more;
        // those wait until no caught poster is still falling, so the row never shifts under it and the
        // new ones go up together, one after the other.

        private void KeepThievesComing()
        {
            if (board == null || spawner == null) return;

            bool late = timer != null && timer.Remaining <= timer.WarningSeconds;
            for (int i = gaps.Count - 1; i >= 0; i--)
            {
                Gap gap = gaps[i];
                if (Time.time < gap.FillAt) continue;

                gaps.RemoveAt(i);
                WantedPoster next = !late && wanted.Count < ThievesWanted ? board.Replace(gap.Poster) : null;
                if (next != null) SendNext(next);
                else board.CloseUp(gap.Poster);
            }

            int missing = ThievesWanted - wanted.Count - gaps.Count;
            if (late || missing <= 0 || gaps.Count > 0 || board.TearingDown) return;

            foreach (WantedPoster poster in board.AddPosters(missing, board.PinStagger)) SendNext(poster);

        }

        private void SendNext(WantedPoster poster)
        {
            float outWithin = Mathf.Max(thiefAfterPoster, newThiefWithin - newPosterDelay);
            wanted[spawner.SpawnThief(poster.Thief, thiefAfterPoster, outWithin)] = poster;
            Debug.Log($"[BountyRounds] Stage {stage}: a new {poster.Thief.TypeName}, {wanted.Count} wanted", this);
        }

        // Keeps the first stage from starting until Begin; called by the intro before Start.
        public void WaitForIntro()
        {
            waitingForIntro = true;
        }

        // Starts the first stage once the intro is over.
        public void Begin()
        {
            if (!waitingForIntro) return;

            waitingForIntro = false;
            StartStage(stage);
        }

        private void OnDestroy()
        {
            if (spawner != null) spawner.ThiefCaught -= OnThiefCaught;
            if (bombs != null) bombs.PlayerBombed -= OnPlayerBombed;
            if (npcs != null) npcs.NpcBumped -= OnNpcBumped;
            if (cuffs == null) return;

            cuffs.Delivered -= OnDelivered;
            cuffs.Stranded -= OnStranded;
        }

        // Starts the stage over, with everything of the last one off the floor.
        public void StartStage(int stageNumber)
        {
            if (stopped) return;

            // A map switch during the intro only picks the stage the game will start on.
            if (waitingForIntro)
            {
                stage = stageNumber;
                return;
            }

            // Straight from another stage (N, with no mini game between) its things are still out: the
            // pickups, cars, mud, bombs, posters and passers-by go before this stage's rest, not after it.
            ClearFloor();
            stage = stageNumber;
            revealed = false;
            briefing = StartCoroutine(BriefThenStart());
        }

        // The transition into the stage has finished and the stage is in sight: its rest can begin.
        public void Reveal()
        {
            revealed = true;
        }

        // The stage's rules on the wall for the rest (once the stage is in sight), then its thieves.
        private IEnumerator BriefThenStart()
        {
            float giveUp = Time.unscaledTime + MostRevealWaitSeconds;
            while (!revealed && !stopped && Time.unscaledTime < giveUp) yield return null;

            if (tutorial != null)
            {
                if (timer != null) timer.ShowStage(stage);
                yield return tutorial.Brief(TutorialPage.StagePart(stage), () => stopped);
            }

            briefing = null;
            if (stopped) yield break;

            StartThieves();
            StageStarted?.Invoke(stage);
        }

        private void StopBriefing()
        {
            if (briefing == null) return;

            StopCoroutine(briefing);
            briefing = null;
            if (tutorial != null) tutorial.Clear();
        }

        // Ends the game: the thieves and bombs go and nothing starts again.
        public void Stop()
        {
            if (stopped) return;

            stopped = true;
            ClearFloor();
            Debug.Log("[BountyRounds] Game over", this);
        }

        // Takes the thieves, bombs and passers-by off the floor and the posters off the wall, and sends
        // no more, for a mini game between stages; the next StartStage brings it all back.
        public void ClearFloor()
        {
            EndThieves();
            StopBriefing();
            if (board != null) board.TakeDownNow();
            if (spawner != null) spawner.RemoveThieves();
            if (bombs != null)
            {
                bombs.ClearBombs();
                bombs.SetArmed(false);
            }

            if (npcs != null) npcs.Clear();
            FloorCleared?.Invoke();
        }

        private void EndThieves()
        {
            if (running) LogStage();
            running = false;
            gaps.Clear();
            wanted.Clear();
            freeFor.Clear();
        }

        // For the playtest numbers: who caught how many, and when the stage ended.
        private void LogStage()
        {
            var caught = new List<string>();
            foreach (KeyValuePair<int, int> pair in stageCatches) caught.Add($"player {pair.Key}: {pair.Value}");
            string each = caught.Count > 0 ? string.Join(", ", caught) : "none";
            Debug.Log($"[BountyRounds] Stage {stage} over at {Time.realtimeSinceStartup:0.0}s, {PlayersInPlay} players, thieves caught: {each}", this);
        }

        private void StartThieves()
        {
            running = true;
            stageCatches.Clear();
            surge = 0;
            lastCatchAt = Time.time;
            if (spawner != null) spawner.RemoveThieves();
            if (bombs != null) bombs.ClearBombs();
            // Stage 1 has no bombs until its first catch, as a warm-up.
            ArmBombs(stage > 1);
            if (timer != null) timer.StartStage(stage);
            if (npcs != null)
            {
                npcs.Crowded = PlayersInPlay >= crowdPlayers;
                npcs.BigGroup = PlayersInPlay >= bigGroupPlayers;
            }

            if (board == null || spawner == null)
            {
                if (npcs != null) npcs.Begin();
                return;
            }

            float postersDelay = timer != null ? timer.TitleRollSeconds + postersAfterTitle : 0f;
            IReadOnlyList<WantedPoster> posters = board.PutUp(ThievesWanted, postersDelay);
            for (int i = 0; i < posters.Count; i++)
            {
                float entrance = postersDelay + i * board.PinStagger + thiefAfterPoster;
                wanted[spawner.SpawnThief(posters[i].Thief, entrance)] = posters[i];
            }

            // After the thieves have picked where they come in, so the passers-by keep clear of it.
            if (npcs != null) npcs.Begin();

            Debug.Log($"[BountyRounds] Stage {stage} starts at {Time.realtimeSinceStartup:0.0}s: {PlayersInPlay} players, {wanted.Count} wanted", this);
        }

        private void ArmBombs(bool armed)
        {
            bombsArmed = armed;
            if (bombs != null) bombs.SetArmed(armed);
        }

        // How many players have a character in play (their score tag on the wall).
        private int PlayersInPlay
        {
            get
            {
                if (scoreTags == null) return 0;

                int count = 0;
                foreach (PlayerScoreTag tag in scoreTags)
                {
                    if (tag != null && tag.InPlay) count++;
                }

                return count;
            }
        }

        // How many thieves should be out now: the opening count and those quick catches brought.
        private int ThievesWanted => Mathf.Min(OpeningThieves + surge, MostThievesNow);

        // How many thieves a stage starts with.
        private int OpeningThieves
        {
            get
            {
                if (TryBigGroup(PlayersInPlay, out GroupThieves group)) return group.Opening;
                return Mathf.Clamp(PlayersInPlay - thievesShort, fewestThieves, mostThieves);
            }
        }

        // The most thieves quick catches may bring for the players in play now.
        private int MostThievesNow
        {
            get
            {
                int players = PlayersInPlay;
                if (TryBigGroup(players, out GroupThieves group)) return group.Most;

                int most = players >= fullFloorPlayers ? mostThieves : Mathf.Min(players + surgeOverPlayers, mostSurging);
                return Mathf.Max(most, OpeningThieves);
            }
        }

        // The big group entry for this many players: the one with the most players not over it, when
        // players reach the first entry.
        private bool TryBigGroup(int players, out GroupThieves found)
        {
            found = default;
            bool any = false;
            if (bigGroups == null) return false;

            foreach (GroupThieves group in bigGroups)
            {
                if (group.Players > players || (any && group.Players <= found.Players)) continue;

                found = group;
                any = true;
            }

            return any;
        }

        // A catch within fastCatchSeconds of the last brings one thief more; a slower one takes one back.
        private void CountTowardsSurge()
        {
            bool quick = Time.time - lastCatchAt <= fastCatchSeconds;
            lastCatchAt = Time.time;
            surge = quick ? Mathf.Min(surge + 1, MostThievesNow - OpeningThieves) : Mathf.Max(0, surge - 1);
            Debug.Log($"[BountyRounds] Stage {stage}: {(quick ? "quick" : "slow")} catch, {ThievesWanted} thieves wanted", this);
        }

        private void OnThiefCaught(ThiefController thief, UWBPlayerController catcher)
        {
            if (!wanted.TryGetValue(thief, out WantedPoster poster)) return;

            Pay(catcher, poster.Bounty);
            CountCaught(catcher, 1);
            TakeOffList(thief, poster);
        }

        // The thief is no longer wanted: its poster is torn down and a new one follows.
        private void TakeOffList(ThiefController thief, WantedPoster poster)
        {
            wanted.Remove(thief);
            freeFor.Remove(thief);
            CountTowardsSurge();
            if (board != null) board.MarkCaught(poster);
            gaps.Add(new Gap(poster, Time.time + newPosterDelay));
            if (!bombsArmed) ArmBombs(true);
        }

        private void CountCaught(UWBPlayerController catcher, int count)
        {
            if (catcher != null)
            {
                stageCatches.TryGetValue(catcher.PlayerId, out int before);
                stageCatches[catcher.PlayerId] = before + count;
            }

            ThievesCaught?.Invoke(catcher, count);
        }

        // Thieves handed over at a police car: their bounties plus the bonus each, more for several at
        // once, and their posters stamped. The catches that follow find them gone from the board.
        private void OnDelivered(UWBPlayerController leader, IReadOnlyList<ThiefController> thieves)
        {
            if (stopped) return;

            int total = 0;
            int count = 0;
            foreach (ThiefController thief in thieves)
            {
                if (thief == null || !wanted.TryGetValue(thief, out WantedPoster poster)) continue;

                total += poster.Bounty + deliveryBonus;
                count++;
                TakeOffList(thief, poster);
            }

            if (count == 0) return;

            if (count > 1) total = Mathf.RoundToInt(total * severalAtOnce);
            Pay(leader, total);
            CountCaught(leader, count);
        }

        // The clock ran out with thieves still being led: part of their bounties, no bonus.
        private void OnStranded(UWBPlayerController leader, IReadOnlyList<ThiefController> thieves)
        {
            if (stopped) return;

            int total = 0;
            foreach (ThiefController thief in thieves)
            {
                if (thief != null && wanted.TryGetValue(thief, out WantedPoster poster)) total += Mathf.RoundToInt(poster.Bounty * strandedShare);
            }

            if (total > 0) Pay(leader, total);
        }

        private void Pay(UWBPlayerController catcher, int bounty)
        {
            PlayerScoreTag tag = TagOf(catcher);
            if (tag == null) return;

            tag.SetScore(tag.Score + bounty);
            Debug.Log($"[BountyRounds] Player {catcher.PlayerId} earns {bounty}$ (total {tag.Score}$)", this);
        }

        // The bombed player pays a random fine (or what they have) and the bomber's bounty grows by what was paid.
        private void OnPlayerBombed(UWBPlayerController player, ThiefController bomber)
        {
            if (stopped) return;

            PlayerScoreTag tag = TagOf(player);
            if (tag == null) return;

            int fine = Random.Range(bombPenalty.x, Mathf.Max(bombPenalty.x, bombPenalty.y) + 1);
            int lost = Mathf.Min(fine, tag.Score);
            if (lost <= 0) return;

            tag.SetScore(tag.Score - lost);
            FloorDamage.Play(player.transform.position, string.Format(damageFormat, lost), damageColor, damageFont, damageMaterial, transform);
            if (wanted.TryGetValue(bomber, out WantedPoster poster)) poster.RaiseBounty(lost);
            Debug.Log($"[BountyRounds] Player {player.PlayerId} loses {lost}$ to a bomb (total {tag.Score}$)", this);
        }

        // Grabbing a passer-by instead of a thief costs npcFine (or what the player has).
        private void OnNpcBumped(NpcWalker npc, UWBPlayerController player)
        {
            if (stopped) return;

            PlayerScoreTag tag = TagOf(player);
            if (tag == null) return;

            int lost = Mathf.Min(npcFine, tag.Score);
            if (lost <= 0) return;

            tag.SetScore(tag.Score - lost);
            FloorDamage.Play(player.transform.position, string.Format(damageFormat, lost), damageColor, damageFont, damageMaterial, transform);
            Debug.Log($"[BountyRounds] Player {player.PlayerId} loses {lost}$ for grabbing {npc.DisplayName} (total {tag.Score}$)", this);
        }

        private PlayerScoreTag TagOf(UWBPlayerController player)
        {
            if (player == null || scoreTags == null) return null;

            foreach (PlayerScoreTag tag in scoreTags)
            {
                if (tag != null && tag.InPlay && tag.PlayerNumber == player.PlayerId) return tag;
            }

            return null;
        }
    }
}
