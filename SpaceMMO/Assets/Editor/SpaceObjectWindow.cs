using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    public sealed class SpaceObjectWindow : EditorWindow
    {
        private readonly CatalogSidebar<SpaceObjectDefinition> sidebar = new();
        private SpaceObjectDefinition[] catalog;
        [SerializeField] private SpaceObjectDefinition item;
        private Vector2 scroll;
        private Texture prefabPreview, iconPreview;
        private double nextPreviewPoll;
        internal static readonly string[] Types = { "Станция","Верфь","Турель","Астероид","Планета","Звезда","Шахта","Поселение","Врата","Маяк","Декорация","Свой тип" };
        private static readonly string[] Factions = { "Мирная","Пиратская","Нейтральная" };

        [MenuItem("SpaceMMO/Космические объекты")]
        public static void Open() => GetWindow<SpaceObjectWindow>("Космические объекты");

        private void OnEnable()
        {
            minSize = new Vector2(650,430);
            Refresh();
            if (!item) Select(catalog.FirstOrDefault());
        }

        private void OnProjectChange() => Refresh();

        // Превью грузятся асинхронно, поэтому кэшируем их вне OnGUI — иначе Layout и Repaint
        // видят разное число контролов и Unity выдаёт ошибку GUILayout.
        private void Update()
        {
            bool loading = false;
            prefabPreview = PreviewOf(item ? item.prefab : null, ref loading);
            iconPreview = PreviewOf(item ? item.icon : null, ref loading);
            if (loading && EditorApplication.timeSinceStartup >= nextPreviewPoll)
            {
                nextPreviewPoll = EditorApplication.timeSinceStartup + 0.2;
                Repaint();
            }
        }

        private static Texture PreviewOf(UnityEngine.Object asset, ref bool loading)
        {
            if (!asset) return null;
            var preview = AssetPreview.GetAssetPreview(asset);
            if (!preview && AssetPreview.IsLoadingAssetPreviews()) loading = true;
            return preview;
        }
        private void Refresh()
        {
            catalog = AssetDatabase.FindAssets("t:SpaceObjectDefinition",new[]{"Assets"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<SpaceObjectDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(x=>x).OrderBy(x=>x.displayName).ToArray();
        }

        private void Select(SpaceObjectDefinition next)
        {
            if (!CatalogSidebar<SpaceObjectDefinition>.CanLeave(item)) return;
            if (item && !AssetDatabase.Contains(item)) DestroyImmediate(item);
            item = next ? next : CreateInstance<SpaceObjectDefinition>();
            if (Event.current != null) GUI.FocusControl(null);
        }

        private bool Valid()
        {
            string title = item.displayName?.Trim() ?? "";
            return title.Length>0 && title.IndexOfAny(Path.GetInvalidFileNameChars())<0 &&
                !title.EndsWith(".") && (!item.prefab ? item.CanDock : PrefabUtility.IsPartOfPrefabAsset(item.prefab)) &&
                (item.type!=SpaceObjectType.Custom || !string.IsNullOrWhiteSpace(item.customType));
        }

        private void OnGUI()
        {
            if (!item) Select(null);
            using var row = new EditorGUILayout.HorizontalScope();
            sidebar.Draw(catalog,item,x=>x.displayName,x=>x.id,Select,Refresh,out bool create);
            if (create) Select(null);
            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            if (CatalogSidebar<SpaceObjectDefinition>.DrawActions(item, Valid(), refresh: Refresh))
                Select(CatalogSidebar<SpaceObjectDefinition>.CopyDraft(item));
            using var so = new SerializedObject(item);
            void Field(string key,string label,string tip) =>
                EditorGUILayout.PropertyField(so.FindProperty(key),new GUIContent(label,tip));
            GUILayout.Label("Карточка объекта",EditorStyles.boldLabel);
            Field("displayName","Название","Подпись на карте и под портретом");
            var type = so.FindProperty("type");
            type.enumValueIndex = EditorGUILayout.Popup("Тип",type.enumValueIndex,Types);
            if (type.enumValueIndex == (int)SpaceObjectType.Custom) Field("customType","Свой тип","Например, обсерватория");
            var faction = so.FindProperty("faction");
            faction.enumValueIndex = EditorGUILayout.Popup("Принадлежность",faction.enumValueIndex,Factions);
            Field("description","Описание","Информация об объекте");
            Field("prefab","3D-модель","Префаб из Project. Для станции доступна модель сцены.");
            Field("icon","Портрет 2D","Sprite. Пустое поле использует общий прицел.");
            Field("selectionRadius","Радиус выбора, км","Область клика в тактическом виде");
            Field("showOnMap","Показывать на M","Значок на карте сектора");
            so.ApplyModifiedProperties();
            if (item.CanDock) EditorGUILayout.HelpBox(item.Protected ? "Док с безопасной зоной" : "Пиратский док без автоматической защиты",MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (prefabPreview) GUILayout.Label(prefabPreview,GUILayout.Width(100),GUILayout.Height(100));
                if (iconPreview) GUILayout.Label(iconPreview,GUILayout.Width(100),GUILayout.Height(100));
            }
            bool saved = AssetDatabase.Contains(item);
            bool valid = Valid();
            if (!valid) EditorGUILayout.HelpBox("Укажите допустимое имя, тип и префаб. Для станции и верфи префаб необязателен.",MessageType.Warning);
            if (saved) return;
            using (new EditorGUI.DisabledScope(!valid))
                if (GUILayout.Button("Создать объект",GUILayout.Height(30)))
                {
                    string title = item.displayName.Trim();
                    const string root = "Assets/Configs/SpaceObjects";
                    if (!AssetDatabase.IsValidFolder(root)) AssetDatabase.CreateFolder("Assets/Configs","SpaceObjects");
                    string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(root,title));
                    if (string.IsNullOrEmpty(folder)) return;
                    item.id = Guid.NewGuid().ToString("N");
                    AssetDatabase.CreateAsset(item,folder+"/Object.asset");
                    AssetDatabase.SaveAssetIfDirty(item);
                    Refresh();
                }
        }
    }
}
