using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BountyHunter.Thieves.EditorTools
{
    // Gives the stages' mechanics, the vault and the wall their sounds each time the editor loads: adds
    // StunGunSfx, StagePropSfx, VaultSfx and WallSfx next to the open scene's GameSfx (which stays on all
    // game) when they are missing, points them at what they listen to, and fills every sound left empty
    // (Assets/Audio/Mechanics from Tools/MechanicSounds/make_mechanic_sounds.py; the vault shares some of
    // the chase's). A clip swapped in by hand is kept; set a volume to 0 to silence one. Save the scene
    // afterwards.
    [InitializeOnLoad]
    public static class MechanicSfxAutoWire
    {
        private const string Mechanics = "Assets/Audio/Mechanics/";
        private const string Boss = "Assets/Audio/Boss/";
        private const string Gameplay = "Assets/Audio/Gameplay/";

        private static readonly (string Field, string Clip)[] StunGunSounds =
        {
            ("pickUp", Mechanics + "SFX_Stun_Pickup.wav"),
            ("lockOn", Mechanics + "SFX_Stun_Lock.wav"),
            ("fire", Mechanics + "SFX_Stun_Fire.wav"),
            ("hitThief", Mechanics + "SFX_Stun_Hit.wav"),
            ("hitPasserBy", Mechanics + "SFX_Stun_Hit_Npc.wav"),
            ("snatched", Mechanics + "SFX_Stun_Snatched.wav"),
        };

        private static readonly (string Field, string Clip)[] PropSounds =
        {
            ("boxHold", Mechanics + "SFX_Box_Hold.wav"),
            ("tapeSeal", Mechanics + "SFX_Tape_Seal.wav"),
            ("wheelSpin", Mechanics + "SFX_Wheel_Spin.wav"),
            ("wheelLand", Mechanics + "SFX_Wheel_Land.wav"),
            ("carsMove", Mechanics + "SFX_Cars_Move.wav"),
            ("deliver", Mechanics + "SFX_Deliver.wav"),
            ("deliverSeveral", Mechanics + "SFX_Deliver_Double.wav"),
            ("cuffsShake", Mechanics + "SFX_Cuffs_Shake.wav"),
            ("cuffsBreak", Mechanics + "SFX_Cuffs_Break.wav"),
            ("cuffsTakenOver", Mechanics + "SFX_Cuffs_Steal.wav"),
        };

        private static readonly (string Field, string Clip)[] VaultSounds =
        {
            ("steal", Mechanics + "SFX_Vault_Steal.wav"),
            ("stolen", Mechanics + "SFX_Vault_Stolen.wav"),
            ("secured", Mechanics + "SFX_Vault_Secured.wav"),
            ("alarm", Mechanics + "SFX_Vault_Alarm.wav"),
            // The blackout's siren: the alarm until the design team gives it its own.
            ("siren", Mechanics + "SFX_Vault_Alarm.wav"),

            ("hit", Boss + "SFX_Boss_Hit.wav"),
            ("coin", Gameplay + "SFX_Coin.wav"),
            ("smoke", Boss + "SFX_Boss_Smoke.wav"),
            ("appear", Boss + "SFX_Boss_Appear.wav"),
        };

        private static readonly (string Field, string Clip)[] WallSounds =
        {
            ("posterStamp", Mechanics + "SFX_Poster_Stamp.wav"),
            ("posterDrop", Mechanics + "SFX_Poster_Tear.wav"),
            ("starFly", Mechanics + "SFX_Star_Fly.wav"),
            ("starPinned", Mechanics + "SFX_Star_Land.wav"),
            ("bossCuffs", Mechanics + "SFX_Board_Cuff.wav"),
        };

        static MechanicSfxAutoWire()
        {
            EditorApplication.delayCall += Wire;
        }

        private static void Wire()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var sounds = Object.FindFirstObjectByType<GameSfx>(FindObjectsInactive.Include);
            if (sounds == null) return;

            GameObject holder = sounds.gameObject;
            bool changed = Wire<StunGunSfx>(holder, StunGunSounds, ("guns", Find<StunGuns>()), ("pickups", Find<StunGunPickups>()));
            changed |= Wire<StagePropSfx>(holder, PropSounds,
                ("tape", Find<ParkPoliceTape>()), ("wheel", Find<LuckyWheel>()), ("policeCuffs", Find<PoliceCuffs>()));
            changed |= Wire<VaultSfx>(holder, VaultSounds, ("vault", Find<BossVault>()));
            changed |= Wire<WallSfx>(holder, WallSounds,
                ("posters", Find<WantedBoard>()), ("star", Find<LeaderStar>()), ("bossBoard", Find<BossChaseBoard>()));
            if (!changed) return;

            EditorSceneManager.MarkSceneDirty(holder.scene);
            Debug.Log("[MechanicSfxAutoWire] The mechanics, the vault and the wall have their sounds; save the scene to keep them.", holder);
        }

        private static bool Wire<T>(GameObject holder, (string Field, string Clip)[] clips, params (string Field, Object Source)[] sources)
            where T : Component
        {
            bool changed = false;
            if (!holder.TryGetComponent(out T sfx))
            {
                sfx = holder.AddComponent<T>();
                changed = true;
            }

            var fields = new SerializedObject(sfx);
            foreach ((string field, Object source) in sources) changed |= Fill(fields, field, source);
            foreach ((string field, string clip) in clips) changed |= Fill(fields, field, AssetDatabase.LoadAssetAtPath<AudioClip>(clip));
            fields.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static T Find<T>() where T : Object
        {
            return Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
        }

        // Sets an empty reference; true when it did.
        private static bool Fill(SerializedObject fields, string name, Object value)
        {
            SerializedProperty property = fields.FindProperty(name);
            if (property == null || value == null || property.objectReferenceValue != null) return false;

            property.objectReferenceValue = value;
            return true;
        }
    }
}
