using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisOverhaul
{
    internal enum HaulDirection
    {
        None = 0, // tied, nothing in progress (a lowered travois waiting at the bottom)
        Up = 1,
        Down = 2,
    }

    // One tied travois. Exists only while a haul rope is tied to it.
    internal class HaulRecord
    {
        public string Scene { get; set; }
        public float TopX { get; set; }
        public float TopY { get; set; }
        public float TopZ { get; set; }
        public HaulDirection Direction { get; set; }
        public float Progress { get; set; } // share of the rope length already done, 0 to 1
        public float RopeCondition { get; set; } = 1f;

        internal Vector3 Top
        {
            get => new Vector3(TopX, TopY, TopZ);
            set { TopX = value.x; TopY = value.y; TopZ = value.z; }
        }

        internal bool Paused => Direction != HaulDirection.None && Progress > 0f;
    }

    internal static class HaulState
    {
        internal static Dictionary<string, HaulRecord> Records = new Dictionary<string, HaulRecord>();

        private static string SaveDir => Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "TravoisOverhaul", "saves");

        internal static HaulRecord Get(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            return Records.TryGetValue(guid, out HaulRecord r) ? r : null;
        }

        internal static void Clear() => Records.Clear();

        // Written only when the game itself saves, so the file always matches the save it sits beside.
        internal static void Save(string saveName)
        {
            if (string.IsNullOrEmpty(saveName)) return;
            Directory.CreateDirectory(SaveDir);
            string path = Path.Combine(SaveDir, saveName + ".json");
            if (Records.Count == 0)
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            File.WriteAllText(path, JsonSerializer.Serialize(Records, new JsonSerializerOptions { WriteIndented = true }));
            TravoisOverhaulMod.Debug($"Saved {Records.Count} tied travois for {saveName}");
        }

        internal static void Load(string saveName)
        {
            Records.Clear();
            if (string.IsNullOrEmpty(saveName)) return;
            string path = Path.Combine(SaveDir, saveName + ".json");
            if (!File.Exists(path)) return;
            try
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, HaulRecord>>(File.ReadAllText(path));
                if (loaded != null) Records = loaded;
                // older versions marked a lowered travois as None, which the top anchor didn't count as ready to haul
                foreach (var r in Records.Values)
                    if (r.Direction == HaulDirection.None) { r.Direction = HaulDirection.Up; r.Progress = 0f; }
                TravoisOverhaulMod.Debug($"Loaded {Records.Count} tied travois for {saveName}");
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning($"Couldn't read the haul data for {saveName}, starting with nothing tied: {e.Message}");
            }
        }

        internal static bool HasPausedInScene()
        {
            foreach (var kv in InScene())
                if (kv.Value.Paused) return true;
            return false;
        }

        internal static IEnumerable<KeyValuePair<string, HaulRecord>> InScene()
        {
            string scene = GameManager.m_ActiveScene;
            foreach (var kv in Records)
                if (kv.Value.Scene == scene)
                    yield return kv;
        }
    }
}
