using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceMMO
{
    public sealed partial class SectorWindow : EditorWindow
    {
        private static readonly string[] Names = { "Станция", "Безопасная зона", "Вход в сектор", "Объект" };
        private static readonly Color[] Colors = { new(1,.72f,.28f), new(.21f,.9f,.77f), new(.48f,.73f,1), new(.85f,.63f,1) };
        private static readonly Color Grid = new(.13f,.23f,.31f);
        [SerializeField] private SectorDefinition source, draft;
        [SerializeField] private int selected = -1;
        [SerializeField] private System.Collections.Generic.List<string> reverseRequests = new();
        private SectorDefinition[] catalog;
        private string query = "";
        private Vector2 listScroll, inspectorScroll, pan, grab;
        private int tool = -1, drag;
        private static readonly string[] ObjectTypes = new[] { "Все типы" }.Concat(SpaceObjectWindow.Types).ToArray();
        private SpaceObjectDefinition[] objects;
        private SpaceObjectDefinition pending;
        private bool picking;
        private string search = "";
        private int typeFilter;
        private Vector2 resultsScroll;
        private float zoom = 1;
        private int step = 1;
        private PrototypeFlight flight;
        private SectorDefinition active;

        [MenuItem("SpaceMMO/Секторы")]
        public static void Open()
        {
            var w = GetWindow<SectorWindow>("Секторы");
            w.minSize = new Vector2(940,555);
            w.Show();
        }

        private void OnEnable()
        {
            wantsMouseMove = true;
            labels = EditorPrefs.GetInt(Pref+"Labels",0);
            radii = EditorPrefs.GetBool(Pref+"Radii",true);
            sort = EditorPrefs.GetInt(Pref+"Sort",0);
            ResetTree();
            if (draft) draft.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
            saveChangesMessage = "Сохранить изменения сектора?";
            Undo.undoRedoPerformed += UndoTree;
            EditorApplication.hierarchyChanged += ResolveScene;
            EditorApplication.playModeStateChanged += ModeChanged;
            EditorApplication.projectChanged += Refresh;
            Refresh();
            if (!draft) Load(active ? active : catalog.FirstOrDefault());
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= UndoTree;
            EditorApplication.hierarchyChanged -= ResolveScene;
            EditorApplication.playModeStateChanged -= ModeChanged;
            EditorApplication.projectChanged -= Refresh;
        }

        private void OnDestroy() { if (draft) DestroyImmediate(draft); }

        private void ModeChanged(PlayModeStateChange mode)
        {
            if (mode == PlayModeStateChange.EnteredEditMode) ResolveScene();
        }

        private void OnFocus() => ResolveScene();

        private void ResolveScene()
        {
            flight = FindAnyObjectByType<PrototypeFlight>();
            active = flight ? new SerializedObject(flight).FindProperty("sector").objectReferenceValue as SectorDefinition : null;
            Repaint();
        }

        private void Refresh()
        {
            ResolveScene();
            objects = AssetDatabase.FindAssets("t:SpaceObjectDefinition", new[] { "Assets" })
                .Select(id => AssetDatabase.LoadAssetAtPath<SpaceObjectDefinition>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(x => x).OrderBy(x => x.displayName).ToArray();
            if (tool == (int)SectorKind.Object && !pending) EndPlacement();
            catalog = AssetDatabase.FindAssets("t:SectorDefinition").Select(x =>
                AssetDatabase.LoadAssetAtPath<SectorDefinition>(AssetDatabase.GUIDToAssetPath(x)))
                .Where(x => x).OrderBy(x => x.title).ToArray();
            if (draft && source) hasUnsavedChanges = JsonUtility.ToJson(source) != JsonUtility.ToJson(draft);
            Repaint();
        }

        private bool CanLeave() => !hasUnsavedChanges ||
            EditorUtility.DisplayDialog("Черновик сектора","Отменить несохранённые изменения?", "Отменить изменения","Продолжить работу");

        private void Load(SectorDefinition asset)
        {
            GUI.FocusControl(null);
            if (draft) DestroyImmediate(draft);
            reverseRequests.Clear();
            source = asset;
            draft = asset ? Instantiate(asset) : CreateInstance<SectorDefinition>();
            draft.name = asset ? asset.name : "Новый сектор";
            draft.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
            if (!asset) { draft.title = draft.name; draft.description = ""; }
            ResetTree();
            EndPlacement();
            drag = 0;
            zoom = 1;
            pan = inspectorScroll = Vector2.zero;
            hasUnsavedChanges = !asset;
        }

        private void EnsureGateIds()
        {
            foreach (var gate in draft.points)
                if (gate.IsGate && string.IsNullOrEmpty(gate.gateId))
                    gate.gateId = System.Guid.NewGuid().ToString("N");
        }

        private bool CanReturn(SectorPoint exit, string originId) =>
            !exit.destinationSector || (exit.destinationSector == source &&
                (string.IsNullOrEmpty(exit.destinationGateId) || exit.destinationGateId == originId));

        private bool SaveReverseLinks()
        {
            var links = new System.Collections.Generic.Dictionary<SectorPoint, SectorPoint>();
            foreach (var gate in draft.points)
            {
                if (!gate.IsGate || !reverseRequests.Contains(gate.gateId)) continue;
                var target = gate.destinationSector;
                var exit = target ? target.FindGate(gate.destinationGateId) : null;
                if (target == source || exit == null || !CanReturn(exit, gate.gateId) ||
                    links.ContainsKey(exit) || !AssetDatabase.IsOpenForEdit(target))
                {
                    ShowNotification(new GUIContent($"Проверьте обратную связь у «{gate.Title}»"));
                    return false;
                }
                links.Add(exit, gate);
            }
            foreach (var pair in links)
            {
                var target = pair.Value.destinationSector;
                Undo.RecordObject(target, "Обратная связь врат");
                pair.Key.destinationSector = source;
                pair.Key.destinationGateId = pair.Value.gateId;
                EditorUtility.SetDirty(target);
                AssetDatabase.SaveAssetIfDirty(target);
            }
            reverseRequests.Clear();
            return true;
        }

        private static void Field(SerializedProperty p,string label,string tip)
                => SpaceUnitField.Draw(p, new GUIContent(label,tip),true);

        private void GateFields(SerializedProperty point, SectorPoint gate)
        {
            var sector = point.FindPropertyRelative("destinationSector");
            var id = point.FindPropertyRelative("destinationGateId");
            EditorGUI.BeginChangeCheck();
            Field(sector, "Сектор назначения", "Выберите сохранённый сектор");
            if (EditorGUI.EndChangeCheck())
            {
                id.stringValue = "";
                reverseRequests.Remove(gate.gateId);
            }
            var target = sector.objectReferenceValue as SectorDefinition;
            if (!target) return;
            if (target == source)
            {
                EditorGUILayout.HelpBox("Выберите другой сектор.", MessageType.Warning);
                return;
            }
            var gates = target.points.Where(g => g.IsGate && !string.IsNullOrEmpty(g.gateId))
                .OrderBy(g => g.Title).ToList();
            var labels = gates.Select(g => $"{g.Title}  (X {g.position.x:0.#}, Z {g.position.y:0.#})").ToList();
            labels.Insert(0, "Авто · встречные врата");
            int index = gates.FindIndex(g => g.gateId == id.stringValue) + 1;
            if (index == 0 && !string.IsNullOrEmpty(id.stringValue))
            {
                index = labels.Count;
                labels.Add("Врата удалены · запасной выход");
            }
            int next = EditorGUILayout.Popup("Портал назначения", index, labels.ToArray());
            if (next != index)
            {
                id.stringValue = next == 0 ? "" : gates[next - 1].gateId;
                reverseRequests.Remove(gate.gateId);
            }
            if (gates.Count == 0)
                EditorGUILayout.HelpBox("Поставьте врата в секторе назначения и сохраните его.", MessageType.Info);
            var exit = target.FindGate(id.stringValue);
            if (exit != null)
            {
                var key = point.FindPropertyRelative("gateId");
                if (!source)
                    EditorGUILayout.HelpBox("Сначала сохраните новый сектор для обратной связи.", MessageType.Info);
                else if (!string.IsNullOrEmpty(key.stringValue) && exit.destinationSector == source && exit.destinationGateId == key.stringValue)
                    EditorGUILayout.LabelField("Обратная связь настроена");
                else if (!CanReturn(exit, key.stringValue))
                    EditorGUILayout.HelpBox("У выбранных врат уже есть другой маршрут.", MessageType.Warning);
                else
                {
                    bool requested = reverseRequests.Contains(key.stringValue);
                    if (EditorGUILayout.ToggleLeft("Создать обратную связь при сохранении", requested) != requested)
                    {
                        if (string.IsNullOrEmpty(key.stringValue)) key.stringValue = System.Guid.NewGuid().ToString("N");
                        if (requested) reverseRequests.Remove(key.stringValue);
                        else reverseRequests.Add(key.stringValue);
                        hasUnsavedChanges = true;
                    }
                }
            }
            Field(point.FindPropertyRelative("destinationEntry"), "Запасной выход", "Номер точки входа, если врата удалены или автоопределение невозможно");
        }

        public override void SaveChanges()
        {
            if (Application.isPlaying) { ShowNotification(new GUIContent("Остановите игру перед сохранением")); return; }
            if (draft.Problem() is string error)
            {
                ShowNotification(new GUIContent(error));
                return;
            }
            EnsureGateIds();
            if (!source) { SaveCopy(); return; }
            if (draft.points.Any(g => g.IsGate && g.destinationSector == source))
            {
                ShowNotification(new GUIContent("Врата должны вести в другой сектор"));
                return;
            }
            if (!SaveReverseLinks()) return;
            Undo.RecordObject(source,"Сохранить сектор");
            var flags = source.hideFlags;
            draft.spawns = source.spawns;
            EditorUtility.CopySerialized(draft,source);
            source.hideFlags = flags;
            EditorUtility.SetDirty(source);
            AssetDatabase.SaveAssetIfDirty(source);
            base.SaveChanges();
            Refresh();
        }

        private void SaveCopy()
        {
            string path = EditorUtility.SaveFilePanelInProject("Сохранить новый сектор",draft.title,"asset",
                "Выберите имя файла","Assets/Configs/Sectors");
            if (string.IsNullOrEmpty(path)) return;
            if (AssetDatabase.LoadMainAssetAtPath(path))
            {
                ShowNotification(new GUIContent("Выберите свободное имя файла"));
                return;
            }
            if (source) draft.spawns = source.spawns;
            EnsureGateIds();
            var asset = Instantiate(draft);
            asset.AssignNewId();
            asset.hideFlags = HideFlags.None;
            asset.title = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset,path);
            Load(asset);
            Refresh();
            GUIUtility.ExitGUI();
        }

        private void Activate()
        {
            ResolveScene();
            if (!flight || !source || Application.isPlaying) return;
            using var obj = new SerializedObject(flight);
            obj.FindProperty("sector").objectReferenceValue = source;
            obj.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(flight.gameObject.scene);
            ResolveScene();
            ShowNotification(new GUIContent("Сектор назначен. Сохраните сцену (Ctrl+S)"));
        }

        private void OnGUI()
        {
            if (!draft) return;
            if (Event.current.type == EventType.KeyDown && EditorGUI.actionKey && Event.current.keyCode == KeyCode.S && hasUnsavedChanges)
            {
                Event.current.Use();
                SaveChanges();
            }
            Keys(Event.current);
            string issue = draft.Problem();
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("+ Новый", EditorStyles.toolbarButton) && CanLeave()) Load(null);
                if (GUILayout.Button("Сохранить копию",EditorStyles.toolbarButton)) SaveCopy();
                using (new EditorGUI.DisabledScope(!source || !hasUnsavedChanges))
                    if (GUILayout.Button("Сбросить",EditorStyles.toolbarButton) && CanLeave()) Load(source);
                GUILayout.FlexibleSpace();
                GUILayout.Label(hasUnsavedChanges ? "Черновик" : "Сохранено",EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(!hasUnsavedChanges || issue != null || Application.isPlaying))
                    if (GUILayout.Button("Сохранить",EditorStyles.toolbarButton)) SaveChanges();
                using (new EditorGUI.DisabledScope(!flight || !source || active == source || hasUnsavedChanges || issue != null || Application.isPlaying))
                    if (GUILayout.Button(!flight ? "Откройте OpenSpace" : active && source == active ? "В сцене" : "Назначить в сцену",EditorStyles.toolbarButton))
                        Activate();
            }
            float w = position.width, h = position.height;
            GUILayout.BeginArea(new Rect(8,30,179,h-40));
            GUILayout.Label("СЕКТОРЫ",EditorStyles.boldLabel);
            query = EditorGUILayout.TextField(query,EditorStyles.toolbarSearchField);
            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            foreach (var a in catalog)
            {
                if (!a || a.title.IndexOf(query,System.StringComparison.OrdinalIgnoreCase)<0) continue;
                if (GUILayout.Toggle(a == source,new GUIContent((a==active?"●  ":"")+a.title,AssetDatabase.GetAssetPath(a)),
                    "Button",GUILayout.Height(27)) && a != source && CanLeave()) Load(a);
            }
            EditorGUILayout.EndScrollView();
            if (source && GUILayout.Button("Показать файл")) EditorGUIUtility.PingObject(source);
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(w-281,30,272,h-38));
            Panel();
            GUILayout.EndArea();

            Rect area = new(196,66,w-489,h-183);
            GUILayout.BeginArea(new Rect(area.x,30,area.width,31));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Добавить объект",GUILayout.Height(26)))
                {
                    GUI.FocusControl(null);
                    EndPlacement();
                    picking = true;
                    search = "";
                    typeFilter = 0;
                    resultsScroll = Vector2.zero;
                    Repaint();
                }
                int mode = EditorGUILayout.Popup(labels,new[]{"Имена: важные","Имена: все","При наведении","Выделенные","Без имён"},GUILayout.Width(119),GUILayout.Height(26));
                if (mode!=labels) EditorPrefs.SetInt(Pref+"Labels",labels=mode);
                bool show = GUILayout.Toggle(radii,"Радиусы","Button",GUILayout.Width(72),GUILayout.Height(26));
                if (show!=radii) EditorPrefs.SetBool(Pref+"Radii",radii=show);
                step = EditorGUILayout.IntPopup(step,new[]{"Без привязки","Шаг 100 м","Шаг 500 м","Шаг 1 км"},new[]{0,1,5,10},GUILayout.Width(104),GUILayout.Height(26));
            }
            GUILayout.EndArea();
            Map(area);
            var help = new Rect(area.x,h-112,area.width,68);
            EditorGUI.DrawRect(help,new Color(.08f,.13f,.18f));
            GUI.Label(new Rect(help.x+8,help.y+2,help.width-16,65),
                "ЛКМ: выбор / перенос / рамка    ПКМ: сдвиг    Колесо: масштаб\n"+
                "Ctrl + клик: ± объект    Shift + клик: диапазон в списке\n"+
                "F / двойной клик: центр    Esc: снять выбор / отменить установку\n"+
                "Ctrl+D: копия    Delete: удалить    Ctrl+Z: отменить    Ctrl+S: сохранить",EditorStyles.whiteMiniLabel);
            EditorGUI.HelpBox(new Rect(area.x,h-41,area.width,36),issue ??
                (tool>=0 ? (pending ? pending.displayName : Names[tool])+" · Щёлкните на карте" :
                isolate ? "Показаны только выбранные объекты" :
                "Жёлтый круг — док, бирюзовый — защита. Глаз и замок действуют только в редакторе."),
                issue != null ? MessageType.Error : MessageType.Info);
        }

        private void EndPlacement()
        {
            picking = false;
            pending = null;
            tool = -1;
            inspectorScroll = Vector2.zero;
        }

        private void ObjectPicker()
        {
            GUILayout.Label("КОСМИЧЕСКИЕ ОБЪЕКТЫ", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            typeFilter = EditorGUILayout.Popup(typeFilter, ObjectTypes);
            if (EditorGUI.EndChangeCheck())
            {
                pending = null;
                tool = -1;
                resultsScroll = Vector2.zero;
            }
            GUILayout.Label("Поиск по названию или ID", EditorStyles.miniLabel);
            using (var list = new EditorGUILayout.ScrollViewScope(resultsScroll))
            {
                resultsScroll = list.scrollPosition;
                int count = 0;
                string term = search.Trim();
                foreach (var asset in objects)
                {
                    if (!asset || (typeFilter != 0 && (int)asset.type + 1 != typeFilter) ||
                        !CatalogSidebar<SpaceObjectDefinition>.Matches(asset.displayName, asset.id, term)) continue;
                    count++;
                    string type = asset.type == SpaceObjectType.Custom ? asset.customType : SpaceObjectWindow.Types[(int)asset.type];
                    if (GUILayout.Toggle(pending == asset, new GUIContent(asset.displayName + "   ·   " + type, asset.description),
                        "Button", GUILayout.Height(30)) && pending != asset)
                    {
                        GUI.FocusControl(null);
                        pending = asset;
                        tool = (int)SectorKind.Object;
                    }
                }
                if (count == 0) EditorGUILayout.HelpBox(objects.Length == 0 ?
                    "Создайте первую карточку в окне «Космические объекты»." : "Ничего не найдено. Измените поиск или тип.", MessageType.Info);
            }
            if (GUILayout.Button("Открыть космические объекты", GUILayout.Height(24))) SpaceObjectWindow.Open();
            GUILayout.Space(8);
            GUILayout.Label("ТОЧКИ И ЗОНЫ (СПАВН И БАЗЫ)", EditorStyles.boldLabel);
            for (int i = 0; i < (int)SectorKind.Object; i++)
            {
                string label = i == 0 ? "Базовая станция"
                    : i == (int)SectorKind.Entry ? "Точка спавна (Вход)"
                    : Names[i];
                if (!GUILayout.Toggle(tool == i, label, "Button", GUILayout.Height(24))) continue;
                pending = null;
                tool = i;
            }
        }

        private void Inspector()
        {
            using var so = new SerializedObject(draft);
            float old = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 115;
            if (selected < 0)
            {
                Field(so.FindProperty("title"),"Название","Заголовок на карте M");
                Field(so.FindProperty("description"),"Описание","Заметки о секторе");
                var size = so.FindProperty("size");
                EditorGUILayout.LabelField("Размер, км   /   X × Z",EditorStyles.boldLabel);
                size.vector2Value = Coordinates(size.vector2Value);
                GUILayout.Space(10);
                GUILayout.Label("КОСМОС И СВЕТ",EditorStyles.boldLabel);
                Field(so.FindProperty("skybox"),"Небо","Материал Skybox. Оставьте пустым для одноцветного фона.");
                Field(so.FindProperty("background"),"Фон","Цвет космоса без Skybox");
                Field(so.FindProperty("sunlight"),"Свет","Цвет направленного света");
                Field(so.FindProperty("intensity"),"Яркость","Интенсивность света");
                Field(so.FindProperty("sunAngles"),"Углы света","Наклон и поворот в градусах");
            }
            else
            {
                var point = so.FindProperty("points").GetArrayElementAtIndex(selected);
                var p = draft.points[selected];
                GUILayout.Label("Выбранный объект",EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Тип", p.kind == SectorKind.Object ? p.definition ? p.definition.displayName : p.category : Names[(int)p.kind]);
                if (!p.definition || p.overrideName) Field(point.FindPropertyRelative("title"),"Название","Имя на карте");
                var pos = point.FindPropertyRelative("position");
                pos.vector2Value = Coordinates(pos.vector2Value);
                if (p.kind == SectorKind.Entry)
                    Field(point.FindPropertyRelative("heading"),"Курс, °","0 — вверх, 90 — вправо. Первый вход используется в одиночной игре.");
                if (p.kind == SectorKind.Object && p.definition && p.definition.type == SpaceObjectType.Gate)
                {
                    GateFields(point, p);
                }
                else if (p.IsSafe)
                    Field(point.FindPropertyRelative("radius"),"Защита, км","Радиус запрета огня");
                if (p.kind == SectorKind.Station)
                {
                    Field(point.FindPropertyRelative("dock"),"Док, км","Радиус для клавиши B");
                    var model = point.FindPropertyRelative("model");
                    model.objectReferenceValue = EditorGUILayout.ObjectField(new GUIContent("Модель","Пусто — станция из OpenSpace"),
                        model.objectReferenceValue,typeof(GameObject),false);
                }
                if (p.kind == SectorKind.Object)
                {
                    var reference = point.FindPropertyRelative("definition");
                    Field(reference,"Карточка","Перетащите файл из каталога космических объектов");
                    if (GUILayout.Button("Выбрать из каталога"))
                    {
                        var menu = new GenericMenu();
                        foreach (var guid in AssetDatabase.FindAssets("t:SpaceObjectDefinition"))
                        {
                            var asset = AssetDatabase.LoadAssetAtPath<SpaceObjectDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                            menu.AddItem(new GUIContent(asset.displayName),p.definition==asset,()=>
                            {
                                Undo.RecordObject(draft,"Выбрать карточку");
                                p.definition = asset;
                                hasUnsavedChanges = true;
                                Repaint();
                            });
                        }
                        menu.AddItem(new GUIContent("+ Создать объект"),false,SpaceObjectWindow.Open);
                        menu.ShowAsContext();
                    }
                    if (p.definition)
                    {
                        Field(point.FindPropertyRelative("overrideName"),"Своё имя","Заменить имя из каталога");
                        Field(point.FindPropertyRelative("overrideElevation"),"Своя высота Y","Переопределить слой глубины для этой точки");
                        if (p.overrideElevation) Field(point.FindPropertyRelative("elevation"),"Высота Y, км","< 0 — ниже плоскости кораблей, > 0 — выше");
                        if (p.IsDock) Field(point.FindPropertyRelative("dock"),"Док, км","Радиус стыковки");
                    }
                    else Field(point.FindPropertyRelative("model"),"Префаб","Модель без карточки");
                    if (GUILayout.Button("Каталог объектов")) SpaceObjectWindow.Open();
                }
                if (GUILayout.Button("Удалить объект"))
                {
                    EditorGUIUtility.labelWidth = old;
                    DeleteSelection();
                    GUIUtility.ExitGUI();
                }
            }
            if (so.ApplyModifiedProperties()) hasUnsavedChanges=true;
            EditorGUIUtility.labelWidth = old;
        }

        private static Vector2 Coordinates(Vector2 v)
        {
            using var row = new EditorGUILayout.HorizontalScope();
            GUILayout.Label("X",GUILayout.Width(15));
            v.x=SpaceUnitField.Edit(v.x, GUIContent.none, GUILayout.MinWidth(45));
            GUILayout.Label("Z",GUILayout.Width(15));
            v.y=SpaceUnitField.Edit(v.y, GUIContent.none, GUILayout.MinWidth(45));
            return v;
        }

        internal static void DrawSector(SectorDefinition draft, Rect area, Rect bounds, float k, int selected,
            System.Func<Vector2,Vector2> Screen, SectorWindow editor = null)
        {
            var e = Event.current;
            var size = draft.size;
            if (e.type==EventType.Repaint)
            {
                EditorGUI.DrawRect(bounds,Color.Lerp(draft.background,new Color(.055f,.12f,.18f),.65f));
                float step=Mathf.Pow(2,Mathf.Ceil(Mathf.Log(30/k,2)));
                for (int axis=0;axis<2;axis++)
                {
                    float half=size[axis]*.5f;
                    for (int j=-Mathf.FloorToInt(half/step);j<=half/step;j++)
                    {
                        Vector2 pt=Screen(axis==0 ? new Vector2(j*step,0) : new Vector2(0,j*step));
                        EditorGUI.DrawRect(axis==0 ? new Rect(pt.x,bounds.y,1,bounds.height) :
                            new Rect(bounds.x,pt.y,bounds.width,1),j==0 ? Grid*2 : Grid);
                    }
                }
                Handles.BeginGUI();
                var old=Handles.color;
                Handles.color=Color.gray;
                Handles.DrawWireCube(bounds.center,bounds.size);
                for (int i=0;i<draft.points.Count;i++)
                {
                    var p=draft.points[i];
                    Vector2 pt=Screen(p.position);
                    if (editor && !editor.Visible(i)) continue;
                    bool showRadius = !editor || editor.radii;
                    if (editor && showRadius && p.definition && !p.definition.backdrop)
                    {
                        Handles.color = new Color(.6f,.75f,1f,.45f);
                        if (p.definition.radius>0) Handles.DrawWireDisc(pt,Vector3.forward,p.definition.radius*k);
                        if (p.definition.gravity) Handles.DrawWireDisc(pt,Vector3.forward,p.definition.gravityRadius*k);
                    }
                    if (p.IsSafe && showRadius)
                    {
                        Handles.color=new Color(.2f,.9f,.75f,.13f);
                        Handles.DrawSolidDisc(pt,Vector3.forward,p.radius*k);
                        Handles.color=Colors[1];
                        Handles.DrawWireDisc(pt,Vector3.forward,p.radius*k);
                        if (p.IsDock)
                        {
                            Handles.color=Colors[0];
                            Handles.DrawWireDisc(pt,Vector3.forward,p.dock*k);
                        }
                    }
                    else if (p.kind==SectorKind.Entry)
                    {
                        Handles.color=Colors[2];
                        var direction = Quaternion.Euler(0,0,p.heading);
                        var tip = (Vector3)pt + direction * Vector3.down * 22;
                        Handles.DrawAAPolyLine(2f, pt, tip);
                        Handles.DrawAAPolyLine(2f,tip+direction*new Vector3(-5,7),tip,tip+direction*new Vector3(5,7));
                    }
                    var type = p.definition ? p.definition.type : SpaceObjectType.Custom;
                    Handles.color = p.IsDock ? Colors[0] : type switch
                    {
                        SpaceObjectType.Planet => new Color(.28f,.65f,1f),
                        SpaceObjectType.Star => Color.yellow,
                        SpaceObjectType.Asteroid => new Color(.8f,.8f,.85f),
                        SpaceObjectType.Decoration => Color.gray,
                        _ => Colors[(int)p.kind]
                    };
                    Vector3 c = pt, x = Vector3.right*5, y = Vector3.up*5;
                    if (p.IsDock) Handles.DrawAAConvexPolygon(c-x-y,c+x-y,c+x+y,c-x+y);
                    else if (p.IsGate) Handles.DrawWireDisc(c,Vector3.forward,7,3);
                    else if (type==SpaceObjectType.Asteroid) Handles.DrawAAConvexPolygon(c-x,c+y,c+x,c-y);
                    else if (type==SpaceObjectType.Star)
                    {
                        for (int n=0;n<4;n++)
                        {
                            var ray=Quaternion.Euler(0,0,n*45)*x*1.6f;
                            Handles.DrawAAPolyLine(2,c-ray,c+ray);
                        }
                    }
                    else Handles.DrawSolidDisc(pt,Vector3.forward,type==SpaceObjectType.Decoration?3:5);
                    if (editor ? editor.selection.Contains(i) : i==selected)
                    {
                        Handles.color=Color.white;
                        Handles.DrawWireDisc(pt,Vector3.forward,10,2);
                    }
                }
                Handles.color=old;
                Handles.EndGUI();
            }
            for (int i=0;i<draft.points.Count;i++)
            {
                var p=draft.points[i];
                Vector2 pt=Screen(p.position);
                if (editor)
                {
                    if (!editor.Visible(i)) continue;
                    bool important = p.IsDock || p.IsGate || p.kind==SectorKind.Entry ||
                        (p.definition && p.definition.type==SpaceObjectType.Planet);
                    if (!(editor.labels switch
                    {
                        0 => important || editor.hover==i || editor.selection.Contains(i),
                        1 => true, 2 => editor.hover==i, 3 => editor.selection.Contains(i), _ => false
                    })) continue;
                }
                float shift = 13;
                float x = pt.x+shift;
                if (x + EditorStyles.whiteLabel.CalcSize(new GUIContent(p.Title)).x > area.width)
                    x = Mathf.Max(0, pt.x-shift-EditorStyles.whiteLabel.CalcSize(new GUIContent(p.Title)).x);
                float width = Mathf.Min(area.width,EditorStyles.whiteLabel.CalcSize(new GUIContent(p.Title)).x+8);
                var label = new Rect(Mathf.Clamp(x,0,area.width-width),pt.y-10,width,20);
                if (editor && editor.hover==i) EditorGUI.DrawRect(label,new Color(.03f,.08f,.13f,.96f));
                GUI.Label(label,p.Title,EditorStyles.whiteLabel);
            }
        }

        private void Map(Rect area)
        {
            EditorGUI.DrawRect(area,new Color(.035f,.055f,.085f));
            GUI.BeginGroup(area);
            var e=Event.current;
            Vector2 mouse=e.mousePosition, size=Vector2.Max(draft.size,Vector2.one*40);
            float k = Mathf.Min((area.width-56)/size.x,(area.height-56)/size.y)*zoom;
            if (focusNext && selected>=0)
            {
                var center=Vector2.zero;
                foreach (int i in selection) center+=draft.points[i].position;
                pan=-Flip(center/selection.Count)*k;
                focusNext=false;
            }
            Vector2 middle=area.size*.5f, origin=middle+pan;
            Vector2 Flip(Vector2 v)=>new(v.x,-v.y);
            Vector2 Screen(Vector2 v)=>origin+Flip(v)*k;
            Vector2 world=Flip((mouse-origin)/k);
            Vector2 Snap(Vector2 v)=>step > 0 ? new Vector2(Mathf.Round(v.x/step),Mathf.Round(v.y/step))*step : v;
            Rect bounds=new(origin-size*k*.5f,size*k);
            bool inside=new Rect(Vector2.zero,area.size).Contains(mouse);
            hover=-1;
            float best=145;
            if (inside)
                for (int i=draft.points.Count-1;i>=0;i--)
                {
                    float d=(Screen(draft.points[i].position)-mouse).sqrMagnitude;
                    if (d>=best || !Visible(i)) continue;
                    best=d;
                    hover=i;
                }
            DrawSector(draft, area, bounds, k, selected, Screen, this);
            if (drag==3) EditorGUI.DrawRect(Box,new Color(.2f,.75f,1,.28f));
            GUI.Label(new Rect(8,4,area.width-16,22),$"{size.x * SpaceUnits.Kilometres:0.##} × {size.y * SpaceUnits.Kilometres:0.##} км     {zoom:0.0}×"+
                (inside ? $"      X {world.x * SpaceUnits.Kilometres:0.##}    Z {world.y * SpaceUnits.Kilometres:0.##}" : ""),EditorStyles.whiteMiniLabel);
            if (inside && tool >= 0 && bounds.Contains(mouse) && e.type == EventType.Repaint)
            {
                var cursor = Screen(Snap(world));
                EditorGUI.DrawRect(new Rect(cursor.x-9,cursor.y,18,1),Colors[tool]);
                EditorGUI.DrawRect(new Rect(cursor.x,cursor.y-9,1,18),Colors[tool]);
            }
            if (e.type==EventType.MouseMove) Repaint();
            if (inside && e.type==EventType.ScrollWheel)
            {
                float next=Mathf.Clamp(zoom*Mathf.Pow(1.1f,-e.delta.y),1,10);
                pan=next==1 ? Vector2.zero : mouse-middle-(mouse-origin)*(next/zoom);
                zoom=next;
                e.Use();
            }
            if (e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape) { EndPlacement(); e.Use(); }
            if (inside && e.type==EventType.MouseDown)
            {
                GUI.FocusControl(null);
                if (e.button!=0) drag=2;
                else if (tool>=0 && bounds.Contains(mouse))
                {
                    Undo.RecordObject(draft,"Добавить объект");
                    var p=new SectorPoint { kind=(SectorKind)tool, definition=pending, title=pending ? pending.displayName : Names[tool]+" "+(draft.points.Count+1),position=Snap(world) };
                    draft.points.Add(p);
                    isolate=false;
                    SelectPoint(draft.points.Count-1);
                    tab=2;
                    EndPlacement();
                    hasUnsavedChanges=true;
                }
                else if (hover>=0)
                {
                    EndPlacement();
                    if (EditorGUI.actionKey || e.shift) SelectPoint(hover,true);
                    else
                    {
                        if (!selection.Contains(hover)) SelectPoint(hover);
                        Sync(hover);
                        if (e.clickCount==2) focusNext=true;
                        grab=draft.points[hover].position-world;
                        moved=false;
                        if (Editable) drag=1;
                    }
                    tab=selection.Count==1 && !EditorGUI.actionKey && !e.shift ? 2 : 1;
                }
                else
                {
                    if (!EditorGUI.actionKey && !e.shift) SelectPoint(-1);
                    boxStart=boxEnd=mouse;
                    drag=3;
                }
                e.Use();
                Repaint();
            }
            if (drag!=0 && e.type==EventType.MouseDrag)
            {
                if (drag==2) pan+=e.delta;
                else if (drag==3) boxEnd=mouse;
                else if (Editable)
                {
                    if (!moved) Undo.RegisterCompleteObjectUndo(draft,"Перенести объекты");
                    moved=true;
                    MoveGroup(Snap(world+grab)-draft.points[selected].position);
                    hasUnsavedChanges=true;
                }
                e.Use();
                Repaint();
            }
            if (e.rawType==EventType.MouseUp)
            {
                if (drag==3 && Box.size.sqrMagnitude>9)
                {
                    for (int i=0;i<draft.points.Count;i++)
                        if (Visible(i) && !locked.Contains(i) && Box.Contains(Screen(draft.points[i].position))) selection.Add(i);
                    Sync(selected);
                    tab=1;
                    Repaint();
                }
                drag=0;
            }
            GUI.EndGroup();
        }
    }
}
