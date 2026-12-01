using System.Collections.Generic;
using Fortal.Arena;
using Fortal.UWB;
using UnityEngine;

namespace Fortal.Players
{
    // Spawns playerCount players, each with no UWB tag at first: a tag that connects goes to the
    // first player still without one, whatever its number, first come first served. Once every
    // player has a tag, any further tag is turned away.
    // With Only Launcher Players on, the Fortal launcher's list decides who plays, at any time
    // (the Main Arena "players and tags" rules of 2026-12-01, the same as FoodIsekaiZ):
    //   a tag with no customer name never plays, even when it is on the floor;
    //   a customer moved to a spare hat keeps their player (number, character, score) under the new tag;
    //   two customers swapping hats keep their players, and the names on the wall follow the tags;
    //   before the round locks, a name taken off frees its player for the next listed tag;
    //   once the round is locked its players stay, and a name taken off empties that player at once
    //   (hidden like a lost signal); a newly listed tag fills an emptied player when it reaches the
    //   floor, or waits for the next game when every player is held.
    public sealed class UWBPlayerSpawner : MonoBehaviour
    {
        public const int MaximumPlayers = 6;

        [Header("Player Template")]
        [Tooltip("Player prefab with UWBPlayerController, Rigidbody and SphereCollider.")]
        [SerializeField] private UWBPlayerController playerPrefab;
        [SerializeField] private Transform playerParent;
        [SerializeField] private bool spawnOnStart = true;

        [Header("Player Size")]
        [Tooltip("Overall scale of every Player, including marker and collider.")]
        [SerializeField, Min(0.05f)] private float playerScale = 0.462f;

        [Header("Players")]
        [Tooltip("Players in the game (Player 1 up). Each takes the next UWB tag that connects; tags connecting after that many are turned away.")]
        [SerializeField, Range(1, MaximumPlayers)] private int playerCount = MaximumPlayers;
        [Tooltip("Floor X/Z of Player 1, 2, ... before the first UWB frame, and the spawn point in standalone Simulation (Vector2.y is world Z).")]
        [SerializeField] private Vector2[] startPositions =
        {
            new Vector2(-3.3f, -1.65f),
            new Vector2(-1.1f, -1.65f),
            new Vector2(1.1f, -1.65f),
            new Vector2(3.3f, -1.65f),
            new Vector2(-4.4f, -1.65f),
            new Vector2(4.4f, -1.65f)
        };

        [Header("Simulation")]
        [Tooltip("Number of simulated players (1-6). Applies to standalone Simulation only.")]
        [SerializeField, Range(1, MaximumPlayers)] private int simulationPlayerCount = MaximumPlayers;

        [Header("Launcher Players")]
        [Tooltip("เปิด: เฉพาะ Tag ที่ลูกค้า login ผ่าน Launcher เท่านั้นที่ได้เล่น Tag อื่นต่อเข้ามาเกมก็ไม่ detect / ปิด: Tag ไหนต่อก่อนได้เล่นก่อน (ไว้เทสโดยไม่มี Launcher)")]
        [SerializeField] private bool onlyLauncherPlayers = true;

        [Header("Serial Presence")]
        [Tooltip("In Serial mode, disable each Player until its UWB tag is receiving fresh data. The tag stays registered so the Player can come back.")]
        [SerializeField] private bool disableOfflinePlayersInSerial = true;

        private readonly List<UWBPlayerController> spawnedPlayers = new List<UWBPlayerController>();
        // Tags turned away (logged once each).
        private readonly HashSet<int> refusedTags = new HashSet<int>();
        // Tags kept out because the launcher does not list them, logged once each.
        private readonly HashSet<int> ignoredTags = new HashSet<int>();
        // Listed tags that found no emptied player in the locked round, logged once each.
        private readonly HashSet<int> waitingTags = new HashSet<int>();
        // The launcher customer each player belongs to (their Fortal ID, or their name when they have
        // none), keyed by PlayerId, so a customer handed a spare hat is found again under the new tag.
        private readonly Dictionary<int, string> customerKeys = new Dictionary<int, string>();
        // Once the game has started, only these players may come online; null while anyone may join.
        private HashSet<int> roster;
        private UWBManager uwbManager;
        private bool standaloneSimulationMode;

        public IReadOnlyList<UWBPlayerController> SpawnedPlayers => spawnedPlayers;

