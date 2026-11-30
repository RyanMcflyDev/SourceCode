#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// builds the timing research room in Research Project 2: swing, cliff drop, daisy chain
// rerun it after changing the numbers below, it replaces Layout and never touches Old Layout
// no dialogs on purpose, the unity mcp bridge hangs on them
// built along local x, then turned so the route runs straight across the screen for the 45 degree camera
public static class ResearchRoom2Builder
{
    private const string SceneName = "Research Project 2";
    private const string Undo_ = "Build research room 2";

    // matches the research camera's yaw, local x ends up as screen right and local z as into the screen
    private const float LayoutYaw = 45f;
    // the swapper's sight blockers, walls have to be on this or they don't hide anything
    private const int SightBlockLayer = 6;
    // red means kill floor in both rooms
    private const string KillFloorMaterialPath = "Assets/Scenes/Research Project 1/Kill Floor.mat";

    // swings, the far end of the arc lines up with a ledge, anywhere else is over the pit
    private const float SwingLength = 4f;
    private const float SwingAngle = 55f;
    private const float FirstSwingPeriod = 1.4f;
    // the chain swings run at different speeds so they drift in and out of step
    private const float ChainPeriodA = 2.6f;
    private const float ChainPeriodB = 1.6f;
    // crate bottom sits this far above the ledge at the far end of the arc
    private const float ArcClearance = 0.1f;
    // gap between a ledge and the near end of the swing hanging off it
    private const float NearGap = 1.3f;
    // pivot to pivot for the chain, far enough that swing b can't be picked from the ledge
    private const float ChainSpacing = 9f;
    // how far below the lower level the main pit is, sets how long a fall from swing a lasts (about 1.6s)
    private const float PitDepth = 25f;

    // cliff drop: the hallway floor is this far below the top, byte dies this far under it
    private const float CubbyDepth = 7f;
    private const float CubbyHeight = 2.3f;
    private const float KillBelowCubby = 1f;
    // open gap between the landing and the wall so the drop reads as a pit
    private const float DropGap = 1.5f;
    private const float WallLength = 6.6f;
    // the front wall stands this high above the ledge so it can't be walked over
    private const float WallAboveTop = 3f;

    // camera framing, extra world units round the room
    private const float FrameMargin = 1.5f;

    private static readonly float[] Presets = { 3f, 10f, 30f };

    private static GameObject floorTemplate, crateTemplate, exitTemplate;
    private static Transform floors, swings, swappables, hazards;
    private static float crateLift;

    [MenuItem("Tools/Research/Build Room 2 Layout")]
    private static void Build()
    {
        GameObject room = GameObject.Find("Research Room");
        if (room == null || EditorSceneManager.GetActiveScene().name != SceneName)
        {
            Debug.LogError("[ResearchRoom2Builder] Open the " + SceneName + " scene first.");
            return;
        }

        Transform previous = room.transform.Find("Layout");
        if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);

        Transform old = ParkOldLayout(room.transform);
        floorTemplate = FindIn(old, "Geometry/Start");
        crateTemplate = FindIn(old, "Swappables/Crate 1");
        exitTemplate = FindIn(old, "Geometry/Exit Marker");
        if (floorTemplate == null || crateTemplate == null || exitTemplate == null)
        {
            Debug.LogError("[ResearchRoom2Builder] Couldn't find Start, Crate 1 or Exit Marker under Old Layout to copy from.");
            return;
        }

        Transform layout = NewChild("Layout", room.transform);
        floors = NewChild("Floors", layout);
        swings = NewChild("Swings", layout);
        swappables = NewChild("Swappables", layout);
        hazards = NewChild("Hazards", layout);

        // start keeps the template's height, everything else is measured from its top
        GameObject start = Place(floorTemplate, "Start", floors, 0f, 0f, new Vector3(4f, 0f, 4f), float.NaN);
        float topY = WorldBounds(start).max.y;
        float levelY = topY - CubbyDepth;
        float reach = SwingLength * Mathf.Sin(SwingAngle * Mathf.Deg2Rad);

        // 1. swing, swap at the far end of the arc to land on the ledge
        float swing1X = 2f + NearGap + reach;
        float landingMin = swing1X + reach - 0.5f;
        float cliffX = landingMin + 4f;
        Block("Landing", floors, landingMin, cliffX, -2f, 2f, topY - 1f, topY);

