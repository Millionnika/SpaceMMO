using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    public sealed class SpawnWindow : EditorWindow
    {
        [SerializeField] private SectorDefinition source, draft;
        [SerializeField] private int selected = -1;
        private SectorDefinition[] sectors;
        private MobDefinition[] mobs;
        private string[] names;
        private Vector2 sidebar, scroll, pan;
        private float zoom = 1;
        private int drag = -1;
        private bool placing, routing;
        private SpawnGroup copyFrom;
        private PreviewRenderUtility preview;
        private ArrivalView effectView;
        private ParticleSystem[] particles;
        private double previewStart;
        private float previewDuration;
        private string search = "";
        private SpawnPlan Plan => draft.spawns;
        private SpawnGroup Current => selected >= 0 && selected < Plan.groups.Count ? Plan.groups[selected] : null;
        private static readonly Color Amber = new(1,.68f,.19f);

        [MenuItem("SpaceMMO/Спавн мобов")]
        public static void Open() => GetWindow<SpawnWindow>("Спавн мобов").Show();

        private static T[] FindCards<T>() where T : ScriptableObject =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" })
                .Select(id => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(x => x).ToArray();

        private void Refresh()
        {
            sectors = FindCards<SectorDefinition>().OrderBy(x => x.title).ToArray();
            mobs = FindCards<MobDefinition>().OrderBy(x => x.displayName).ToArray();
            names = new[] { "Выберите моба" }.Concat(mobs.Select(x => x.displayName)).ToArray();
            Repaint();
        }

        private void OnEnable()
        {
            minSize = new Vector2(1020,610);
            saveChangesMessage = "Сохранить настройки спавна?";
            Refresh();
            if (!draft) Load(sectors.FirstOrDefault());
            EditorApplication.projectChanged += Refresh;
            Undo.undoRedoPerformed += OnUndo;
        }

        private void OnDisable()
        {
            StopPreview();
            EditorApplication.projectChanged -= Refresh;
            Undo.undoRedoPerformed -= OnUndo;
        }

        private void OnUndo()
        {
            if (source && draft) hasUnsavedChanges = JsonUtility.ToJson(source.spawns) != JsonUtility.ToJson(Plan);
            Repaint();
        }

        private void OnDestroy() { if (draft) DestroyImmediate(draft); }

        private void Select(int index)
        {
            StopPreview();
            selected = index;
            scroll = Vector2.zero;
            placing = routing = false;
            copyFrom = null;
            drag = -1;
            GUIUtility.keyboardControl = 0;
            Repaint();
        }

        private void Load(SectorDefinition asset)
        {
            if (draft) DestroyImmediate(draft);
            source = asset;
            draft = asset ? Instantiate(asset) : null;
            if (draft) draft.hideFlags = HideFlags.HideAndDontSave;
            zoom = 1;
            pan = Vector2.zero;
            hasUnsavedChanges = false;
            Select(draft && Plan.groups.Count > 0 ? 0 : -1);
        }

        public override void SaveChanges()
        {
            if (!source || Application.isPlaying || Plan.Problem(source.size) != null) return;
            Undo.RecordObject(source, "Сохранить спавн");
            source.spawns = JsonUtility.FromJson<SpawnPlan>(JsonUtility.ToJson(Plan));
            EditorUtility.SetDirty(source);
            AssetDatabase.SaveAssetIfDirty(source);
            base.SaveChanges();
        }

        private void OnGUI()
        {
            float width = position.width, height = position.height;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                placing = routing = false;
                copyFrom = null;
                Event.current.Use();
            }
            GUILayout.BeginArea(new Rect(8,8,186,height-16));
            GUILayout.Label("СЕКТОРЫ",EditorStyles.boldLabel);
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            sidebar = EditorGUILayout.BeginScrollView(sidebar);
            foreach (var asset in sectors)
                if (asset.title.IndexOf(search,System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                    GUILayout.Toggle(source == asset, asset.title, "Button", GUILayout.Height(24)) && source != asset)
                {
                    if (!hasUnsavedChanges || EditorUtility.DisplayDialog("Сменить сектор?", "Сбросить текущие правки?", "Сбросить", "Отмена"))
                        Load(asset);
                    GUIUtility.ExitGUI();
                }
            if (!source || !draft)
            {
                EditorGUILayout.EndScrollView();
                GUILayout.EndArea();
                return;
            }
            if (Event.current.type is EventType.MouseDown or EventType.KeyDown or EventType.ExecuteCommand or EventType.MouseDrag)
                Undo.RecordObject(draft,"Правка спавна");
            GUILayout.Space(15);
            GUILayout.Label("ГРУППЫ   /   " + Plan.groups.Count,EditorStyles.boldLabel);
            for (int i = 0; i < Plan.groups.Count; i++)
            {
                var group = Plan.groups[i];
                if (GUILayout.Toggle(i == selected,group.title + "  ×" + group.Count,"Button",GUILayout.Height(25)) && selected != i)
                    Select(i);
            }
            EditorGUILayout.EndScrollView();
            EditorGUI.BeginChangeCheck();
            Plan.keepPatrols = GUILayout.Toggle(Plan.keepPatrols,"Оставить старые патрули");
            if (EditorGUI.EndChangeCheck()) hasUnsavedChanges = true;
            GUILayout.EndArea();

            float right = width - 346;
            var issue = Plan.Problem(source.size);
            GUILayout.BeginArea(new Rect(204,8,right-214,32));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(placing ? "Отмена" : "+ Группа",GUILayout.Height(26)))
                {
                    copyFrom = null;
                    placing = !placing;
                    routing = false;
                }
                using (new EditorGUI.DisabledScope(Current == null))
                    if (GUILayout.Button(routing ? "Готово" : "+ Маршрут",GUILayout.Height(26)))
                    {
                        placing = false;
                        routing = !routing;
                    }
                if (GUILayout.Button("Сбросить",GUILayout.Height(26)) && EditorUtility.DisplayDialog("Сбросить правки?",source.title,"Да","Отмена"))
                {
                    Load(source);
                    GUIUtility.ExitGUI();
                }
                using (new EditorGUI.DisabledScope(!hasUnsavedChanges || issue != null || Application.isPlaying))
                {
                    Color previousColor = GUI.backgroundColor;
                    GUI.backgroundColor = hasUnsavedChanges ? new Color(0.82f, 0.16f, 0.16f) : previousColor;
                    if (GUILayout.Button("Сохранить",GUILayout.Height(26))) SaveChanges();
                    GUI.backgroundColor = previousColor;
                }
            }
            GUILayout.EndArea();
            Map(new Rect(204,44,right-214,height-120));
            GUI.Label(new Rect(204,height-72,right-214,24), placing ? "ЛКМ — центр новой группы    Esc — отмена" :
                routing ? "ЛКМ — следующая точка    Esc — закончить" : "ЛКМ — перенос    Колесо — масштаб    ПКМ — сдвиг",EditorStyles.miniLabel);
            EditorGUI.HelpBox(new Rect(204,height-46,right-214,40), issue ?? (Application.isPlaying ? "Для записи остановите игру" :
                "Бирюзовый круг — безопасная зона. Оранжевый — область появления."),issue == null ? MessageType.Info : MessageType.Warning);

            GUILayout.BeginArea(new Rect(right,8,338,height-16));
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (Current == null) EditorGUILayout.HelpBox("Нажмите «+ Группа» и укажите место на карте.",MessageType.Info);
            else
            {
                float old = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 148;
                EditorGUI.BeginChangeCheck();
                Details(Current);
                if (EditorGUI.EndChangeCheck()) hasUnsavedChanges = true;
                EditorGUIUtility.labelWidth = old;
            }
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static float Number(string label, float value, float min = 0) =>
            Mathf.Max(min, label.Contains("км")
                ? SpaceUnitField.Edit(value, new GUIContent(label))
                : EditorGUILayout.FloatField(label, value));

        private static Vector2 Coordinates(Vector2 p)
        {
            GUILayout.Label("X",GUILayout.Width(12));
            p.x = SpaceUnitField.Edit(p.x, GUIContent.none, GUILayout.MinWidth(36));
            GUILayout.Label("Z",GUILayout.Width(12));
            p.y = SpaceUnitField.Edit(p.y, GUIContent.none, GUILayout.MinWidth(36));
            return p;
        }

        private void StopPreview()
        {
            effectView?.Dispose();
            preview?.Cleanup();
            preview = null;
            effectView = null;
            particles = null;
        }

        private void DrawPreview(SpawnGroup g)
        {
            if (GUILayout.Button("Посмотреть эффект"))
            {
                StopPreview();
                preview = new PreviewRenderUtility();
                var root = new GameObject("Preview");
                preview.AddSingleGO(root);
                preview.camera.transform.position = new Vector3(0, 7, -9);
                preview.camera.transform.LookAt(Vector3.zero);
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.02f,.04f,.08f);
                preview.camera.farClipPlane = 100;
                preview.camera.fieldOfView = 35;
                preview.lights[0].intensity = 1.2f;
                var copy = new SpawnGroup { effect = g.effect, visual = g.visual, duration = g.duration };
                effectView = new ArrivalView(copy,root.transform);
                previewDuration = g.duration;
                effectView.Draw(Vector2.zero,previewDuration);
                particles = root.GetComponentsInChildren<ParticleSystem>(true);
                previewStart = EditorApplication.timeSinceStartup;
                Repaint();
            }
            if (preview == null) return;
            float elapsed = (float)(EditorApplication.timeSinceStartup - previewStart);
            if (elapsed >= previewDuration)
            {
                StopPreview();
                return;
            }
            var rect = GUILayoutUtility.GetRect(120,142,GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            effectView.Draw(Vector2.zero,previewDuration-elapsed);
            foreach (var system in particles) system.Simulate(elapsed,false,true);
            preview.BeginPreview(rect,GUIStyle.none);
            preview.Render(true);
            GUI.DrawTexture(rect,preview.EndPreview());
            Repaint();
        }

        private void Details(SpawnGroup g)
        {
            GUILayout.Label("ГРУППА",EditorStyles.boldLabel);
            g.title = EditorGUILayout.TextField("Название",g.title);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Центр, км",GUILayout.Width(86));
                g.center = Coordinates(g.center);
            }
            g.radius = Number("Радиус спавна, км",g.radius);
            GUILayout.Space(7);
            GUILayout.Label("СОСТАВ    /    " + g.Count,EditorStyles.boldLabel);
            int index = 0;
            for (int i = 0; i < g.members.Count; i++)
            {
                var member = g.members[i];
                using var line = new EditorGUILayout.HorizontalScope();
                var chosen = (MobDefinition)EditorGUILayout.ObjectField(member.mob, typeof(MobDefinition), false);
                if (chosen != member.mob)
                {
                    member.mob = chosen;
                    hasUnsavedChanges = true;
                }
                int count = Mathf.Clamp(EditorGUILayout.IntField(member.count,GUILayout.Width(32)),1,128);
                if (g.leader >= index + member.count) g.leader += count - member.count;
                member.count = count;
                if (GUILayout.Toggle(g.leader == index,new GUIContent("Лидер","Первый корабль этой строки"),"Button",GUILayout.Width(54)))
                    g.leader = index;
                else if (g.leader == index) g.leader = -1;
                if (GUILayout.Button("×",GUILayout.Width(22)))
                {
                    if (g.leader == index) g.leader = -1;
                    else if (g.leader > index) g.leader -= count;
                    g.members.RemoveAt(i);
                    hasUnsavedChanges = true;
                    break;
                }
                index += count;
            }
            if (GUILayout.Button("+ Моб")) { g.members.Add(new SpawnMember()); hasUnsavedChanges = true; }
            if (g.Count > 1)
            {
                g.formation = (Formation)EditorGUILayout.Popup("Строй",(int)g.formation,new[]{"Свободный","Клин","Линия","Круг"});
                g.spacing = Number("Интервал, км",g.spacing,.1f);
            }

            GUILayout.Space(10);
            GUILayout.Label("ПОЯВЛЕНИЕ",EditorStyles.boldLabel);
            g.periodic = EditorGUILayout.Popup("Режим",g.periodic ? 1 : 0,new[]{"После гибели","Редкая встреча"}) == 1;
            if (g.periodic)
            {
                g.intervalMinutes = Number("Проверка каждые, мин",g.intervalMinutes,.01f);
                g.chance = Mathf.Clamp(Number("Шанс группы, %",g.chance),0,100);
                EditorGUILayout.HelpBox(g.chance > 0 ?
                    $"Первая проверка через {g.intervalMinutes:0.##} мин. В среднем до появления {100*g.intervalMinutes/g.chance:0.##} мин. Пока группа жива, дубликатов нет." :
                    "При 0% группа не появляется.", MessageType.Info);
            }
            else
            {
                g.delay = Number("Задержка, сек",g.delay,.1f);
                if (g.Count > 1) g.together = EditorGUILayout.Popup("Возрождение",g.together ? 1 : 0,new[]{"По одному","Всей группой"}) == 1;
            }
            g.effect = (Arrival)EditorGUILayout.Popup("Эффект",(int)g.effect,new[]{"Без эффекта","Синий портал","Вспышка","Варп","Свой префаб"});
            if (g.effect != Arrival.None) g.duration = Number("До появления, сек",g.duration,.1f);
            if (g.effect == Arrival.Custom)
                g.visual = (SpawnEffectDefinition)EditorGUILayout.ObjectField("Эффект и звук",g.visual,typeof(SpawnEffectDefinition),false);

            if (g.effect != Arrival.None && (g.effect != Arrival.Custom || (g.visual && g.visual.prefab)))
            {
                bool wasChanged = GUI.changed;
                DrawPreview(g);
                GUI.changed = wasChanged;
            }
            else if (preview != null) StopPreview();

            GUILayout.Space(10);
            GUILayout.Label("ДВИЖЕНИЕ",EditorStyles.boldLabel);
            g.leash = Mathf.Max(0, SpaceUnitField.Edit(g.leash, new GUIContent("Преследование, км",
                "Дистанция от моба до игрока. При отрыве всей группы патруль продолжает маршрут.")));
            g.motion = (SpawnMotion)EditorGUILayout.Popup("Патруль",(int)g.motion,new[]{"Держать позицию","Блуждать","Маршрут"});
            if (g.motion == SpawnMotion.Wander) g.wander = Number("Радиус, км",g.wander);
            if (g.motion == SpawnMotion.Route)
            {
                g.mode = (RouteMode)EditorGUILayout.Popup("Порядок",(int)g.mode,new[]{"По кругу","Туда и обратно","Случайный"});
                GUILayout.Label("Точки X / Z и пауза в секундах",EditorStyles.miniLabel);
                for (int i = 0; i < g.route.Count; i++)
                {
                    using var line = new EditorGUILayout.HorizontalScope();
                    var p = g.route[i];
                    GUILayout.Label((i+1).ToString(),GUILayout.Width(20));
                    p.point = Coordinates(p.point);
                    p.wait = Mathf.Max(0,EditorGUILayout.FloatField(p.wait,GUILayout.Width(42)));
                    if (GUILayout.Button("×",GUILayout.Width(22)))
                    {
                        g.route.RemoveAt(i);
                        hasUnsavedChanges = true;
                        break;
                    }
                }
            }
            GUILayout.Space(14);
            using var buttons = new EditorGUILayout.HorizontalScope();
            if (GUILayout.Button("Скопировать"))
            {
                copyFrom = g;
                routing = false;
                placing = true;
            }
            if (GUILayout.Button("Удалить") && EditorUtility.DisplayDialog("Удалить группу?",g.title,"Удалить","Отмена"))
            {
                Plan.groups.RemoveAt(selected);
                Select(-1);
                hasUnsavedChanges = true;
            }
        }

        private void Map(Rect area)
        {
            EditorGUI.DrawRect(area,new Color(.035f,.055f,.085f));
            GUI.BeginGroup(area);
            var e = Event.current;
            Vector2 size = source.size;
            float scale = Mathf.Min((area.width-46)/size.x,(area.height-46)/size.y)*zoom;
            Vector2 origin = area.size*.5f + pan;
            Vector2 Screen(Vector2 p) => origin + new Vector2(p.x,-p.y)*scale;
            Vector2 mouse = e.mousePosition;
            Vector2 world = (mouse-origin)/scale;
            world = new Vector2(Mathf.Round(world.x), Mathf.Round(-world.y));
            Rect bounds = new(origin-size*scale*.5f,size*scale);
            SectorWindow.DrawSector(source,area,bounds,scale,-1,Screen);
            if (e.type == EventType.Repaint)
            {
                Handles.BeginGUI();
                var old = Handles.color;
                foreach (var group in Plan.groups)
                {
                    var pos = Screen(group.center);
                    Handles.color = group == Current ? Amber : new Color(.9f,.4f,.3f);
                    Handles.DrawWireDisc(pos,Vector3.forward,group.radius*scale);
                    Handles.DrawSolidDisc(pos,Vector3.forward,5);
                    GUI.Label(new Rect(pos.x+7,pos.y-22,140,21),group.title,EditorStyles.boldLabel);
                    if (group != Current) continue;
                    if (group.motion == SpawnMotion.Wander)
                        Handles.DrawWireDisc(pos,Vector3.forward,group.wander*scale);
                    if (group.motion != SpawnMotion.Route) continue;
                    var prev = pos;
                    for (int i = 0; i < group.route.Count; i++)
                    {
                        Vector2 next = Screen(group.route[i].point);
                        Handles.DrawLine(prev,next,2);
                        Handles.DrawSolidDisc(next,Vector3.forward,4);
                        GUI.Label(new Rect(next.x+6,next.y-9,44,20),(i+1).ToString());
                        prev = next;
                    }
                    if (group.mode == RouteMode.Loop) Handles.DrawDottedLine(prev,pos,5);
                }
                Handles.color = old;
                Handles.EndGUI();
                GUI.Label(new Rect(8,6,320,20),$"{source.title}    {size.x * SpaceUnits.Kilometres:0.##} × {size.y * SpaceUnits.Kilometres:0.##} км    {zoom:0.0}×",EditorStyles.miniLabel);
            }
            if (e.rawType == EventType.MouseUp) drag = -1;
            if (new Rect(Vector2.zero,area.size).Contains(mouse))
            {
                if (e.type == EventType.ScrollWheel)
                {
                    float next = Mathf.Clamp(zoom*Mathf.Pow(1.12f,-e.delta.y),1,10);
                    pan += (mouse-origin)*(1-next/zoom);
                    zoom = next;
                    if (zoom == 1) pan = Vector2.zero;
                    e.Use();
                }
                else if (e.type == EventType.MouseDown && e.button == 0 && bounds.Contains(mouse))
                {
                    GUI.FocusControl(null);
                    if (placing)
                    {
                        var group = copyFrom == null ? new SpawnGroup() : JsonUtility.FromJson<SpawnGroup>(JsonUtility.ToJson(copyFrom));
                        if (copyFrom != null)
                        {
                            group.title += " 2";
                            foreach (var p in group.route) p.point += world - group.center;
                        }
                        group.center = world;
                        Plan.groups.Add(group);
                        Select(Plan.groups.Count-1);
                        hasUnsavedChanges = true;
                    }
                    else if (routing && Current != null)
                    {
                        Current.motion = SpawnMotion.Route;
                        Current.route.Add(new SpawnWaypoint { point = world });
                        hasUnsavedChanges = true;
                    }
                    else
                    {
                        if (Current?.motion == SpawnMotion.Route)
                        drag = Current.route.FindIndex(p => Vector2.Distance(Screen(p.point),mouse) < 16);
                    if (drag < 0)
                    {
                        Select(Plan.groups.FindLastIndex(g => Vector2.Distance(Screen(g.center),mouse) < 11));
                        if (Current != null) drag = -2;
                    }
                    }
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag)
                {
                    if (e.button == 1) pan += e.delta;
                    else if (drag != -1 && Current != null && bounds.Contains(mouse))
                    {
                        if (drag == -2) Current.center = world;
                        else if (drag < Current.route.Count) Current.route[drag].point = world;
                        hasUnsavedChanges = true;
                    }
                    e.Use();
                }
            }
            GUI.EndGroup();
        }
    }
}
