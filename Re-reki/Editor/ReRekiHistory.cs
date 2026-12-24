using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace MokonuKit.ReReki
{
    [FilePath("UserSettings/MokonuKit/Re-reki.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ReRekiHistory : ScriptableSingleton<ReRekiHistory>
    {
        const int LimitPerSource = 100;
        const int FolderLimit = 30;

        // 保存済みの履歴とフィルターはこの番号を使う。
        internal enum Source { Package = 0, Added = 1, Estimated = 2, Vcc = 3, Upm = 4 }

        [Serializable]
        internal sealed class Entry
        {
            public long utcTicks;
            public string name;
            public string folder;
            public string guid;
            public Source source;
            public bool estimatedTime;

            public Entry(string name, string folder, long utcTicks, Source source)
            {
                this.name = name;
                this.folder = folder;
                this.utcTicks = utcTicks;
                this.source = source;
                guid = folder.StartsWith("Assets/", StringComparison.Ordinal) ? AssetDatabase.AssetPathToGUID(folder) : "";
            }

            public string CurrentFolder()
            {
                if (folder == "Assets") return folder;
                var path = string.IsNullOrEmpty(guid) ? folder : AssetDatabase.GUIDToAssetPath(guid);
                return !string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path) ? path : null;
            }
        }

        [SerializeField] List<Entry> _entries = new();
        [SerializeField] List<string> _installed = new();
        [SerializeField] bool _sampledBySource;

        public static event Action Changed;
        public IReadOnlyList<Entry> Entries => _entries;

        public void Record(IEnumerable<Entry> batch)
        {
            var added = batch.Take(LimitPerSource).ToList();
            if (added.Count == 0) return;

            _entries.RemoveAll(e => e.source == Source.Estimated &&
                added.Any(a => a.folder == e.folder || a.folder.StartsWith(e.folder + "/", StringComparison.Ordinal)));
            _entries.InsertRange(0, added);
            SaveHistory();
        }

        void SaveHistory()
        {
            _entries = _entries.GroupBy(e => e.source)
                .SelectMany(group => group.OrderByDescending(e => e.utcTicks).Take(LimitPerSource))
                .OrderByDescending(e => e.utcTicks).ToList();
            Save(true);
            Changed?.Invoke();
        }

        public void SyncPackages(HashSet<string> vpmIds, bool firstScan)
        {
            var installed = new HashSet<string>();
            var previous = new HashSet<string>(_installed);
            bool changed = false;
            var now = DateTime.UtcNow;

            foreach (var package in PackageInfo.GetAllRegisteredPackages())
            {
                if (package.source is PackageSource.BuiltIn or PackageSource.Unknown) continue;
                bool vcc = vpmIds.Contains(package.name);
                if (!vcc && !package.isDirectDependency) continue;

                var path = package.assetPath;
                if (string.IsNullOrEmpty(path) || !installed.Add(path)) continue;
                var source = vcc ? Source.Vcc : Source.Upm;
                if (previous.Contains(path))
                {
                    // VPM が Unity の登録後にマニフェストを書き換える場合がある。
                    var last = _entries.FirstOrDefault(e => e.folder == path);
                    if (last == null || last.source == source) continue;
                    last.source = source;
                }
                else
                {
                    var title = string.IsNullOrEmpty(package.displayName) ? package.name : package.displayName;
                    var estimate = firstScan && Directory.Exists(package.resolvedPath);
                    var time = estimate ? Directory.GetCreationTimeUtc(package.resolvedPath) : now;
                    _entries.Add(new Entry(title, path, time.Ticks, source) { estimatedTime = estimate });
                }
                changed = true;
            }

            if (!changed && previous.SetEquals(installed)) return;
            _installed = installed.ToList();
            SaveHistory();
        }

        static readonly HashSet<string> ContentFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            "Editor", "Scripts", "Runtime", "Materials", "Meshes", "Textures", "Prefabs", "Models",
            "Animations", "Shaders", "MAT", "TEX", "FBX"
        };

        public void SampleExistingFolders()
        {
            if (_sampledBySource) return;
            int available = FolderLimit - _entries.Count(e => e.source == Source.Estimated);
            var folders = new DirectoryInfo(Application.dataPath).EnumerateDirectories()
                .Where(d => d.Name != "MokonuKit" && d.Name != "Editor" && !d.Name.StartsWith(".", StringComparison.Ordinal))
                .OrderByDescending(d => d.CreationTimeUtc).Take(FolderLimit);

            foreach (var dir in folders)
            {
                if (available == 0) break;
                var root = "Assets/" + dir.Name;
                if (!AssetDatabase.IsValidFolder(root)) continue;
                if (_entries.Any(e => e.folder == root || e.folder.StartsWith(root + "/", StringComparison.Ordinal))) continue;

                // 「作者 / 商品」なら商品を開く。「商品 / Materials」なら商品に留める。
                var children = AssetDatabase.GetSubFolders(root);
                var folder = children.Length == 1 && !ContentFolders.Contains(Path.GetFileName(children[0]))
                    ? children[0] : root;
                _entries.Add(new Entry(Path.GetFileName(folder), folder, dir.CreationTimeUtc.Ticks, Source.Estimated));
                available--;
            }
            _sampledBySource = true;
            SaveHistory();
        }
    }
}
