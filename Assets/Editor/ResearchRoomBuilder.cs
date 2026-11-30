#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.AI.Navigation;

// builds the enemy research room in Research Project 1: learn, survive, timing, plan
// rerun it after changing the numbers below, it replaces Layout and never touches Old Layout
// no dialogs on purpose, the unity mcp bridge hangs on them
public static class ResearchRoomBuilder
{
    private const string SceneName = "Research Project 1";
    private const string SceneFolder = "Assets/Scenes/" + SceneName;
    private const string Undo_ = "Build research room";

    // level 3's dead zone floor material, copied so recolouring level 3 later doesn't change this room
    private const string DeadZoneMaterialGuid = "0f4b5a68bbbc181469b6906b44f21e38";
    private const string KillFloorMaterialPath = SceneFolder + "/Kill Floor.mat";

    // x is the direction of travel, z is sideways, metres
    private static readonly Vector2 StoneCentre = new Vector2(15f, 0f);
    private const float StoneSize = 3f;
    private const float GuardOffset = 1.1f;

    // the strip is kill floor apart from the safe tiles, swap while a patroller is on one
    private const float StripX = 23f;
    private const float StripWidth = 2.5f;
    private const float StripLength = 14f;
    private const float PatrolEnd = 6f;
    private static readonly float[] SafeTileZ = { -2f, 1.5f };
    // byte's capsule has to fit inside, so the real window is this minus about 0.6
    private const float SafeTileSize = 1.4f;

    // arena, its wall, the red patches the guards wander over, and the exit
    private const float ArenaX = 34f;
    private const float WallHeight = 1.5f;
    private const float WallGapZ = -2f;
    private static readonly Vector2[] ArenaPatches = { new Vector2(ArenaX - 1.5f, 1.5f), new Vector2(ArenaX + 2.5f, -1.5f) };
    private const float PatchSize = 2.5f;

    private static readonly string[] EnemyPrefabs =
    {
        "Assets/Prefabs/Enemy.prefab", "Assets/Prefabs/Enemy Mechanic.prefab", "Assets/Prefabs/Enemy Chef.prefab",
        "Assets/Prefabs/Enemy Doctor.prefab", "Assets/Prefabs/Enemy Knight.prefab"
    };

    private static GameObject islandTemplate, crateTemplate, exitTemplate;
    private static Material killFloorMaterial;
    private static Transform floors, hazards, enemies, swappables, patrolPoints;
    private static float topY;
    private static int enemyCount;

    [MenuItem("Tools/Research/Build Room 1 Layout")]
    private static void Build()
    {
        GameObject room = GameObject.Find("Research Room");
        if (room == null || EditorSceneManager.GetActiveScene().name != SceneName)
        {
            Debug.LogError("[ResearchRoomBuilder] Open the " + SceneName + " scene first.");
            return;
        }

        Transform previous = room.transform.Find("Layout");
        if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);

        Transform old = ParkOldLayout(room.transform);
        islandTemplate = FindIn(old, "Geometry/Island 1");
        crateTemplate = FindIn(old, "Swappables/Crate 1");
        exitTemplate = FindIn(old, "Geometry/Exit");
        if (islandTemplate == null || crateTemplate == null || exitTemplate == null)
        {
            Debug.LogError("[ResearchRoomBuilder] Couldn't find Island 1, Crate 1 or Exit under Old Layout to copy from.");
            return;
        }

        EnsureFolder();
        killFloorMaterial = LoadKillFloorMaterial();

        Transform layout = NewChild("Layout", room.transform);
        floors = NewChild("Floors", layout);
        hazards = NewChild("Kill Floor", layout);
        enemies = NewChild("Enemies", layout);
        swappables = NewChild("Swappables", layout);
        patrolPoints = NewChild("Patrol Points", layout);
        Transform gates = NewChild("Exit Gates", layout);
        enemyCount = 0;

        BuildFloors();
        BuildKillFloor();
        BuildEnemies();
        BuildArena(gates);
        BuildCrates();
        MovePlayerAndExit(room.transform);
        WireResetter(room);
        Bake(room);