        // 2. cliff drop, a barred hallway runs along inside the front wall with the crate at its start
        // the walls block sight, so the crate can only be picked while falling past the bars
        float cubbyTop = levelY + CubbyHeight;
        float wallStart = cliffX + DropGap;
        float hallMin = wallStart + 1.1f;
        float wallEnd = wallStart + WallLength;
        Wall("Wall Above Hallway", wallStart, wallEnd, 2f, 4.5f, cubbyTop, topY + WallAboveTop);
        Wall("Wall Below Hallway", wallStart, wallEnd, 2f, 4.5f, levelY - 3f, levelY);
        Wall("Hallway End", wallStart, hallMin, 2f, 4.5f, levelY, cubbyTop);
        Wall("Hallway Back", hallMin, wallEnd, 4f, 4.5f, levelY, cubbyTop);
        Bars(hallMin, wallEnd, levelY, cubbyTop);

        float killTop = levelY - KillBelowCubby;
        KillBox("Cliff Kill", cliffX - 0.5f, wallEnd + 1f, -3f, 2f, killTop - 1f, killTop);
        KillBox("Gap Kill", cliffX - 0.5f, wallStart, 2f, 4.5f, killTop - 1f, killTop);
        RedFloor("Pit Floor", cliffX - 0.5f, wallEnd + 1f, -3f, 4.5f, killTop);

        GameObject cubbyCrate = Crate("Hallway Crate", hallMin + 1f, 3.2f, levelY);
        crateLift = cubbyCrate.transform.position.y - WorldBounds(cubbyCrate).min.y;

        // 3. daisy chain, swing a only hangs over the pit, swing b reaches the exit ledge
        float chainMax = wallEnd + 4f;
        Block("Chain Ledge", floors, wallEnd, chainMax, 2f, 6f, levelY - 1f, levelY);
        float swingAX = chainMax + NearGap + reach;
        float swingBX = swingAX + ChainSpacing;
        float exitMin = swingBX + reach - 0.5f;
        Block("Exit Ledge", floors, exitMin, exitMin + 4f, 2f, 6f, levelY - 1f, levelY);
        Place(exitTemplate, "Exit Pad", floors, exitMin + 3f, 4f, new Vector3(2f, 0f, 2f), levelY);

        Swing("Swing", swing1X, 0f, topY, FirstSwingPeriod, 0f);
        Swing("Chain Swing A", swingAX, 4f, levelY, ChainPeriodA, 0f);
        Swing("Chain Swing B", swingBX, 4f, levelY, ChainPeriodB, 0.25f);

        // turn the finished layout round the room's origin, the pieces outside it get the same turn
        Quaternion turn = Quaternion.Euler(0f, LayoutYaw, 0f);
        Undo.RecordObject(layout, Undo_);
        layout.localRotation = turn;

        MoveRoomPieces(room.transform, turn, topY, levelY, exitMin + 3f, exitMin + 8f);
        WireResetter(room);
        SetPresets();
        FrameCamera(layout);

