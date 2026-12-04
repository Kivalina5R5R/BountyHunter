using Fortal.Players;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BountyHunter.Thieves.EditorTools
{
    // Sets up boss phase 1, the vault, each time the editor loads: imports its props (Assets/ART/Vault:
    // the diamond, its glint, the light switch off and on) as sprites; when the open scene's MapSwitcher
    // still plays the chase as its finale, adds a Boss Finale next to the chase (BossFinale and
    // BossVault) and makes it the finale, so the vault plays first and the chase after. Fills every
    // reference left empty, most of them taken from the chase (its score tags, floor picture, the
    // wall its Boss Wall sits in, its money font). Anything set by hand is kept. Save the scene
    // afterwards. Also gives the vault its floor and wall pictures (Assets/ART/BG/MapBoss/P1) and the
    // chase its rooftop's own hiding spots (Assets/ART/BG/MapBoss/P2/BossHide*), the steal ring for its
    // helicopter shadow's climb ring, the shadow's picture and the market's police car and handcuffs (PoliceCuffs) for its escort.

    [InitializeOnLoad]
    public static class BossVaultAutoWire
    {
        private const string Art = "Assets/ART/Vault/";
        private const string Diamond = Art + "DiamondPedestal.png";
        private const string DiamondGlint = Art + "DiamondGlint.png";
        private const string LightSwitch = Art + "LightSwitch.png";
        private const string LightSwitchOn = Art + "LightSwitchOn.png";
        // The blackout's dark sheet, the banner its words are written on (the lucky wheel's caption
        // banner), the font for them in Thai and the stars round its switches.
        private const string Darkness = Art + "VaultDarkness.mat";
        private const string HintBanner = "Assets/ART/Market/LuckyWheelCaptionBack.png";
        private const string ThaiFont = "Assets/Front/NotoSansThai-Bold.ttf";
        private static readonly string[] Sparkles = { "Assets/ART/Park/Sparkle1.png", "Assets/ART/Park/Sparkle2.png" };

        // The select ring in white, so the steal colour tints it true.
        private const string StealRing = "Assets/ART/Vault/StealRing.png";
        private const string RadialFill = "Assets/ART/Player/Floor/Sprite_RadialFill.mat";
        // The chase's rooftop hiding spots.
        private static readonly string[] RooftopSpots =
        {
            "Assets/ART/BG/MapBoss/P2/BossHide1.png", "Assets/ART/BG/MapBoss/P2/BossHide2.png", "Assets/ART/BG/MapBoss/P2/BossHide3.png",
            "Assets/ART/BG/MapBoss/P2/BossHide4.png", "Assets/ART/BG/MapBoss/P2/BossHide5.png",
        };
        // The vault's own floor and wall pictures.
        // The helicopter's shadow on the rooftop (boss phase 2).
        private const string HelicopterShadow = "Assets/ART/BG/MapBoss/P2/HelicopterShadow.png";
        private const string VaultFloor = "Assets/ART/BG/MapBoss/P1/BGFloor_Boss_P1.png";
        private const string VaultWall = "Assets/ART/BG/MapBoss/P1/BG_Boss_P1.png";

        static BossVaultAutoWire()
        {
            EditorApplication.delayCall += Wire;
        }

        private static void Wire()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            ImportAsSprite(Diamond);
            ImportAsSprite(DiamondGlint);
            ImportAsSprite(LightSwitch);
            ImportAsSprite(LightSwitchOn);
            ImportAsSprite(HelicopterShadow);



            var switcher = Object.FindFirstObjectByType<MapSwitcher>(FindObjectsInactive.Include);
            var chase = Object.FindFirstObjectByType<BossChase>(FindObjectsInactive.Include);
            if (switcher == null || chase == null) return;

            bool changed = false;
            BossFinale finale = Object.FindFirstObjectByType<BossFinale>(FindObjectsInactive.Include);
            if (finale == null)
            {
                var holder = new GameObject("Boss Finale");
                holder.transform.SetParent(chase.transform.parent, false);
                finale = holder.AddComponent<BossFinale>();
                changed = true;
            }

            BossVault vault = finale.GetComponent<BossVault>();
            if (vault == null)
            {
                vault = finale.gameObject.AddComponent<BossVault>();
                changed = true;
            }

            var chaseFields = new SerializedObject(chase);
            changed |= Fill(chaseFields, "spotScatter", Object.FindFirstObjectByType<Fortal.Displays.BushScatter>(FindObjectsInactive.Include));
            changed |= FillSprites(chaseFields.FindProperty("rooftopSpots"), RooftopSpots);
            changed |= Fill(chaseFields, "shadowPicture", AssetDatabase.LoadAssetAtPath<Sprite>(HelicopterShadow));
            changed |= Fill(chaseFields, "climbRing", AssetDatabase.LoadAssetAtPath<Sprite>(StealRing));
            changed |= Fill(chaseFields, "radialFill", AssetDatabase.LoadAssetAtPath<Material>(RadialFill));
            changed |= FillEscort(chaseFields, Object.FindFirstObjectByType<PoliceCuffs>(FindObjectsInactive.Include));

            chaseFields.ApplyModifiedPropertiesWithoutUndo();
            var vaultFields = new SerializedObject(vault);
            changed |= Fill(vaultFields, "playerSpawner", Object.FindFirstObjectByType<UWBPlayerSpawner>(FindObjectsInactive.Include));
            changed |= Fill(vaultFields, "npcs", Object.FindFirstObjectByType<NpcCrowd>(FindObjectsInactive.Include));
            changed |= Fill(vaultFields, "hidingSpots", Object.FindFirstObjectByType<ThiefSpawner>(FindObjectsInactive.Include));
            changed |= Fill(vaultFields, "timer", Object.FindFirstObjectByType<StageTimer>(FindObjectsInactive.Include));
            changed |= Fill(vaultFields, "chase", chase);
            changed |= Fill(vaultFields, "floorImage", chaseFields.FindProperty("floorImage").objectReferenceValue);
            var wallPanel = chaseFields.FindProperty("wallPanel").objectReferenceValue as GameObject;
            if (wallPanel != null) changed |= Fill(vaultFields, "wallBackground", wallPanel.transform.parent as RectTransform);
            changed |= Fill(vaultFields, "damageFont", chaseFields.FindProperty("damageFont").objectReferenceValue);
            changed |= Fill(vaultFields, "damageMaterial", chaseFields.FindProperty("damageMaterial").objectReferenceValue);
            changed |= CopyList(chaseFields.FindProperty("scoreTags"), vaultFields.FindProperty("scoreTags"));
            changed |= Fill(vaultFields, "diamondPedestal", AssetDatabase.LoadAssetAtPath<Sprite>(Diamond));
            changed |= Fill(vaultFields, "diamondGlint", AssetDatabase.LoadAssetAtPath<Sprite>(DiamondGlint));
            changed |= Fill(vaultFields, "floorPicture", AssetDatabase.LoadAssetAtPath<Texture2D>(VaultFloor));
            changed |= Fill(vaultFields, "wallPicture", AssetDatabase.LoadAssetAtPath<Sprite>(VaultWall));
            changed |= Fill(vaultFields, "stealRing", AssetDatabase.LoadAssetAtPath<Sprite>(StealRing));
            changed |= Fill(vaultFields, "radialFill", AssetDatabase.LoadAssetAtPath<Material>(RadialFill));
            changed |= FillThieves(vaultFields.FindProperty("thiefKinds"));
            changed |= Fill(vaultFields, "blackoutSettings.lightSwitch", AssetDatabase.LoadAssetAtPath<Sprite>(LightSwitch));
            changed |= Fill(vaultFields, "blackoutSettings.lightSwitchOn", AssetDatabase.LoadAssetAtPath<Sprite>(LightSwitchOn));
            changed |= Fill(vaultFields, "blackoutSettings.darknessMaterial", AssetDatabase.LoadAssetAtPath<Material>(Darkness));
            changed |= Fill(vaultFields, "blackoutSettings.hintBanner", AssetDatabase.LoadAssetAtPath<Sprite>(HintBanner));
            changed |= Fill(vaultFields, "blackoutSettings.thaiFont", AssetDatabase.LoadAssetAtPath<Font>(ThaiFont));
            changed |= FillSprites(vaultFields.FindProperty("blackoutSettings.sparkles"), Sparkles);

            vaultFields.ApplyModifiedPropertiesWithoutUndo();

            var switcherFields = new SerializedObject(switcher);
            var finaleFields = new SerializedObject(finale);
            changed |= Fill(finaleFields, "vault", vault);
            changed |= Fill(finaleFields, "chase", chase);
            changed |= Fill(finaleFields, "curtain", switcherFields.FindProperty("curtain").objectReferenceValue);
            finaleFields.ApplyModifiedPropertiesWithoutUndo();

            // The chase becomes phase 2: the finale plays the vault first.
            SerializedProperty finaleSlot = switcherFields.FindProperty("finale");
            if (finaleSlot != null && finaleSlot.objectReferenceValue == chase)
            {
                finaleSlot.objectReferenceValue = finale;
                switcherFields.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            if (!changed) return;

            EditorSceneManager.MarkSceneDirty(switcher.gameObject.scene);
            Debug.Log("[BossVaultAutoWire] Boss phase 1 (the vault) is set up before the chase; save the scene to keep it.", finale);
        }

        // Sets an empty reference; true when it did.
        private static bool Fill(SerializedObject fields, string name, Object value)
        {
            SerializedProperty property = fields.FindProperty(name);
            if (property == null || value == null || property.objectReferenceValue != null) return false;

            property.objectReferenceValue = value;
            return true;
        }

        // The chase's escort takes the market's police car, its ring and the handcuffs.
        private static bool FillEscort(SerializedObject chaseFields, PoliceCuffs cuffs)
        {
            if (cuffs == null) return false;

            var cuffFields = new SerializedObject(cuffs);
            bool changed = false;
            foreach (string name in new[] { "policeCar", "carRing", "handcuffs" })
            {
                SerializedProperty from = cuffFields.FindProperty(name);
                if (from != null) changed |= Fill(chaseFields, "escortSettings." + name, from.objectReferenceValue);
            }

            return changed;
        }

        // Copies a list of references into an empty one.

        private static bool CopyList(SerializedProperty from, SerializedProperty to)
        {
            if (from == null || to == null || to.arraySize > 0 || from.arraySize == 0) return false;

            to.arraySize = from.arraySize;
            for (int i = 0; i < from.arraySize; i++) to.GetArrayElementAtIndex(i).objectReferenceValue = from.GetArrayElementAtIndex(i).objectReferenceValue;
            return true;
        }

        // Every thief prefab (Assets/Prefabs/Thieves), for the boss to pass for, when the list is empty.
        private static bool FillThieves(SerializedProperty list)
        {
            if (list == null || list.arraySize > 0) return false;

            var thieves = new System.Collections.Generic.List<ThiefController>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Thieves" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab != null && prefab.TryGetComponent(out ThiefController thief)) thieves.Add(thief);
            }

            list.arraySize = thieves.Count;
            for (int i = 0; i < thieves.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = thieves[i];
            return thieves.Count > 0;
        }

        private static bool FillSprites(SerializedProperty list, string[] paths)
        {
            if (list == null || list.arraySize > 0) return false;

            list.arraySize = paths.Length;
            for (int i = 0; i < paths.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            return paths.Length > 0;
        }

        private static void ImportAsSprite(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer || importer.textureType == TextureImporterType.Sprite) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
    }
}