        // True when UWBManager is set to Simulation; players are then placed and dragged by hand.
        public bool IsStandaloneSimulationMode => standaloneSimulationMode;

        private void Awake()
        {
            UWBManager manager = FindAnyObjectByType<UWBManager>();
            standaloneSimulationMode = manager != null && manager.IsSimulationMode;
            if (!standaloneSimulationMode)
            {
                return;
            }

            // Simulation only selects the mode here, so the UWB simulation pipeline is
            // switched off to keep it from overwriting hand-placed players.
            manager.enabled = false;
        }

        private void Start()
        {
            uwbManager = standaloneSimulationMode ? null : FindAnyObjectByType<UWBManager>();
            if (uwbManager != null) uwbManager.TagDetected += OnTagDetected;
            if (spawnOnStart)
            {
                SpawnPlayers();
            }
        }

        private void OnEnable()
        {
            FortalArenaPlayers.Changed += OnLauncherListChanged;
        }

        private void OnDisable()
        {
            FortalArenaPlayers.Changed -= OnLauncherListChanged;
        }

        private void Update()
        {
            RefreshPlayerPresence();
        }

        // A tag may play only when a customer logged in with it on the launcher page.
        private bool IsLauncherPlayer(int tagId)
        {
            return !FollowsLauncher || FortalArenaPlayers.TryGetByTag(tagId, out _);
        }

        private bool FollowsLauncher => onlyLauncherPlayers && !standaloneSimulationMode;

        // True when the player holds a tag that is on the launcher's list (any held tag with Only
        // Launcher Players off). A round player whose name was taken off is false: its slot is empty.
        public bool IsListedPlayer(UWBPlayerController player)
        {
            return player != null && player.TagId != UWBPlayerController.NoTag && IsLauncherPlayer(player.TagId);
        }

        // The customer a listed tag belongs to: their Fortal ID, or their name for a guest without
        // one. Empty when the tag is not on the list.
        private static string CustomerKey(int tagId)
        {
            if (!FortalArenaPlayers.TryGetByTag(tagId, out FortalArenaPlayers.Player customer)) return "";
            return string.IsNullOrEmpty(customer.id) ? "name:" + customer.name : "id:" + customer.id;
        }

        private bool IsTagHeld(int tagId)
        {
            foreach (UWBPlayerController player in spawnedPlayers)
                if (player != null && player.TagId == tagId) return true;
            return false;
        }

        // The launcher sends the whole list again on every change. Each player is matched to it:
        // a still-listed tag keeps its player (whoever's name it now carries, so swapped hats swap
        // names), a customer on a new tag moves their player to that tag, and a name taken off frees
        // the player before the round or empties it during the round.
        private void OnLauncherListChanged()
        {
            ignoredTags.Clear();
            refusedTags.Clear();
            waitingTags.Clear();
            if (!FollowsLauncher) return;

            foreach (UWBPlayerController player in spawnedPlayers)
            {
                if (player == null || player.TagId == UWBPlayerController.NoTag) continue;
                if (IsLauncherPlayer(player.TagId))
                {
                    customerKeys[player.PlayerId] = CustomerKey(player.TagId);
                    continue;
                }

                // Players left out of the locked round stay hidden until the next game.
                if (roster != null && !roster.Contains(player.PlayerId)) continue;

                if (TryFindNewTagOfCustomer(player, out int newTag))
                {
                    MoveToTag(player, newTag, "the same customer now wears this tag");
                    continue;
                }

                if (roster == null)
                {
                    ReleaseTag(player);
                    continue;
                }

                // The old tag stays on the player, so listing that tag again brings the player back.
                Debug.Log($"[UWBPlayerSpawner] Player {player.PlayerId} (tag {player.TagId}) is off the launcher's list: the slot is empty", this);
            }
        }

        // A player whose customer is still listed under a tag nobody holds yet.
        private bool TryFindNewTagOfCustomer(UWBPlayerController player, out int newTag)
        {
            newTag = 0;
            if (!customerKeys.TryGetValue(player.PlayerId, out string key) || key.Length == 0) return false;

            foreach (FortalArenaPlayers.Player customer in FortalArenaPlayers.Players)
            {
                if (IsTagHeld(customer.tag) || CustomerKey(customer.tag) != key) continue;
                newTag = customer.tag;
                return true;
            }

            return false;
        }