        EditorSceneManager.MarkSceneDirty(room.scene);
        Debug.Log("[ResearchRoom2Builder] Built. Check it over, then save the scene.");
    }

    // first run only, everything hand built goes under a switched off parent so nothing is lost
    private static Transform ParkOldLayout(Transform room)
    {
        Transform old = room.Find("Old Layout");
        if (old != null) return old;

        old = NewChild("Old Layout", room);
        foreach (string name in new[] { "Geometry", "Corrupted Floor", "Walls", "Enemies", "Patrol Points", "Swappables", "Exit Gate", "Gate Plate" })
        {
            Transform child = room.Find(name);
            if (child != null) Undo.SetTransformParent(child, old, Undo_);
        }
        old.gameObject.SetActive(false);
        return old;
    }

    private static void Swing(string name, float pivotX, float pivotZ, float ledgeTop, float period, float phase)
    {
        Transform root = NewChild(name, swings);
        Transform pivot = NewChild(name + " Pivot", root);
        pivot.position = new Vector3(pivotX, ledgeTop + ArcClearance + crateLift + SwingLength * Mathf.Cos(SwingAngle * Mathf.Deg2Rad), pivotZ);

        // visual only, no collider so it never blocks a selection
        GameObject rope = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rope.name = name + " Rope";
        Undo.RegisterCreatedObjectUndo(rope, Undo_);
        Object.DestroyImmediate(rope.GetComponent<Collider>());
        Undo.SetTransformParent(rope.transform, root, Undo_);
        rope.transform.localScale = new Vector3(0.06f, SwingLength, 0.06f);

        GameObject crate = Crate(name + " Crate", pivotX, pivotZ, ledgeTop);
        // a swing crate swapped into the air must go back on the rope, not fall
        FallWhenUnsupported fall = crate.GetComponent<FallWhenUnsupported>();
        if (fall != null) Object.DestroyImmediate(fall);

        SwingMover mover = crate.AddComponent<SwingMover>();
        SerializedObject so = new SerializedObject(mover);
        so.FindProperty("pivot").objectReferenceValue = pivot;
        so.FindProperty("length").floatValue = SwingLength;
        so.FindProperty("angle").floatValue = SwingAngle;
        so.FindProperty("period").floatValue = period;
        so.FindProperty("startPhase").floatValue = phase;
        so.FindProperty("rope").objectReferenceValue = rope.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
        // puts it on the arc now so the scene view and the reset snapshot match the swing
        mover.ResetState();
    }

    // same as a block but on the sight blocking layer
    private static void Wall(string name, float xMin, float xMax, float zMin, float zMax, float yMin, float yMax)
    {
        GameObject wall = Block(name, floors, xMin, xMax, zMin, zMax, yMin, yMax);
        foreach (Transform t in wall.GetComponentsInChildren<Transform>()) t.gameObject.layer = SightBlockLayer;
    }

    // one long grate across the hallway front, solid to walk into but on ignore raycast so it doesn't block the selection line
    private static void Bars(float xMin, float xMax, float yMin, float yMax)
    {
        GameObject grate = new GameObject("Hallway Bars");
        Undo.RegisterCreatedObjectUndo(grate, Undo_);
        Undo.SetTransformParent(grate.transform, floors, Undo_);
        grate.layer = 2;
        grate.transform.position = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 2.08f);
        BoxCollider box = grate.AddComponent<BoxCollider>();
        box.size = new Vector3(xMax - xMin, yMax - yMin, 0.15f);

        int count = Mathf.Max(2, Mathf.RoundToInt((xMax - xMin) / 0.45f));
        for (int i = 0; i < count; i++)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Bar " + (i + 1);
            Undo.RegisterCreatedObjectUndo(bar, Undo_);
            Object.DestroyImmediate(bar.GetComponent<Collider>());
            Undo.SetTransformParent(bar.transform, grate.transform, Undo_);
            bar.transform.localScale = new Vector3(0.06f, yMax - yMin, 0.06f);
            bar.transform.position = new Vector3(Mathf.Lerp(xMin + 0.2f, xMax - 0.2f, i / (count - 1f)), grate.transform.position.y, 2.08f);
        }
    }

    // invisible trigger that kills byte, catches him before the main pit does
    private static void KillBox(string name, float xMin, float xMax, float zMin, float zMax, float yMin, float yMax)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        Undo.RegisterCreatedObjectUndo(box, Undo_);
        Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(box.GetComponent<MeshFilter>());
        Undo.SetTransformParent(box.transform, hazards, Undo_);
        box.transform.position = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, (zMin + zMax) * 0.5f);
        box.transform.localScale = new Vector3(xMax - xMin, yMax - yMin, zMax - zMin);
        box.GetComponent<BoxCollider>().isTrigger = true;
        box.AddComponent<KillVolume>();
    }

    // visual only, shows where the kill boxes are so the drop reads as a pit
    private static void RedFloor(string name, float xMin, float xMax, float zMin, float zMax, float top)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = name;
        Undo.RegisterCreatedObjectUndo(slab, Undo_);
        Object.DestroyImmediate(slab.GetComponent<Collider>());
        Undo.SetTransformParent(slab.transform, hazards, Undo_);
        slab.transform.position = new Vector3((xMin + xMax) * 0.5f, top - 0.025f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 0.05f, zMax - zMin);

        Material red = AssetDatabase.LoadAssetAtPath<Material>(KillFloorMaterialPath);
        if (red != null) slab.GetComponent<MeshRenderer>().sharedMaterial = red;
        else Debug.LogWarning("[ResearchRoom2Builder] Kill floor material not found at " + KillFloorMaterialPath + ", run the room 1 builder first.");
    }

    // positions are worked out in the unturned layout, then given the same turn as the layout
    private static void MoveRoomPieces(Transform room, Quaternion turn, float topY, float levelY, float exitX, float farX)
    {
        Vector3 Turned(Vector3 local) => room.position + turn * (local - room.position);

        Vector3 spawn = Turned(new Vector3(0f, topY + 1.1f, 0f));
        Transform spawnPoint = room.Find("Markers/Spawn Point");
        if (spawnPoint != null) Move(spawnPoint, spawn);

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null) Move(player.transform, spawn);

        Transform exit = room.Find("Research Exit");
        if (exit != null) Move(exit, Turned(new Vector3(exitX, levelY + 1f, 4f)));
        Transform light = room.Find("Exit Light");
        if (light != null) Move(light, Turned(new Vector3(exitX, levelY + 2.5f, 4f)));

        // the main pit sits well under the lower level, so a missed swing is a long fall
        Transform pit = room.Find("Pit Kill Zone");
        if (pit != null && pit.TryGetComponent(out Collider pitCollider))
        {
            Undo.RecordObject(pit, Undo_);
            pit.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            Vector3 size = pitCollider.bounds.size;
            Vector3 scale = pit.localScale;
            float width = farX + 6f;
            pit.localScale = new Vector3(scale.x * width / size.x, scale.y, scale.z * 18f / size.z);
            pit.SetPositionAndRotation(Turned(new Vector3(farX * 0.5f - 3f, levelY - PitDepth, 2f)), turn);
        }
    }

    // centres the research camera on the room and sets its size so everything fits on screen
    private static void FrameCamera(Transform layout)
    {
        GameObject cameraObject = GameObject.Find("Research Camera");
        Component cinemachine = cameraObject != null ? cameraObject.GetComponent("CinemachineCamera") : null;
        if (cinemachine == null)
        {
            Debug.LogWarning("[ResearchRoom2Builder] No Research Camera with a CinemachineCamera, camera not framed.");
            return;
        }

        // measured piece by piece in screen space, one box round the whole turned room would be far too big
        Transform cam = cameraObject.transform;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (Renderer piece in layout.GetComponentsInChildren<Renderer>())
        {
            Bounds b = piece.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float x = Vector3.Dot(corner, cam.right), y = Vector3.Dot(corner, cam.up);
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
        }

        SerializedObject so = new SerializedObject(cinemachine);
        SerializedProperty aspectProperty = so.FindProperty("Lens.Aspect");
        float aspect = aspectProperty != null && aspectProperty.floatValue > 0f ? aspectProperty.floatValue : 16f / 9f;
        SerializedProperty size = so.FindProperty("Lens.OrthographicSize");
        if (size != null) size.floatValue = Mathf.Max((maxY - minY) * 0.5f, (maxX - minX) * 0.5f / aspect) + FrameMargin;
        so.ApplyModifiedProperties();

        // keep the camera's depth, only slide it sideways and up so the room sits in the middle
        Vector3 centre = cam.right * ((minX + maxX) * 0.5f) + cam.up * ((minY + maxY) * 0.5f);
        float depth = Vector3.Dot(cam.position, cam.forward);
        Undo.RecordObject(cam, Undo_);
        cam.position = centre + cam.forward * depth;

        // cinemachine only copies this onto the real camera when the editor redraws, so do it now as well
        Camera main = Camera.main;
        if (main == null || size == null) return;
        Undo.RecordObject(main.transform, Undo_);
        Undo.RecordObject(main, Undo_);
        main.transform.SetPositionAndRotation(cam.position, cam.rotation);
        main.orthographicSize = size.floatValue;
    }

    private static void WireResetter(GameObject room)
    {
        if (!room.TryGetComponent(out RoomResetter resetter))
        {
            Debug.LogWarning("[ResearchRoom2Builder] No RoomResetter on Research Room, crates won't reset on death.");
            return;
        }

        SerializedObject so = new SerializedObject(resetter);
        so.FindProperty("trackAllChildrenOf").objectReferenceValue = swappables;
        so.FindProperty("alsoTrack").arraySize = 0;
        so.ApplyModifiedProperties();
    }

    private static void SetPresets()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null || !player.TryGetComponent(out CodeVision codeVision)) return;

        SerializedObject so = new SerializedObject(codeVision);
        SerializedProperty presets = so.FindProperty("presetDurations");
        presets.arraySize = Presets.Length;
        for (int i = 0; i < Presets.Length; i++) presets.GetArrayElementAtIndex(i).floatValue = Presets[i];
        so.ApplyModifiedProperties();
    }

    private static GameObject Block(string name, Transform parent, float xMin, float xMax, float zMin, float zMax, float yMin, float yMax)
    {
        return Place(floorTemplate, name, parent, (xMin + xMax) * 0.5f, (zMin + zMax) * 0.5f, new Vector3(xMax - xMin, yMax - yMin, zMax - zMin), yMin);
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

    private static GameObject Crate(string name, float x, float z, float bottom)
    {
        GameObject crate = Object.Instantiate(crateTemplate, swappables);
        crate.name = name;
        crate.SetActive(true);
        Undo.RegisterCreatedObjectUndo(crate, Undo_);

        Bounds b = WorldBounds(crate);
        crate.transform.position += new Vector3(x - b.center.x, bottom - b.min.y, z - b.center.z);
        return crate;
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
        go.transform.localRotation = Quaternion.identity;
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
