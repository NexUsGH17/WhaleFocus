using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 只读体积清单。batchmode: -executeMethod BuildSizeReport.Run
/// </summary>
public static class BuildSizeReport
{
    const double BytesPerMb = 1024d * 1024d;
    static readonly string[] Exts = { ".vrm", ".fbx", ".png", ".jpg" };

    public static void Run()
    {
        var files = CollectFiles();
        var referenced = CollectReferencedPaths();

        long usedBytes = 0;
        long unusedBytes = 0;

        for (int i = 0; i < files.Count; i++)
        {
            FileEntry file = files[i];
            bool used = referenced.Contains(file.AssetPath);
            if (used) usedBytes += file.Bytes;
            else unusedBytes += file.Bytes;

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "SIZE {0} {1} {2}",
                Mb(file.Bytes),
                used ? "USED" : "UNUSED",
                file.AssetPath));
        }

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "SIZE TOTAL {0} used={1} unused={2} count={3}",
            Mb(usedBytes + unusedBytes),
            Mb(usedBytes),
            Mb(unusedBytes),
            files.Count));
    }

    struct FileEntry
    {
        public string AssetPath;
        public long Bytes;
    }

    static string Mb(long bytes)
    {
        return (bytes / BytesPerMb).ToString("0.00", CultureInfo.InvariantCulture);
    }

    static List<FileEntry> CollectFiles()
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        string models = Path.Combine(Application.dataPath, "Models");
        AddByExtension(map, models);
        AddAllExceptMeta(map, Path.Combine(models, "Textures"));

        var list = new List<FileEntry>(map.Count);
        foreach (var pair in map)
            list.Add(new FileEntry { AssetPath = pair.Key, Bytes = pair.Value });

        list.Sort((a, b) =>
        {
            int cmp = b.Bytes.CompareTo(a.Bytes);
            if (cmp != 0) return cmp;
            return string.Compare(a.AssetPath, b.AssetPath, StringComparison.OrdinalIgnoreCase);
        });
        return list;
    }

    static void AddByExtension(Dictionary<string, long> map, string dir)
    {
        if (!Directory.Exists(dir)) return;
        string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
        for (int i = 0; i < files.Length; i++)
        {
            if (!IsWantedExt(Path.GetExtension(files[i]))) continue;
            AddFile(map, files[i]);
        }
    }

    static void AddAllExceptMeta(Dictionary<string, long> map, string dir)
    {
        if (!Directory.Exists(dir)) return;
        string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
        for (int i = 0; i < files.Length; i++)
        {
            if (files[i].EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
            AddFile(map, files[i]);
        }
    }

    static bool IsWantedExt(string ext)
    {
        for (int i = 0; i < Exts.Length; i++)
        {
            if (string.Equals(ext, Exts[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static void AddFile(Dictionary<string, long> map, string fullPath)
    {
        string assetPath = ToAssetPath(fullPath);
        if (string.IsNullOrEmpty(assetPath)) return;
        map[assetPath] = new FileInfo(fullPath).Length;
    }

    static string ToAssetPath(string fullPath)
    {
        string full = Path.GetFullPath(fullPath).Replace('\\', '/');
        string data = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
        if (!full.StartsWith(data + "/", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(full, data, StringComparison.OrdinalIgnoreCase))
            return null;
        string rel = full.Substring(data.Length).TrimStart('/');
        return "Assets/" + rel;
    }

    static HashSet<string> CollectReferencedPaths()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] folders = { "Assets" };
        CollectFrom("t:Scene", folders, set, seen);
        CollectFrom("t:Prefab", folders, set, seen);
        CollectFrom("t:Material", folders, set, seen);
        return set;
    }

    static void CollectFrom(string filter, string[] folders, HashSet<string> set, HashSet<string> seen)
    {
        string[] guids = AssetDatabase.FindAssets(filter, folders);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path)) continue;
            if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
            if (!seen.Add(path)) continue;

            string[] deps = AssetDatabase.GetDependencies(path, true);
            for (int d = 0; d < deps.Length; d++)
            {
                if (string.Equals(deps[d], path, StringComparison.OrdinalIgnoreCase)) continue;
                set.Add(deps[d]);
            }
        }
    }
}