        // The player keeps its number, character and score; only the tag it reads changes.
        private void MoveToTag(UWBPlayerController player, int newTag, string reason)
        {
            int oldTag = player.TagId;
            if (oldTag != UWBPlayerController.NoTag) uwbManager?.UnregisterTag(oldTag);
            player.SetTagId(newTag);
            uwbManager?.RegisterTag(newTag);
            customerKeys[player.PlayerId] = CustomerKey(newTag);
            Debug.Log($"[UWBPlayerSpawner] Player {player.PlayerId} moves from tag {oldTag} to tag {newTag}: {reason}", this);
        }

        // Before the round locks a player whose name is gone gives its tag back and waits for the
        // next listed tag; the old tag, if listed again, joins like any new one.
        private void ReleaseTag(UWBPlayerController player)
        {
            int tagId = player.TagId;
            uwbManager?.UnregisterTag(tagId);
            player.SetTagId(UWBPlayerController.NoTag);
            customerKeys.Remove(player.PlayerId);
            Debug.Log($"[UWBPlayerSpawner] Tag {tagId} left Player {player.PlayerId}: its name is off the launcher's list", this);
        }

        // During a locked round a newly listed tag takes the lowest round player whose name was taken
        // off (or who never had a tag), or waits for the next game.
        private void FillEmptySlot(int tagId)
        {
            UWBPlayerController empty = null;
            foreach (UWBPlayerController player in spawnedPlayers)
            {
                if (player == null || !roster.Contains(player.PlayerId) || IsListedPlayer(player)) continue;
                if (empty == null || player.PlayerId < empty.PlayerId) empty = player;
            }

            if (empty != null)
            {
                MoveToTag(empty, tagId, "it fills an empty slot");
                return;
            }

            if (waitingTags.Add(tagId))
                Debug.Log($"[UWBPlayerSpawner] Tag {tagId} waits for the next game: every player in this round is held", this);
        }

        // Says once per tag (again after the launcher's list changes) that a heard tag is kept out, with
        // the tags the launcher did list, so a tag number mismatch shows in the log.
        private void LogIgnoredTag(int tagId)
        {
            if (!ignoredTags.Add(tagId)) return;

            var listed = new List<int>();
            foreach (FortalArenaPlayers.Player customer in FortalArenaPlayers.Players) listed.Add(customer.tag);
            Debug.Log($"[UWBPlayerSpawner] Tag {tagId} is heard but kept out: the launcher lists tags " +
                $"{(listed.Count > 0 ? string.Join(", ", listed) : "none")}", this);
        }

        private void OnDestroy()
        {
            if (uwbManager == null)
            {
                return;
            }

            uwbManager.TagDetected -= OnTagDetected;
            for (int i = 0; i < spawnedPlayers.Count; i++)
            {
                if (spawnedPlayers[i] != null && spawnedPlayers[i].TagId != UWBPlayerController.NoTag)
                {
                    uwbManager.UnregisterTag(spawnedPlayers[i].TagId);
                }
            }
        }

        // A tag was heard. One no player has yet goes to the first player still without a tag; with
        // none left it is turned away.
        private void OnTagDetected(int tagId)
        {
            if (tagId < 0 || refusedTags.Contains(tagId)) return;

            // Not refused for good: the tag is heard every frame, so it joins once the launcher lists it.
            if (IsTagHeld(tagId)) return;
            if (!IsLauncherPlayer(tagId))
            {
                LogIgnoredTag(tagId);
                return;
            }

            if (roster != null)
            {
                if (FollowsLauncher)
                {
                    FillEmptySlot(tagId);
                    return;
                }

                refusedTags.Add(tagId);
                Debug.Log($"[UWBPlayerSpawner] Tag {tagId} turned away: the round has already started", this);
                return;
            }

            UWBPlayerController waiting = null;
            for (int i = 0; i < spawnedPlayers.Count; i++)
            {
                UWBPlayerController player = spawnedPlayers[i];
                if (player != null && player.TagId == UWBPlayerController.NoTag)
                {
                    waiting = player;
                    break;
                }
            }

            if (waiting == null)
            {
                refusedTags.Add(tagId);
                Debug.Log($"[UWBPlayerSpawner] Tag {tagId} turned away: all {spawnedPlayers.Count} players already have a tag", this);
                return;
            }

            waiting.SetTagId(tagId);
            uwbManager.RegisterTag(tagId);
            customerKeys[waiting.PlayerId] = CustomerKey(tagId);
            Debug.Log($"[UWBPlayerSpawner] Tag {tagId} joins as Player {waiting.PlayerId}", this);
        }

