using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisExpanded
{
    internal enum HaulDirection
    {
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

        // where the travois sat at the bottom when it was tied there, so lowering can put it back
        public bool HasStart { get; set; }
        public float StartX { get; set; }
        public float StartY { get; set; }
        public float StartZ { get; set; }
        public float StartRotX { get; set; }
        public float StartRotY { get; set; }
        public float StartRotZ { get; set; }
        public float StartRotW { get; set; } = 1f;

        internal Vector3 Top
        {
            get => new Vector3(TopX, TopY, TopZ);
            set { TopX = value.x; TopY = value.y; TopZ = value.z; }
        }

        internal bool Paused => Progress > 0f;

        internal Vector3 StartPos
        {
            get => new Vector3(StartX, StartY, StartZ);
            set { StartX = value.x; StartY = value.y; StartZ = value.z; }
        }

        internal Quaternion StartRot
        {
            get => new Quaternion(StartRotX, StartRotY, StartRotZ, StartRotW);
            set { StartRotX = value.x; StartRotY = value.y; StartRotZ = value.z; StartRotW = value.w; }
        }
    }

    // Bottom spots outlive the tied record, which is removed once the travois is hauled up.
    internal class BottomSpot
    {
        public string Scene { get; set; }
        public string Guid { get; set; }
        public float TopX { get; set; }
        public float TopY { get; set; }
        public float TopZ { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float RotX { get; set; }
        public float RotY { get; set; }
        public float RotZ { get; set; }
        public float RotW { get; set; } = 1f;

        internal Vector3 Top => new Vector3(TopX, TopY, TopZ);
        internal Vector3 Pos => new Vector3(X, Y, Z);
        internal Quaternion Rot => new Quaternion(RotX, RotY, RotZ, RotW);
    }

    internal class HaulSaveData
    {
        public Dictionary<string, HaulRecord> Records { get; set; }
        public List<BottomSpot> BottomSpots { get; set; }
    }

    internal static class HaulState
    {
        internal static Dictionary<string, HaulRecord> Records = new Dictionary<string, HaulRecord>();
        private static List<BottomSpot> bottomSpots = new List<BottomSpot>();

        private static string SaveDir => Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "TravoisExpanded", "saves");

        internal static HaulRecord Get(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            return Records.TryGetValue(guid, out HaulRecord r) ? r : null;
        }

        internal static void Clear()
        {
            Records.Clear();
            bottomSpots.Clear();
        }

        internal static void RememberBottomSpot(string guid, Vector3 top, Vector3 pos, Quaternion rot)
        {
            string scene = GameManager.m_ActiveScene;
            bottomSpots.RemoveAll(s => s.Scene == scene && (s.Guid == guid || Vector3.Distance(s.Top, top) < Ropes.SameTopDistance));
            bottomSpots.Add(new BottomSpot
            {
                Scene = scene, Guid = guid,
                TopX = top.x, TopY = top.y, TopZ = top.z,
                X = pos.x, Y = pos.y, Z = pos.z,
                RotX = rot.x, RotY = rot.y, RotZ = rot.z, RotW = rot.w,
            });
        }

        // the spot this travois started from at the bottom of this rope, if we saw it there
        internal static bool TryGetBottomSpot(string guid, Vector3 top, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            string scene = GameManager.m_ActiveScene;
            BottomSpot found = bottomSpots.Find(s => s.Scene == scene && s.Guid == guid && Vector3.Distance(s.Top, top) < Ropes.SameTopDistance)
                ?? bottomSpots.Find(s => s.Scene == scene && Vector3.Distance(s.Top, top) < Ropes.SameTopDistance);
            if (found == null) return false;
            pos = found.Pos;
            rot = found.Rot;
            return true;
        }

        // Written only when the game itself saves, so the file always matches the save it sits beside.
        internal static void Save(string saveName)
        {
            if (string.IsNullOrEmpty(saveName)) return;
            Directory.CreateDirectory(SaveDir);
            string path = Path.Combine(SaveDir, saveName + ".json");
            if (Records.Count == 0 && bottomSpots.Count == 0)
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            var data = new HaulSaveData { Records = Records, BottomSpots = bottomSpots };
            File.WriteAllText(path, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            TravoisExpandedMod.Debug($"Saved {Records.Count} tied travois for {saveName}");
        }

        internal static void Load(string saveName)
        {
            Records.Clear();
            bottomSpots.Clear();
            if (string.IsNullOrEmpty(saveName)) return;
            string path = Path.Combine(SaveDir, saveName + ".json");
            if (!File.Exists(path)) return;
            try
            {
                string json = File.ReadAllText(path);
                // older files are just the records, newer ones also carry the bottom spots
                if (json.Contains("\"Records\""))
                {
                    var data = JsonSerializer.Deserialize<HaulSaveData>(json);
                    if (data != null)
                    {
                        if (data.Records != null) Records = data.Records;
                        if (data.BottomSpots != null) bottomSpots = data.BottomSpots;
                    }
                }
                else
                {
                    var loaded = JsonSerializer.Deserialize<Dictionary<string, HaulRecord>>(json);
                    if (loaded != null) Records = loaded;
                }
                TravoisExpandedMod.Debug($"Loaded {Records.Count} tied travois for {saveName}");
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
