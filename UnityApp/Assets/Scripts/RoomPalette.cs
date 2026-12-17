using System;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// Resources catalog of the source room prefabs. Referencing the Models/StreamerRoom
    /// FBX (and the Modern Office prefabs still spawned) pulls their materials and textures
    /// into the player. The Resources/StreamerRoom FBX copies do not.
    /// </summary>
    public class RoomPalette : ScriptableObject
    {
        public const string AssetPath = "Assets/Resources/RoomPalette.asset";
        public const string ResourceName = "RoomPalette";

        [Serializable]
        public struct Entry
        {
            public string name;
            public GameObject prefab;
        }

        public Entry[] entries;

        public GameObject Find(string name)
        {
            if (entries == null || string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i].prefab != null && entries[i].name == name)
                    return entries[i].prefab;
            return null;
        }

#if UNITY_EDITOR
        public static readonly string[] StreamerNames =
        {
            "rug_gaming_round", "gaming_desk_l_shape", "monitor_ultrawide", "monitor_vertical_chat",
            "mousepad_xl", "keyboard_rgb", "mouse_gaming", "headset_on_stand", "stream_deck_pad",
            "microphone_boom_arm", "lamp_desk_clip", "plant_cactus_desk", "energy_can", "pc_tower_glass",
            "acoustic_foam_panel_set", "hex_led_panels", "neon_sign_logo", "coat_hooks_hoodies",
            "bookshelf_cube_unit", "led_strip_wall", "shelf_wall_floating", "figurine_set",
            "plant_pothos_shelf", "clock_digital_wall", "gaming_chair",
        };

        /// <summary>Prop() names still reached from the room and Beast scene.</summary>
        public static readonly string[] OfficeNames = { "Chair", "Table 2", "Plant 5" };

        /// <summary>batchmode: -executeMethod WhaleFocus.RoomPalette.Build</summary>
        public static void Build()
        {
            var list = new System.Collections.Generic.List<Entry>();
            int textured = 0, bare = 0;
            foreach (var n in StreamerNames)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/StreamerRoom/" + n + ".fbx");
                if (prefab == null) { Debug.LogError("PALETTE missing streamer " + n); continue; }
                list.Add(new Entry { name = n, prefab = prefab });
                var renderers = prefab.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) { bare++; Debug.LogWarning("PALETTE no renderer " + n); continue; }
                foreach (var r in renderers)
                {
                    var mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0) { bare++; Debug.LogWarning("PALETTE no mats " + n); continue; }
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null) { bare++; continue; }
                        var tex = m.mainTexture;
                        if (tex != null) textured++; else bare++;
                        Debug.Log("PALETTE MAT " + n + " shader=" + m.shader.name + " tex=" + (tex != null ? tex.name : "NONE"));
                    }
                }
            }
            foreach (var n in OfficeNames)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Office/Prefabs/" + n + ".prefab");
                if (prefab == null) { Debug.LogError("PALETTE missing office " + n); continue; }
                list.Add(new Entry { name = n, prefab = prefab });
            }
            if (list.Count != StreamerNames.Length + OfficeNames.Length)
                Debug.LogError("PALETTE short count=" + list.Count);

            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<RoomPalette>(AssetPath);
            if (existing != null) UnityEditor.AssetDatabase.DeleteAsset(AssetPath);
            var pal = CreateInstance<RoomPalette>();
            pal.entries = list.ToArray();
            UnityEditor.AssetDatabase.CreateAsset(pal, AssetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            Debug.Log("PALETTE wrote entries=" + list.Count + " texturedMats=" + textured + " bareMats=" + bare);
        }
#endif
    }
}