        [ContextMenu("Spawn Players")]
        public void SpawnPlayers()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[UWBPlayerSpawner] Spawn Players works in Play Mode only.", this);
                return;
            }

            if (playerPrefab == null)
            {
                Debug.LogError("[UWBPlayerSpawner] Assign the player prefab before spawning.", this);
                return;
            }

            ClearSpawnedPlayers();
            Transform targetParent = playerParent != null ? playerParent : transform;
            int count = Mathf.Clamp(standaloneSimulationMode ? simulationPlayerCount : playerCount, 1, MaximumPlayers);
            for (int i = 0; i < count; i++)
            {
                spawnedPlayers.Add(SpawnPlayer(i + 1, StartPosition(i), targetParent));
            }
        }

        private Vector2 StartPosition(int index)
        {
            return startPositions != null && index < startPositions.Length ? startPositions[index] : Vector2.zero;
        }

        // Closes the game to newcomers: from now on only these players show when their tag is online
        // (they may still drop out and come back). Others stay hidden even if their tag connects.
        public void LockRoster(IEnumerable<int> playerIds)
        {
            roster = new HashSet<int>(playerIds);
            Debug.Log($"[UWBPlayerSpawner] Players locked in: {string.Join(", ", roster)}", this);
        }

        public bool TryGetPlayer(int playerId, out UWBPlayerController player)
        {
            for (int i = 0; i < spawnedPlayers.Count; i++)
            {
                if (spawnedPlayers[i] != null && spawnedPlayers[i].PlayerId == playerId)
                {
                    player = spawnedPlayers[i];
                    return true;
                }
            }

            player = null;
            return false;
        }

        // A player starts with no tag; the spawner registers the tag it is given (OnTagDetected) and
        // keeps that registration, so a disabled offline player still receives frames.
        private UWBPlayerController SpawnPlayer(int playerId, Vector2 startPosition, Transform targetParent)
        {
            UWBPlayerController controller = Instantiate(playerPrefab, targetParent);
            controller.gameObject.SetActive(false);
            controller.SetUwbTrackingEnabled(!standaloneSimulationMode);
            controller.Configure(playerId, UWBPlayerController.NoTag);
            controller.SetStandaloneWorldPosition(startPosition);
            controller.SetPlayerScale(playerScale);
            controller.gameObject.SetActive(true);
            return controller;
        }

        private void ClearSpawnedPlayers()
        {
            for (int i = 0; i < spawnedPlayers.Count; i++)
            {
                if (spawnedPlayers[i] == null)
                {
                    continue;
                }

                if (spawnedPlayers[i].TagId != UWBPlayerController.NoTag) uwbManager?.UnregisterTag(spawnedPlayers[i].TagId);
                spawnedPlayers[i].gameObject.SetActive(false);
                Destroy(spawnedPlayers[i].gameObject);
            }

            spawnedPlayers.Clear();
            customerKeys.Clear();
            refusedTags.Clear();
            waitingTags.Clear();
        }

        // A player shows only while it is in the round (once it is locked), its tag is on the
        // launcher's list, and, in Serial mode, its tag is heard. A slot emptied by the launcher
        // therefore behaves like a lost signal: the player object hides and nothing waits for it.
        private void RefreshPlayerPresence()
        {
            if (standaloneSimulationMode || uwbManager == null)
            {
                return;
            }

            bool serialPresence = disableOfflinePlayersInSerial && uwbManager.IsSerialMode;
            if (!serialPresence && !FollowsLauncher)
            {
                return;
            }

            for (int i = 0; i < spawnedPlayers.Count; i++)
            {
                UWBPlayerController player = spawnedPlayers[i];
                if (player == null)
                {
                    continue;
                }

                bool online = !serialPresence || uwbManager.IsTagOnline(player.TagId);
                bool allowed = roster == null || roster.Contains(player.PlayerId);
                bool listed = !FollowsLauncher || IsListedPlayer(player);
                bool show = online && allowed && listed;
                if (player.gameObject.activeSelf != show)
                {
                    player.gameObject.SetActive(show);
                    if (show && roster == null) Debug.Log($"[UWBPlayerSpawner] Player {player.PlayerId} (tag {player.TagId}) connected", this);
                }
            }
        }
    }
}
