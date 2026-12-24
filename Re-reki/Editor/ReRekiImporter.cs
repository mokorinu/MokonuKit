using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using UnityEditor;
using UnityEditor.Experimental;
using UnityEditor.PackageManager;
using static MokonuKit.ReReki.ReRekiHistory;

namespace MokonuKit.ReReki
{
    internal sealed class ReRekiImporter : AssetsModifiedProcessor
    {
        internal const string Root = "Assets/MokonuKit/Re-reki";
        const string Importing = "MokonuKit.ReReki.Importing";
        const string Pending = "MokonuKit.ReReki.Pending";
        const string PackagesReady = "MokonuKit.ReReki.PackagesReady";
        const string Manifest = "Packages/vpm-manifest.json";

        static DateTime _manifestTime;
        static string _packageName;

        [InitializeOnLoadMethod]
        static void Initialize()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;

            AssetDatabase.importPackageStarted += _ =>
            {
                _packageName = null;
                SessionState.SetBool(Importing, true);
            };
            AssetDatabase.importPackageCancelled += _ => SessionState.EraseBool(Importing);
            AssetDatabase.importPackageFailed += (_, _) => SessionState.EraseBool(Importing);
            AssetDatabase.importPackageCompleted += PackageCompleted;
            AssetDatabase.onImportPackageItemsCompleted += paths =>
                ReRekiHistory.instance.Record(Group(paths, Source.Package, _packageName));

            if (SessionState.GetString(Pending, "").Length > 0) EditorApplication.delayCall += FlushAdded;

            Events.registeredPackages += _ => QueuePackageScan();
            EditorApplication.focusChanged += focused =>
            {
                if (focused && File.GetLastWriteTimeUtc(Manifest) != _manifestTime) QueuePackageScan();
            };
            QueuePackageScan();
        }

        static void PackageCompleted(string path)
        {
            SessionState.EraseBool(Importing);
            // Unity が拡張子を外して渡した場合、名前末尾の「.1」などは残す。
            _packageName = path?.EndsWith(".unitypackage", StringComparison.OrdinalIgnoreCase) == true
                ? Path.GetFileNameWithoutExtension(path) : Path.GetFileName(path);
        }

        static bool IsAsset(string path) =>
            path.StartsWith("Assets/", StringComparison.Ordinal) &&
            path != Root && !path.StartsWith(Root + "/", StringComparison.Ordinal) &&
            !path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase);

        protected override void OnAssetsModified(string[] changedAssets, string[] addedAssets,
            string[] deletedAssets, AssetMoveInfo[] movedAssets)
        {
            if (addedAssets.Length == 0 || SessionState.GetBool(Importing, false)) return;

            // GUID 確定まで保留する。スクリプト追加時は途中でドメインが再読み込みされる。
            var paths = string.Join("\n", addedAssets.Where(IsAsset));
            if (paths.Length == 0) return;
            var pending = SessionState.GetString(Pending, "");
            if (pending.Length == 0) EditorApplication.delayCall += FlushAdded;
            SessionState.SetString(Pending, pending.Length == 0 ? paths : pending + "\n" + paths);
        }

        static void FlushAdded()
        {
            var pending = SessionState.GetString(Pending, "");
            SessionState.EraseString(Pending);
            if (pending.Length > 0) ReRekiHistory.instance.Record(Group(pending.Split('\n'), Source.Added, null));
        }

        static string Parent(string path) => path.Substring(0, path.LastIndexOf('/'));

        static string GroupRoot(string path, HashSet<string> added)
        {
            if (added != null)
            {
                var parent = Parent(path);
                while (parent != "Assets" && added.Contains(parent))
                {
                    path = parent;
                    parent = Parent(parent);
                }
                return path;
            }

            int slash = path.IndexOf('/', "Assets/".Length);
            return slash < 0 ? "Assets" : path.Substring(0, slash);
        }

        // パッケージは配布先別、通常の追加は一緒に作られたフォルダ別にまとめる。
        internal static IEnumerable<Entry> Group(string[] paths, Source source, string package)
        {
            var added = source == Source.Added ? new HashSet<string>(paths) : null;
            var folders = new Dictionary<string, string>();
            foreach (var path in paths)
            {
                if (!IsAsset(path) || AssetDatabase.IsValidFolder(path)) continue;
                if (source == Source.Added && string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets))) continue;

                var key = GroupRoot(path, added);
                var folder = Parent(path);
                if (folders.TryGetValue(key, out var common))
                {
                    while (folder != common && !folder.StartsWith(common + "/", StringComparison.Ordinal))
                        common = Parent(common);
                    folder = common;
                }
                folders[key] = folder;
            }

            var time = DateTime.UtcNow.Ticks;
            foreach (var (key, folder) in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                var asset = source == Source.Added && Parent(key) == folder ? key : folder;
                var title = string.IsNullOrEmpty(package) ? Path.GetFileName(asset) : package;
                yield return new Entry(title, folder, time, source);
            }
        }

        [DataContract]
        sealed class VpmManifest
        {
            [DataMember(Name = "dependencies")] public Dictionary<string, object> Dependencies = null;
            [DataMember(Name = "locked")] public Dictionary<string, object> Locked = null;
        }

        static void QueuePackageScan()
        {
            EditorApplication.delayCall -= ScanPackages;
            EditorApplication.delayCall += ScanPackages;
        }

        internal static void ScanPackages()
        {
            var stamp = File.GetLastWriteTimeUtc(Manifest);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(Manifest))
            {
                try
                {
                    var settings = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };
                    var serializer = new DataContractJsonSerializer(typeof(VpmManifest), settings);
                    using var stream = File.OpenRead(Manifest);
                    var vpm = (VpmManifest)serializer.ReadObject(stream);
                    if (vpm?.Dependencies != null) ids.UnionWith(vpm.Dependencies.Keys);
                    if (vpm?.Locked != null) ids.UnionWith(vpm.Locked.Keys);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SerializationException)
                {
                    // VPM の書き込み中は、前回の分類を維持する。
                    return;
                }
            }
            ReRekiHistory.instance.SyncPackages(ids, !SessionState.GetBool(PackagesReady, false));
            SessionState.SetBool(PackagesReady, true);
            _manifestTime = stamp;
        }
    }
}
