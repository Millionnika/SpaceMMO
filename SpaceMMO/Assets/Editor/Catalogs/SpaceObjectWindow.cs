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
                SpaceUnitField.Draw(so.FindProperty(key), new GUIContent(label,tip));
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
            EditorGUILayout.LabelField("Физика и гравитация",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Радиус задаёт размер тела в километрах и масштаб модели (модель в 1 ед = 100 м). Гравитация и столкновения работают на сервере симуляции.",MessageType.None);
            Field("radius","Радиус тела, км","0 — тело без физики. Радиус также масштабирует 3D-модель: 1 ед = 100 м.");
            Field("physics","Столкновения","Корабль упрётся в тело и не пролетит сквозь него.");
            Field("isTrigger","Триггер","Помечает коллайдер как триггер — физика Unity пропустит корабль, останется симуляционная проверка.");
            Field("collisionRestitution","Отскок","0 — мягкая остановка у поверхности, 1 — упругий отскок.");
            Field("showCollisionSphere","Шар столкновения (визуал)","Показывать шар границы только для планет и сферических объектов. Остальные используют невидимый коллайдер модели.");
            EditorGUILayout.LabelField("Вращение",EditorStyles.boldLabel);
            Field("spinSpeed","Скорость вращения, °/с","Градусов в секунду вокруг оси. 0 — тело неподвижно.");
            Field("spinAxis","Ось вращения","Обычно Y (вертикаль) или X/Z для астероидов.");
            Field("spinPhase","Начальный угол, °","Смещение стартового поворота, чтобы разнородить одинаковые тела.");
            EditorGUILayout.LabelField("Гравитация",EditorStyles.boldLabel);
            Field("gravity","Притягивать корабль","Включает зону притяжения: корабль тянет к телу внутри зоны действия.");
            Field("gravityStrength","Сила притяжения, км/с²","Ускорение у поверхности тела (км/с²). Больше — сильнее рывок.");
            Field("gravityRadius","Зона действия, км","Дальность, на которой тело тянет корабль. За ней — не тянет.");
            Field("gravityFalloff","Слабение с расстоянием","2 — обратные квадраты (реальность), больше — сила падает быстрее.");
            Field("gravityMaxAccel","Макс. ускорение, км/с²","Потолок рывка: гравитация не может разогнать корабль сильнее.");
            Field("gravitySoftening","Сглаживание, км","Убирает бесконечный рост силы при подлёте вплотную к телу.");
            EditorGUILayout.LabelField("Визуализация зон",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Полупрозрачные шары показывают зоны тел. Альфа канала — прозрачность: 0 — невидимый шар, меньше — еле заметный.",MessageType.None);
            Field("gravityColor","Цвет зоны гравитации","RGB — цвет шара, A — прозрачность.");
            Field("collisionColor","Цвет шара столкновений","RGB — цвет шара, A — прозрачность (0 — полностью прозрачный).");
            EditorGUILayout.LabelField("Слои глубины и фона",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Корабли летают в плоскости Y = 0 (±250 м). Задайте высоту Y < 0 (ниже) или > 0 (выше), чтобы создать объёмную глубину.",MessageType.None);
            Field("elevation","Слой по высоте Y, км","0 — плоскость кораблей, отрицательное — ниже на фоне, положительное — выше.");
            var elevationProp = so.FindProperty("elevation");
            var layerProp = so.FindProperty("layer");
            var backdropProp = so.FindProperty("backdrop");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Плоскость (0)"))
                {
                    elevationProp.floatValue = 0f;
                    backdropProp.boolValue = false;
                    layerProp.intValue = 0;
                }
                if (GUILayout.Button("Ниже (-1,8)"))
                {
                    elevationProp.floatValue = -18f;
                    backdropProp.boolValue = true;
                    int b = LayerMask.NameToLayer(SpaceBody.BackdropLayer);
                    if (b >= 0) layerProp.intValue = b;
                }
                if (GUILayout.Button("Фон (-4)"))
                {
                    elevationProp.floatValue = -40f;
                    backdropProp.boolValue = true;
                    int b = LayerMask.NameToLayer(SpaceBody.BackdropLayer);
                    if (b >= 0) layerProp.intValue = b;
                }
                if (GUILayout.Button("Выше (+1)"))
                {
                    elevationProp.floatValue = 10f;
                    backdropProp.boolValue = true;
                    int b = LayerMask.NameToLayer(SpaceBody.BackdropLayer);
                    if (b >= 0) layerProp.intValue = b;
                }
            }
            bool wasBackdrop = backdropProp.boolValue;
            Field("backdrop","Слой фона","Визуальное тело без взаимодействия: проходит насквозь, цель выбрать нельзя.");
            if (!wasBackdrop && backdropProp.boolValue)
            {
                int b = LayerMask.NameToLayer(SpaceBody.BackdropLayer);
                if (b >= 0) layerProp.intValue = b;
                if (Mathf.Approximately(elevationProp.floatValue, 0f))
                    elevationProp.floatValue = -Mathf.Max(20f, so.FindProperty("radius").floatValue * 1.15f);
            }
            EditorGUILayout.LabelField("Игровой слой",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Слой GameObject в рантайме. При включённой галочке «Слой фона» принудительно ставится Backdrop.",MessageType.None);
            layerProp.intValue = EditorGUILayout.LayerField(new GUIContent("Игровой слой","Слой объекта в рантайме (Default, Backdrop и др.)"),layerProp.intValue);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Назначить Default"))
                {
                    layerProp.intValue = 0;
                    backdropProp.boolValue = false;
                }
                if (GUILayout.Button("Назначить Backdrop"))
                {
                    int backdropLayer = LayerMask.NameToLayer(SpaceBody.BackdropLayer);
                    if (backdropLayer >= 0) layerProp.intValue = backdropLayer;
                }
            }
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
