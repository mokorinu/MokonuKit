using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MokonuKit.ReReki;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static MokonuKit.ReReki.ReRekiHistory;

[assembly: AssemblyVersion(ReRekiWindow.Version + ".0")]
[assembly: AssemblyFileVersion(ReRekiWindow.Version + ".0")]
[assembly: AssemblyInformationalVersion(ReRekiWindow.Version)]
[assembly: AssemblyMetadata("MokonuKit.ReReki.Version", ReRekiWindow.Version)]

namespace MokonuKit.ReReki
{
    public sealed class ReRekiWindow : EditorWindow
    {
        internal const string Version = "0.1.1";
        const string StoreUrl = "https://mokonu.booth.pm/";
        const int DefaultMask = (1 << (int)Source.Package) | (1 << (int)Source.Vcc);
        static string FilterKey => "MokonuKit.ReReki.Sources." + Application.dataPath;

        static readonly Dictionary<Source, (string label, string hint)> Sources = new()
        {
            [Source.Package]   = ("UnityPackage", "Assets にインポートした .unitypackage"),
            [Source.Vcc]       = ("VCC", "VPM 管理のパッケージと依存先"),
            [Source.Upm]       = ("UPM", "Unity Package Manager で直接追加したパッケージ"),
            [Source.Added]     = ("ファイル追加", "Assets に追加、生成されたファイル"),
            [Source.Estimated] = ("既存フォルダ", "初回に取得した Assets 直下のフォルダ候補")
        };

        [SerializeField] string _query = "";
        readonly List<Entry> _rows = new();
        int _mask;
        ListView _list;
        Label _count, _empty;

        [MenuItem("Tools/もこぬキット/Re-reki")]
        public static void Open() => GetWindow<ReRekiWindow>("Re-reki");

        void OnEnable()
        {
            minSize = new Vector2(360, 210);
            ReRekiHistory.Changed += OnRecorded;
        }

        void OnDisable() => ReRekiHistory.Changed -= OnRecorded;
        void OnRecorded() => RefreshList(true);
        void OnProjectChange() => RefreshList(false);

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            var script = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
            var styles = AssetDatabase.LoadAssetAtPath<StyleSheet>(Path.ChangeExtension(script, ".uss"));
            if (styles != null) root.styleSheets.Add(styles);
            root.EnableInClassList("dark", EditorGUIUtility.isProSkin);

            var header = new VisualElement { name = "header" };
            header.Add(new Label("インポート履歴") { name = "title" });
            _count = new Label { name = "count" };
            header.Add(_count);
            var search = new ToolbarSearchField { name = "search", value = _query, tooltip = "アセット名・フォルダを検索" };
            search.RegisterValueChangedCallback(e =>
            {
                _query = e.newValue;
                RefreshList(true);
            });
            header.Add(search);
            root.Add(header);
            root.Add(CreateFilters());

            var columns = new VisualElement { name = "columns" };
            columns.Add(new Label("アセット名 / フォルダ") { name = "asset" });
            columns.Add(new Label("種類") { name = "kind" });
            columns.Add(new Label("インポート日 ↓") { name = "date" });
            root.Add(columns);

            _list = new ListView(_rows, 46, () => new Row(), (element, i) => ((Row)element).Bind(_rows[i]))
            {
                selectionType = SelectionType.None
            };
            root.Add(_list);
            _empty = new Label { name = "empty" };
            root.Add(_empty);
            root.Add(new Label("クリックでフォルダを開く　　※ フォルダの作成日時から推定") { name = "hint" });
            root.Add(new Button(() => Application.OpenURL(StoreUrl))
            {
                name = "storeFooter",
                text = $"©  もこぬストア    |    Re-reki {Version}    |    {StoreUrl}",
                tooltip = "もこぬストアをブラウザーで開く"
            });

            ReRekiHistory.instance.SampleExistingFolders();
            RefreshList(false);
        }

        VisualElement CreateFilters()
        {
            var bar = new VisualElement { name = "filters" };
            var selectAll = new Toggle { text = "すべて", name = "all" };
            var toggles = new Dictionary<Source, Toggle>();
            bar.Add(selectAll);

            int allMask = 0;
            foreach (var (source, info) in Sources)
            {
                int bit = 1 << (int)source;
                allMask |= bit;
                var toggle = new Toggle { text = info.label, name = source.ToString(), tooltip = info.hint };
                toggle.RegisterValueChangedCallback(e => Select(e.newValue ? _mask | bit : _mask & ~bit));
                toggles.Add(source, toggle);
                bar.Add(toggle);
            }
            selectAll.RegisterValueChangedCallback(e => Select(e.newValue ? allMask : 0));
            Select(EditorPrefs.GetInt(FilterKey, DefaultMask) & allMask, save: false);
            return bar;

            void Select(int mask, bool save = true)
            {
                _mask = mask;
                foreach (var (source, toggle) in toggles) toggle.SetValueWithoutNotify(IsSelected(source));
                selectAll.SetValueWithoutNotify(mask == allMask);
                selectAll.showMixedValue = mask != 0 && mask != allMask;
                if (!save) return;
                EditorPrefs.SetInt(FilterKey, mask);
                RefreshList(true);
            }
        }

