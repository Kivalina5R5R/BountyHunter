using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BountyHunter.Thieves.EditorTools
{
    // Gives the game its commander each time the editor loads: adds CommanderVoice and
    // CommanderVoiceCues next to the open scene's GameSfx (which stays on all game) when they are
    // missing, fills every line's Thai and English recording left empty (Assets/Audio/Commander,
    // BH_Commander_Thai_<code>.wav and BH_Commander_Eng_<code>.wav) and points the cues at the
    // moments they listen to. A clip or source set by hand is kept. Save the scene afterwards.
    [InitializeOnLoad]
    public static class CommanderVoiceAutoWire
    {
        private const string Folder = "Assets/Audio/Commander/";

        static CommanderVoiceAutoWire()
        {
            EditorApplication.delayCall += Wire;
        }

        private static void Wire()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var sounds = Object.FindFirstObjectByType<GameSfx>(FindObjectsInactive.Include);
            if (sounds == null) return;

            GameObject holder = sounds.gameObject;
            bool changed = false;
            if (!holder.TryGetComponent(out CommanderVoice voice))
            {
                voice = holder.AddComponent<CommanderVoice>();
                changed = true;
            }

            if (!holder.TryGetComponent(out CommanderVoiceCues cues))
            {
                cues = holder.AddComponent<CommanderVoiceCues>();
                changed = true;
            }

            changed |= FillLines(voice);
            changed |= FillSources(cues);
            if (!changed) return;

            EditorSceneManager.MarkSceneDirty(holder.scene);
            Debug.Log("[CommanderVoiceAutoWire] The commander has his lines and cues; save the scene to keep them.", holder);
        }

        private static bool FillLines(CommanderVoice voice)
        {
            var fields = new SerializedObject(voice);
            SerializedProperty lines = fields.FindProperty("lines");
            var all = (CommanderLine[])Enum.GetValues(typeof(CommanderLine));
            bool changed = false;
            if (lines.arraySize < all.Length)
            {
                lines.arraySize = all.Length;
                changed = true;
            }

            for (int i = 0; i < all.Length; i++)
            {
                SerializedProperty entry = lines.GetArrayElementAtIndex(i);
                SerializedProperty line = entry.FindPropertyRelative("line");
                if (line.intValue != (int)all[i])
                {
                    line.intValue = (int)all[i];
                    changed = true;
                }

                string code = all[i].Code();
                changed |= Fill(entry.FindPropertyRelative("thai"), $"{Folder}Thai/BH_Commander_Thai_{code}.wav");
                changed |= Fill(entry.FindPropertyRelative("english"), $"{Folder}English/BH_Commander_Eng_{code}.wav");
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static bool FillSources(CommanderVoiceCues cues)
        {
            var fields = new SerializedObject(cues);
            bool changed = false;
            changed |= Fill(fields, "intro", Find<IntroSequence>());
            changed |= Fill(fields, "introShow", Find<IntroShow>());
            changed |= Fill(fields, "characterSelect", Find<CharacterSelect>());
            changed |= Fill(fields, "countdown", Find<FloorCountdown>());
            changed |= Fill(fields, "tutorial", Find<WallTutorial>());
            changed |= Fill(fields, "rounds", Find<BountyRounds>());
            changed |= Fill(fields, "spawner", Find<ThiefSpawner>());
            changed |= Fill(fields, "bombs", Find<BombSquad>());
            changed |= Fill(fields, "npcs", Find<NpcCrowd>());
            changed |= Fill(fields, "pickups", Find<StunGunPickups>());
            changed |= Fill(fields, "policeCuffs", Find<PoliceCuffs>());
            changed |= Fill(fields, "wheel", Find<LuckyWheel>());
            changed |= Fill(fields, "switcher", Find<MapSwitcher>());
            changed |= Fill(fields, "cctv", Find<CctvPuzzle>());
            changed |= Fill(fields, "cctvWall", Find<CctvWall>());
            changed |= Fill(fields, "vault", Find<BossVault>());
            changed |= Fill(fields, "chase", Find<BossChase>());
            changed |= Fill(fields, "result", Find<ResultScreen>());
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
            return property != null && Fill(property, value);
        }

        private static bool Fill(SerializedProperty property, string clipPath)
        {
            return Fill(property, AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath));
        }

        private static bool Fill(SerializedProperty property, Object value)
        {
            if (property == null || value == null || property.objectReferenceValue != null) return false;

            property.objectReferenceValue = value;
            return true;
        }
    }
}