        EditorSceneManager.MarkSceneDirty(room.scene);
        Debug.Log("[ResearchRoomBuilder] Built. Check it over, then save the scene.");
    }

    // first run only, everything hand built goes under a switched off parent so nothing is lost
    private static Transform ParkOldLayout(Transform room)
    {
        Transform old = room.Find("Old Layout");
        if (old != null) return old;

        old = NewChild("Old Layout", room);
        foreach (string name in new[] { "Geometry", "Enemies", "Swappables", "Patrol Points" })
        {
            Transform child = room.Find(name);
            if (child != null) Undo.SetTransformParent(child, old, Undo_);
        }
        old.gameObject.SetActive(false);
        return old;
    }

    private static void BuildFloors()
    {
        GameObject start = Floor("Start", 0f, 0f, 4f, 4f);
        topY = WorldBounds(start).max.y;

        Floor("Learn Island", 7f, 0f, 5f, 5f);
        Floor("Stone", StoneCentre.x, StoneCentre.y, StoneSize, StoneSize);
        Floor("Patrol Strip", StripX, 0f, StripWidth, StripLength);
        Floor("Arena", ArenaX, 0f, 10f, 8f);
        Floor("Exit Corridor", ArenaX + 7f, 0f, 4f, 2f);
        Floor("Side Ledge", ArenaX, -9f, 3f, 3f);
        Place(exitTemplate, "Exit Pad", floors, ArenaX + 10f, 0f, new Vector3(2f, 0f, 2f), float.NaN);

        // low front wall with one gap, low enough for the camera to see over, still blocks the 1.2m selection ray
        float wallX = ArenaX - 4.75f;
        float gapLow = WallGapZ - 0.8f, gapHigh = WallGapZ + 0.8f;
        Place(islandTemplate, "Front Wall A", floors, wallX, (-4f + gapLow) * 0.5f, new Vector3(0.5f, WallHeight, gapLow + 4f), topY);
        Place(islandTemplate, "Front Wall B", floors, wallX, (gapHigh + 4f) * 0.5f, new Vector3(0.5f, WallHeight, 4f - gapHigh), topY);
    }

    // the strip is red end to end except the safe tiles, the arena gets a few patches
    private static void BuildKillFloor()
    {
        float from = -StripLength * 0.5f;
        for (int i = 0; i <= SafeTileZ.Length; i++)
        {
            float to = i < SafeTileZ.Length ? SafeTileZ[i] - SafeTileSize * 0.5f : StripLength * 0.5f;
            if (to > from) KillFloor("Strip Kill " + (i + 1), StripX, (from + to) * 0.5f, StripWidth, to - from);
            if (i < SafeTileZ.Length) from = SafeTileZ[i] + SafeTileSize * 0.5f;
        }

        for (int i = 0; i < ArenaPatches.Length; i++)
            KillFloor("Arena Kill " + (i + 1), ArenaPatches[i].x, ArenaPatches[i].y, PatchSize, PatchSize);
    }

    private static void BuildEnemies()
    {
        Enemy("Learn Enemy", 7.5f, 1f);

        Enemy("Stone Enemy", StoneCentre.x - 0.8f, StoneCentre.y);
        Enemy("Stone Guard", StoneCentre.x + GuardOffset, StoneCentre.y + GuardOffset);

        // the two patrollers start at opposite ends so one is always heading over a tile
        Transform a1 = Point("Patroller A Point 1", StripX, PatrolEnd);
        Transform a2 = Point("Patroller A Point 2", StripX, -PatrolEnd);
        Transform b1 = Point("Patroller B Point 1", StripX, -PatrolEnd);
        Transform b2 = Point("Patroller B Point 2", StripX, PatrolEnd);
        SetPatrol(Enemy("Patroller A", StripX, -PatrolEnd + 1f), a1, a2);
        SetPatrol(Enemy("Patroller B", StripX, PatrolEnd - 1f), b1, b2);
    }

    private static void BuildArena(Transform gates)
    {
        Vector2[] guardSpots = { new Vector2(ArenaX - 1f, 3f), new Vector2(ArenaX + 1.5f, 2.5f), new Vector2(ArenaX + 4f, 2.5f) };
        for (int i = 0; i < guardSpots.Length; i++)
        {
            GameObject guard = Enemy("Arena Guard " + (i + 1), guardSpots[i].x, guardSpots[i].y);
            EnemyDeath death = guard != null ? guard.GetComponent<EnemyDeath>() : null;
            GameObject barrier = Place(islandTemplate, "Barrier " + (i + 1), gates, ArenaX + 6f + i, 0f, new Vector3(0.3f, 2.5f, 2.2f), topY);

            // the gate logic can't sit on the barrier, switching the barrier off would stop it resetting
            GameObject logic = NewChild("Gate Logic " + (i + 1), gates).gameObject;
            SerializedObject so = new SerializedObject(logic.AddComponent<KillGate>());
            so.FindProperty("guard").objectReferenceValue = death;
            so.FindProperty("gate").objectReferenceValue = barrier;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (death == null) Debug.LogWarning("[ResearchRoomBuilder] Arena Guard " + (i + 1) + " has no EnemyDeath, wire its KillGate by hand.");
        }
    }

    private static void BuildCrates()
    {
        Crate("Entry Crate", ArenaX - 3.7f, WallGapZ);
        Crate("Ledge Crate", ArenaX, -9f);
    }

    private static void MovePlayerAndExit(Transform room)
    {
        Vector3 spawn = new Vector3(0f, topY + 1.1f, 0f);
        Transform spawnPoint = room.Find("Markers/Spawn Point");
        if (spawnPoint != null) Move(spawnPoint, spawn);

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null) Move(player.transform, spawn);

        Transform exit = room.Find("Research Exit");
        if (exit != null) Move(exit, new Vector3(ArenaX + 10f, topY + 1f, 0f));

        // stretch the pit kill zone under the whole room
        Transform pit = room.Find("Pit Kill Zone");
        if (pit != null && pit.TryGetComponent(out Collider pitCollider))
        {
            Undo.RecordObject(pit, Undo_);
            Vector3 size = pitCollider.bounds.size;
            Vector3 scale = pit.localScale;
            pit.localScale = new Vector3(scale.x * 56f / size.x, scale.y, scale.z * 26f / size.z);
            pit.position = new Vector3(21f, pit.position.y, -2f);
        }
    }

    private static void WireResetter(GameObject room)
    {
        if (!room.TryGetComponent(out RoomResetter resetter)) return;

        SerializedObject so = new SerializedObject(resetter);
        so.FindProperty("trackAllChildrenOf").objectReferenceValue = enemies;
        SerializedProperty also = so.FindProperty("alsoTrack");
        also.arraySize = swappables.childCount;
        for (int i = 0; i < swappables.childCount; i++)
            also.GetArrayElementAtIndex(i).objectReferenceValue = swappables.GetChild(i);
        so.ApplyModifiedProperties();
    }

    // saved as an asset next to the scene, otherwise the bake is lost when the scene reloads
    private static void Bake(GameObject room)
    {
        if (!room.TryGetComponent(out NavMeshSurface surface)) return;

        surface.BuildNavMesh();
        string path = SceneFolder + "/NavMesh-Research Room.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        EditorUtility.SetDirty(surface);
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(SceneFolder)) AssetDatabase.CreateFolder("Assets/Scenes", SceneName);
    }

    private static Material LoadKillFloorMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(KillFloorMaterialPath);
        if (existing != null) return existing;

        string source = AssetDatabase.GUIDToAssetPath(DeadZoneMaterialGuid);
        if (source != "" && AssetDatabase.CopyAsset(source, KillFloorMaterialPath))
            return AssetDatabase.LoadAssetAtPath<Material>(KillFloorMaterialPath);

        Debug.LogWarning("[ResearchRoomBuilder] Couldn't copy the level 3 dead zone material, kill floor uses the default material.");
        return null;
    }

    // thin red slab like level 3's dead zone floor, with a trigger tall enough to catch byte standing on it
    // default layer so it stays out of the navmesh bake and enemies walk straight over it
    private static void KillFloor(string name, float x, float z, float width, float depth)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = name;
        Undo.RegisterCreatedObjectUndo(slab, Undo_);
        Undo.SetTransformParent(slab.transform, hazards, Undo_);
        slab.transform.position = new Vector3(x, topY + 0.01f, z);
        slab.transform.localScale = new Vector3(width, 0.02f, depth);
        if (killFloorMaterial != null) slab.GetComponent<MeshRenderer>().sharedMaterial = killFloorMaterial;

        BoxCollider box = slab.GetComponent<BoxCollider>();
        box.isTrigger = true;
        // local units, the slab is 0.02 tall so 50 is 1m, sitting on top of the floor
        box.size = new Vector3(1f, 50f, 1f);
        box.center = new Vector3(0f, 25f, 0f);

        SerializedObject so = new SerializedObject(slab.AddComponent<KillVolume>());
        so.FindProperty("cause").stringValue = "corrupted floor";
        so.FindProperty("playerOnly").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Floor(string name, float x, float z, float width, float depth)
    {
        return Place(islandTemplate, name, floors, x, z, new Vector3(width, 0f, depth), float.NaN);
    }

    // copies a template, scales it to size (0 keeps that axis) and centres it on x z
    // bottom puts its base at that height, NaN keeps the template's height
    private static GameObject Place(GameObject template, string name, Transform parent, float x, float z, Vector3 size, float bottom)
    {
        GameObject copy = Object.Instantiate(template, parent);
        copy.name = name;
        copy.SetActive(true);
        Undo.RegisterCreatedObjectUndo(copy, Undo_);

        Bounds b = WorldBounds(copy);
        Vector3 s = copy.transform.localScale;
        copy.transform.localScale = new Vector3(
            size.x > 0f ? s.x * size.x / b.size.x : s.x,
            size.y > 0f ? s.y * size.y / b.size.y : s.y,
            size.z > 0f ? s.z * size.z / b.size.z : s.z);

        b = WorldBounds(copy);
        float dy = float.IsNaN(bottom) ? 0f : bottom - b.min.y;
        copy.transform.position += new Vector3(x - b.center.x, dy, z - b.center.z);
        return copy;
    }

    private static GameObject Enemy(string name, float x, float z)
    {
        string path = EnemyPrefabs[enemyCount++ % EnemyPrefabs.Length];
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError("[ResearchRoomBuilder] Missing prefab " + path);
            return null;
        }

        GameObject enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, enemies);
        enemy.name = name;
        // face back along the room, towards where byte comes from
        enemy.transform.SetPositionAndRotation(new Vector3(x, topY, z), Quaternion.Euler(0f, -90f, 0f));
        Undo.RegisterCreatedObjectUndo(enemy, Undo_);
        return enemy;
    }

    private static Transform Point(string name, float x, float z)
    {
        Transform point = NewChild(name, patrolPoints);
        point.position = new Vector3(x, topY, z);
        return point;
    }

    private static void SetPatrol(GameObject enemy, Transform first, Transform second)
    {
        if (enemy == null || !enemy.TryGetComponent(out EnemyAI ai)) return;

        SerializedObject so = new SerializedObject(ai);
        SerializedProperty points = so.FindProperty("patrolPoints");
        points.arraySize = 2;
        points.GetArrayElementAtIndex(0).objectReferenceValue = first;
        points.GetArrayElementAtIndex(1).objectReferenceValue = second;
        // low so they walk right to the ends of the strip
        so.FindProperty("patrolStopDistance").floatValue = 0.3f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Crate(string name, float x, float z)
    {
        GameObject crate = Object.Instantiate(crateTemplate, swappables);
        crate.name = name;
        crate.SetActive(true);
        Undo.RegisterCreatedObjectUndo(crate, Undo_);

        Bounds b = WorldBounds(crate);
        crate.transform.position += new Vector3(x - b.center.x, topY - b.min.y, z - b.center.z);
    }

    private static void Move(Transform t, Vector3 position)
    {
        Undo.RecordObject(t, Undo_);
        t.position = position;
    }

    private static Transform NewChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, Undo_);
        Undo.SetTransformParent(go.transform, parent, Undo_);
        go.transform.localPosition = Vector3.zero;
        return go.transform;
    }

    private static GameObject FindIn(Transform root, string path)
    {
        Transform t = root.Find(path);
        return t != null ? t.gameObject : null;
    }

    // renderers first, colliders if there are none
    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        Collider[] colliders = go.GetComponentsInChildren<Collider>();
        if (colliders.Length > 0)
        {
            Bounds b = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++) b.Encapsulate(colliders[i].bounds);
            return b;
        }

        return new Bounds(go.transform.position, Vector3.one);
    }
}
#endif