        bool IsSelected(Source source) => (_mask & (1 << (int)source)) != 0;

        void RefreshList(bool scrollToTop)
        {
            if (_list == null) return;
            var query = _query.Trim();
            _rows.Clear();
            foreach (var entry in ReRekiHistory.instance.Entries)
            {
                if (!IsSelected(entry.source)) continue;
                if (query.Length == 0 || entry.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (entry.CurrentFolder() ?? entry.folder).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    _rows.Add(entry);
            }

            _count.text = _rows.Count + " 件";
            _list.style.display = _rows.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _empty.style.display = _rows.Count > 0 ? DisplayStyle.None : DisplayStyle.Flex;
            _empty.text = _mask == 0 ? "表示する種類を選択してください" :
                query.Length > 0 ? "一致する履歴がありません" : "選択した種類の履歴はまだありません";
            _list.RefreshItems();
            if (scrollToTop && _rows.Count > 0) _list.ScrollToItem(0);
        }

        sealed class Row : Button
        {
            readonly Label _name = new() { name = "asset" };
            readonly Label _source = new() { name = "source" };
            readonly Label _path = new() { name = "path" };
            readonly Label _date = new() { name = "date" };
            Entry _entry;

            internal Row()
            {
                AddToClassList("record");
                Add(new Image { image = EditorGUIUtility.IconContent("Folder Icon").image });
                var details = new VisualElement { name = "details" };
                details.Add(_name);
                details.Add(_path);
                Add(details);
                Add(_source);
                Add(_date);
                clicked += () =>
                {
                    var folder = _entry.CurrentFolder();
                    if (folder != null) OpenFolder(folder);
                    else Bind(_entry);
                };
            }

            internal void Bind(Entry entry)
            {
                _entry = entry;
                var folder = entry.CurrentFolder();
                var date = new DateTime(entry.utcTicks, DateTimeKind.Utc).ToLocalTime();
                bool estimate = entry.estimatedTime || entry.source == Source.Estimated;

                _name.text = entry.name;
                _path.text = folder ?? "見つかりません  " + entry.folder;
                _date.text = (estimate ? "※ " : "") + date.ToString("yyyy/MM/dd\nHH:mm:ss");
                _source.text = Sources[entry.source].label;
                _source.EnableInClassList("secondary", entry.source is Source.Estimated or Source.Added);
                tooltip = entry.name + "\n" + (folder ?? entry.folder);
                SetEnabled(folder != null);
            }
        }

        // Unity 2022.3 はフォルダを展開する API が非公開。利用できない場合は選択して強調表示する。
        static void OpenFolder(string path)
        {
            var folder = AssetDatabase.LoadMainAssetAtPath(path);
            if (!folder) return;
            var browser = typeof(EditorWindow).Assembly.GetType("UnityEditor.ProjectBrowser");
            if (browser != null)
            {
                const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var window = browser.GetField("s_LastInteractedProjectBrowser", flags)?.GetValue(null) as EditorWindow;
                if (!window) window = GetWindow(browser);
                window.Focus();
                try
                {
                    if (ShowFolder(window, folder.GetInstanceID()))
                    {
                        window.Repaint();
                        return;
                    }
                }
                catch (TargetInvocationException error)
                {
                    Debug.LogWarning("Re-reki: " + error.GetBaseException().Message);
                }
            }
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }

        static bool ShowFolder(EditorWindow window, int id)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var type = window.GetType();
            if (type.GetMethod("Initialized", flags)?.Invoke(window, null) is false)
                type.GetMethod("Init", flags)?.Invoke(window, null);

            var mode = type.GetField("m_ViewMode", flags)?.GetValue(window)?.ToString();
            if (mode == "TwoColumns")
            {
                var show = type.GetMethod("ShowFolderContents", flags);
                if (show == null) return false;
                show.Invoke(window, new object[] { id, true });
                return true;
            }

            if (mode != "OneColumn") return false;
            var tree = type.GetField("m_AssetTree", flags)?.GetValue(window);
            var data = tree?.GetType().GetProperty("data", flags);
            var expand = data?.PropertyType.GetMethod("SetExpanded", new[] { typeof(int), typeof(bool) });
            var frame = tree?.GetType().GetMethod("Frame", new[] { typeof(int), typeof(bool), typeof(bool) });
            if (expand == null || frame == null) return false;
            type.GetMethod("ClearSearch", flags)?.Invoke(window, null);
            frame.Invoke(tree, new object[] { id, true, false });
            expand.Invoke(data.GetValue(tree), new object[] { id, true });
            Selection.activeInstanceID = id;
            return true;
        }
    }
}
