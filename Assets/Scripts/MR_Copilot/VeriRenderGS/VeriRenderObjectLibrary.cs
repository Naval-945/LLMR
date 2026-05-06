using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderObjectLibraryEntry
{
    public string category;
    public string default_object_id_prefix;
    public string generation_mode = "procedural";
    public Vector3 default_size = Vector3.one;
    public string default_material = "default";
    public List<string> supported_operations = new List<string>();
    public List<string> affordances = new List<string>();
    public string proxy_mesh_type = "box";
    public string collider_type = "BoxCollider";
    public string gs_role = "editable_proxy";
}

public class VeriRenderObjectLibrary : MonoBehaviour
{
    private const float FloorTopY = 0.0f;

    public List<VeriRenderObjectLibraryEntry> entries = new List<VeriRenderObjectLibraryEntry>();
    public Transform roomRoot;
    public Transform roomStaticRoot;
    public Transform furnitureRoot;
    public Transform decorRoot;
    public Transform lightingRoot;

    private readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();

    private void Awake()
    {
        EnsureDefaultEntries();
    }

    public void EnsureDefaultEntries()
    {
        if (entries.Count > 0)
        {
            return;
        }

        AddEntry("room", "room", new Vector3(8, 3, 6), "default", "container", "none", "static_gs_background", "add_object");
        AddEntry("floor", "floor", new Vector3(8, 0.08f, 6), "warm_gray", "box", "BoxCollider", "static_gs_background", "add_object");
        AddEntry("wall", "wall", new Vector3(8, 3, 0.08f), "warm_gray", "box", "BoxCollider", "static_gs_background", "add_object");
        AddEntry("window", "window", new Vector3(1.6f, 1.1f, 0.05f), "glass", "box", "BoxCollider", "static_gs_background", "add_object");
        AddEntry("door", "door", new Vector3(0.9f, 2.0f, 0.08f), "wood", "box", "BoxCollider", "static_gs_background", "add_object");
        AddEntry("desk", "desk", new Vector3(1.4f, 0.75f, 0.7f), "wood", "compound_box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "place_relative", "group_objects", "modify_material");
        AddEntry("chair", "chair", new Vector3(0.55f, 0.9f, 0.55f), "fabric", "compound_box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "place_relative", "group_objects", "modify_material");
        AddEntry("sofa", "sofa", new Vector3(1.8f, 0.8f, 0.8f), "fabric", "compound_box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "place_relative", "modify_material");
        AddEntry("bookshelf", "bookshelf", new Vector3(1.2f, 1.8f, 0.35f), "wood", "compound_box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "place_relative", "modify_material");
        AddEntry("coffee_table", "coffee_table", new Vector3(1.0f, 0.4f, 0.55f), "wood", "compound_box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "place_relative", "modify_material");
        AddEntry("ceiling_light", "ceiling_light", new Vector3(0.35f, 0.12f, 0.35f), "warm_light", "light_proxy", "BoxCollider", "editable_proxy", "add_object", "modify_light");
        AddEntry("desk_lamp", "desk_lamp", new Vector3(0.25f, 0.5f, 0.25f), "warm_light", "light_proxy", "BoxCollider", "editable_proxy", "add_object", "move_object", "modify_light");
        AddEntry("floor_lamp", "floor_lamp", new Vector3(0.35f, 1.5f, 0.35f), "warm_light", "light_proxy", "BoxCollider", "editable_proxy", "add_object", "move_object", "modify_light");
        AddEntry("lamp", "lamp", new Vector3(0.35f, 1.5f, 0.35f), "warm_light", "light_proxy", "BoxCollider", "editable_proxy", "add_object", "move_object", "modify_light");
        AddEntry("rug", "rug", new Vector3(2.0f, 0.03f, 1.4f), "fabric", "box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "modify_material");
        AddEntry("plant", "plant", new Vector3(0.45f, 0.8f, 0.45f), "green", "compound_box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object");
        AddEntry("picture_frame", "picture_frame", new Vector3(0.8f, 0.55f, 0.04f), "wood", "box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object");
        AddEntry("book", "book", new Vector3(0.22f, 0.04f, 0.32f), "blue", "box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "modify_material");
        AddEntry("cup", "cup", new Vector3(0.18f, 0.18f, 0.18f), "white", "cylinder", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "modify_material");
        AddEntry("cube", "cube", Vector3.one, "default", "box", "BoxCollider", "editable_proxy", "add_object", "move_object", "remove_object", "modify_material");
        AddEntry("sphere", "sphere", Vector3.one, "default", "sphere", "SphereCollider", "editable_proxy", "add_object", "move_object", "remove_object", "modify_material");
        AddEntry("cylinder", "cylinder", Vector3.one, "default", "cylinder", "CapsuleCollider", "editable_proxy", "add_object", "move_object", "remove_object", "modify_material");
    }

    public bool IsSupportedCategory(string category)
    {
        return FindEntry(category) != null;
    }

    public VeriRenderObjectLibraryEntry FindEntry(string category)
    {
        EnsureDefaultEntries();
        string normalized = Normalize(category);
        foreach (VeriRenderObjectLibraryEntry entry in entries)
        {
            if (Normalize(entry.category) == normalized)
            {
                return entry;
            }
        }

        return null;
    }

    public GameObject CreateObject(string category, string objectId, Vector3 position, string materialStyle)
    {
        EnsureDefaultEntries();
        EnsureRoots();

        VeriRenderObjectLibraryEntry entry = FindEntry(category);
        if (entry == null)
        {
            entry = FindEntry("cube");
        }

        GameObject root = new GameObject(objectId);
        root.transform.position = position;
        root.transform.SetParent(GetParentFor(entry.category), true);
        EnsureObjectId(root, objectId);

        switch (Normalize(entry.category))
        {
            case "desk":
                BuildDesk(root.transform, entry.default_size, materialStyle);
                break;
            case "chair":
                BuildChair(root.transform, entry.default_size, materialStyle);
                break;
            case "sofa":
                BuildSofa(root.transform, entry.default_size, materialStyle);
                break;
            case "bookshelf":
                BuildBookshelf(root.transform, entry.default_size, materialStyle);
                break;
            case "coffee_table":
                BuildTable(root.transform, entry.default_size, materialStyle);
                break;
            case "floor_lamp":
            case "desk_lamp":
            case "ceiling_light":
            case "lamp":
                BuildLamp(root.transform, entry.default_size, materialStyle);
                break;
            case "plant":
                BuildPlant(root.transform, entry.default_size);
                break;
            case "sphere":
                AddPrimitive(root.transform, PrimitiveType.Sphere, entry.default_size, Vector3.zero, materialStyle);
                break;
            case "cylinder":
            case "cup":
                AddPrimitive(root.transform, PrimitiveType.Cylinder, entry.default_size, Vector3.zero, materialStyle);
                break;
            default:
                AddPrimitive(root.transform, PrimitiveType.Cube, entry.default_size, Vector3.zero, materialStyle);
                break;
        }

        SnapToGroundIfNeeded(root, entry.category);
        AddOrFitCollider(root);
        return root;
    }

    public void EnsureDemoRoom()
    {
        EnsureRoots();

        CreateStaticPart("Floor", "floor", new Vector3(0, -0.04f, 0), new Vector3(8, 0.08f, 6), "floor_01");
        CreateStaticPart("BackWall", "wall", new Vector3(0, 1.5f, 3), new Vector3(8, 3, 0.08f), "back_wall_01");
        CreateStaticPart("LeftWall", "wall", new Vector3(-4, 1.5f, 0), new Vector3(0.08f, 3, 6), "left_wall_01");
        CreateStaticPart("RightWall", "wall", new Vector3(4, 1.5f, 0), new Vector3(0.08f, 3, 6), "right_wall_01");
        CreateStaticPart("Window", "window", new Vector3(-2.2f, 1.65f, 2.94f), new Vector3(1.4f, 0.9f, 0.05f), "window_01");
        CreateStaticPart("Door", "door", new Vector3(2.8f, 1.0f, 2.94f), new Vector3(0.9f, 2.0f, 0.06f), "door_01");

        CreateInitialIfMissing("desk_01", "desk", new Vector3(-1.7f, 0.0f, 1.8f), "wood");
        CreateInitialIfMissing("chair_01", "chair", new Vector3(-1.7f, 0.0f, 0.9f), "fabric");
        CreateInitialIfMissing("sofa_01", "sofa", new Vector3(1.6f, 0.0f, -1.5f), "fabric");
        CreateInitialIfMissing("bookshelf_01", "bookshelf", new Vector3(3.2f, 0.0f, -0.2f), "wood");
        CreateInitialIfMissing("coffee_table_01", "coffee_table", new Vector3(1.6f, 0.0f, -0.3f), "wood");
        CreateInitialIfMissing("floor_lamp_01", "floor_lamp", new Vector3(2.8f, 0.0f, -1.8f), "warm_light");
        CreateInitialIfMissing("rug_01", "rug", new Vector3(1.6f, 0.0f, -0.35f), "fabric");
        CreateInitialIfMissing("plant_01", "plant", new Vector3(-3.2f, 0.0f, -2.0f), "green");
        CreateInitialIfMissing("picture_frame_01", "picture_frame", new Vector3(0, 1.55f, 2.93f), "wood");
        CreateInitialIfMissing("book_01", "book", new Vector3(-1.3f, 0.82f, 1.8f), "blue");
        CreateInitialIfMissing("cup_01", "cup", new Vector3(-1.9f, 0.86f, 1.65f), "white");

        EnsureLight("directional_light", LightType.Directional, new Vector3(45, -35, 0), 0.7f, Color.white);
        EnsureLight("warm_room_light", LightType.Point, new Vector3(0, 2.4f, 0), 1.2f, new Color(1.0f, 0.78f, 0.48f));
        EnsureLight("desk_lamp_light", LightType.Point, new Vector3(-1.8f, 1.2f, 1.6f), 0.8f, new Color(1.0f, 0.82f, 0.55f));
    }

    private void AddEntry(string category, string prefix, Vector3 size, string material, string proxy, string collider, string gsRole, params string[] operations)
    {
        entries.Add(new VeriRenderObjectLibraryEntry
        {
            category = category,
            default_object_id_prefix = prefix,
            default_size = size,
            default_material = material,
            proxy_mesh_type = proxy,
            collider_type = collider,
            gs_role = gsRole,
            supported_operations = new List<string>(operations),
            affordances = new List<string> { "editable", "selectable" }
        });
    }

    private void EnsureRoots()
    {
        if (roomRoot == null) roomRoot = EnsureRoot("RoomRoot", null);
        if (roomStaticRoot == null) roomStaticRoot = EnsureRoot("Room_Static", roomRoot);
        if (furnitureRoot == null) furnitureRoot = EnsureRoot("Furniture_Editable", roomRoot);
        if (decorRoot == null) decorRoot = EnsureRoot("Decor_Editable", roomRoot);
        if (lightingRoot == null) lightingRoot = EnsureRoot("Lighting", roomRoot);
    }

    private Transform EnsureRoot(string name, Transform parent)
    {
        GameObject obj = GameObject.Find(name);
        if (obj == null)
        {
            obj = new GameObject(name);
        }

        if (parent != null)
        {
            obj.transform.SetParent(parent, true);
        }

        return obj.transform;
    }

    private Transform GetParentFor(string category)
    {
        string normalized = Normalize(category);
        if (normalized == "floor" || normalized == "wall" || normalized == "window" || normalized == "door" || normalized == "room")
        {
            return roomStaticRoot;
        }

        if (normalized == "rug" || normalized == "plant" || normalized == "picture_frame" || normalized == "book" || normalized == "cup")
        {
            return decorRoot;
        }

        if (normalized.Contains("light") || normalized.Contains("lamp"))
        {
            return furnitureRoot;
        }

        return furnitureRoot;
    }

    private void CreateInitialIfMissing(string objectId, string category, Vector3 position, string materialStyle)
    {
        GameObject existing = GameObject.Find(objectId);
        if (existing != null)
        {
            RebuildInitialObjectIfNeeded(existing, objectId, category, materialStyle);
            SnapToGroundIfNeeded(existing, category);
            SnapToSupportSurfaceIfNeeded(existing, category);
            AddOrFitCollider(existing);
            return;
        }

        GameObject created = CreateObject(category, objectId, position, materialStyle);
        SnapToSupportSurfaceIfNeeded(created, category);
        AddOrFitCollider(created);
    }

    private void CreateStaticPart(string name, string category, Vector3 position, Vector3 scale, string objectId)
    {
        if (GameObject.Find(objectId) != null)
        {
            return;
        }

        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = objectId;
        part.transform.position = position;
        part.transform.localScale = scale;
        part.transform.SetParent(roomStaticRoot, true);
        part.GetComponent<Renderer>().material = GetMaterial(category == "window" ? "glass" : category == "door" ? "wood" : "warm_gray");
        EnsureObjectId(part, objectId);
    }

    private void EnsureLight(string name, LightType type, Vector3 transformValue, float intensity, Color color)
    {
        GameObject obj = GameObject.Find(name);
        if (obj == null)
        {
            obj = new GameObject(name);
            obj.transform.SetParent(lightingRoot, true);
        }

        Light light = obj.GetComponent<Light>();
        if (light == null)
        {
            light = obj.AddComponent<Light>();
        }

        light.type = type;
        light.intensity = intensity;
        light.color = color;
        if (type == LightType.Directional)
        {
            obj.transform.eulerAngles = transformValue;
        }
        else
        {
            obj.transform.position = transformValue;
            light.range = 6.0f;
        }
    }

    private void BuildDesk(Transform root, Vector3 size, string materialStyle)
    {
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, 0.08f, size.z), new Vector3(0, size.y * 0.5f, 0), materialStyle);
        AddLegs(root, size, materialStyle);
    }

    private void BuildTable(Transform root, Vector3 size, string materialStyle)
    {
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, 0.08f, size.z), new Vector3(0, size.y * 0.5f, 0), materialStyle);
        AddLegs(root, size, materialStyle);
    }

    private void BuildChair(Transform root, Vector3 size, string materialStyle)
    {
        float seatHeight = size.y * 0.5f;
        float seatThickness = 0.08f;
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, seatThickness, size.z), new Vector3(0, seatHeight, 0), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, size.y * 0.6f, 0.08f), new Vector3(0, seatHeight + size.y * 0.3f, size.z * 0.45f), materialStyle);
        AddChairLegs(root, size, seatHeight - seatThickness * 0.5f, materialStyle);
    }

    private void BuildSofa(Transform root, Vector3 size, string materialStyle)
    {
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, 0.25f, size.z), new Vector3(0, 0.25f, 0), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, 0.55f, 0.12f), new Vector3(0, 0.55f, size.z * 0.43f), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(0.12f, 0.35f, size.z), new Vector3(-size.x * 0.46f, 0.45f, 0), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(0.12f, 0.35f, size.z), new Vector3(size.x * 0.46f, 0.45f, 0), materialStyle);
    }

    private void BuildBookshelf(Transform root, Vector3 size, string materialStyle)
    {
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, size.y, 0.08f), new Vector3(0, size.y * 0.5f, 0), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, 0.06f, size.z), new Vector3(0, 0.1f, 0), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, 0.06f, size.z), new Vector3(0, size.y * 0.45f, 0), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, new Vector3(size.x, 0.06f, size.z), new Vector3(0, size.y * 0.8f, 0), materialStyle);
    }

    private void BuildLamp(Transform root, Vector3 size, string materialStyle)
    {
        AddPrimitive(root, PrimitiveType.Cylinder, new Vector3(0.06f, size.y, 0.06f), new Vector3(0, size.y * 0.5f, 0), "metal");
        AddPrimitive(root, PrimitiveType.Cylinder, new Vector3(size.x, 0.18f, size.z), new Vector3(0, size.y, 0), materialStyle);
        Light light = root.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1.0f, 0.82f, 0.55f);
        light.intensity = 0.9f;
        light.range = 4.0f;
    }

    private void BuildPlant(Transform root, Vector3 size)
    {
        AddPrimitive(root, PrimitiveType.Cylinder, new Vector3(size.x * 0.55f, size.y * 0.35f, size.z * 0.55f), new Vector3(0, size.y * 0.18f, 0), "clay");
        AddPrimitive(root, PrimitiveType.Sphere, new Vector3(size.x, size.y * 0.8f, size.z), new Vector3(0, size.y * 0.75f, 0), "green");
    }

    private void AddLegs(Transform root, Vector3 size, string materialStyle)
    {
        float x = size.x * 0.42f;
        float z = size.z * 0.42f;
        float y = size.y * 0.25f;
        Vector3 legSize = new Vector3(0.06f, size.y * 0.5f, 0.06f);
        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(-x, y, -z), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(x, y, -z), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(-x, y, z), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(x, y, z), materialStyle);
    }

    private void RebuildInitialObjectIfNeeded(GameObject root, string objectId, string category, string materialStyle)
    {
        if (root == null || objectId != "chair_01" || Normalize(category) != "chair")
        {
            return;
        }

        ClearGeneratedChildren(root.transform);
        VeriRenderObjectLibraryEntry entry = FindEntry(category);
        Vector3 size = entry != null ? entry.default_size : new Vector3(0.55f, 0.9f, 0.55f);
        BuildChair(root.transform, size, materialStyle);
    }

    private void ClearGeneratedChildren(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            GameObject child = root.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
    }

    private void AddChairLegs(Transform root, Vector3 size, float seatBottomY, string materialStyle)
    {
        float x = size.x * 0.38f;
        float z = size.z * 0.38f;
        float legHeight = Mathf.Max(seatBottomY, 0.1f);
        Vector3 legSize = new Vector3(0.06f, legHeight, 0.06f);
        float y = legHeight * 0.5f;

        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(-x, y, -z), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(x, y, -z), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(-x, y, z), materialStyle);
        AddPrimitive(root, PrimitiveType.Cube, legSize, new Vector3(x, y, z), materialStyle);
    }

    private GameObject AddPrimitive(Transform root, PrimitiveType type, Vector3 scale, Vector3 localPosition, string materialStyle)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = root.name + "_part";
        part.transform.SetParent(root, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = GetMaterial(materialStyle);
        }

        return part;
    }

    private void AddOrFitCollider(GameObject root)
    {
        BoxCollider collider = root.GetComponent<BoxCollider>();
        if (collider == null)
        {
            collider = root.AddComponent<BoxCollider>();
        }

        Bounds bounds = CalculateChildBounds(root);
        collider.center = root.transform.InverseTransformPoint(bounds.center);
        collider.size = new Vector3(
            SafeDivide(bounds.size.x, root.transform.lossyScale.x),
            SafeDivide(bounds.size.y, root.transform.lossyScale.y),
            SafeDivide(bounds.size.z, root.transform.lossyScale.z));
    }

    private void SnapToGroundIfNeeded(GameObject root, string category)
    {
        if (root == null || !ShouldSnapToGround(category))
        {
            return;
        }

        Bounds bounds = CalculateChildBounds(root);
        float offset = FloorTopY - bounds.min.y;
        root.transform.position += Vector3.up * offset;
        Physics.SyncTransforms();
    }

    private void SnapToSupportSurfaceIfNeeded(GameObject root, string category)
    {
        if (root == null || !ShouldSnapToSupportSurface(category))
        {
            return;
        }

        Bounds supportBounds;
        if (!TryGetSupportBounds("desk_01", out supportBounds))
        {
            SnapBottomToY(root, FloorTopY);
            return;
        }

        SnapBottomToY(root, supportBounds.max.y);
    }

    private void SnapBottomToY(GameObject root, float targetY)
    {
        Bounds bounds = CalculateChildBounds(root);
        float offset = targetY - bounds.min.y;
        root.transform.position += Vector3.up * offset;
        Physics.SyncTransforms();
    }

    private bool TryGetSupportBounds(string objectId, out Bounds bounds)
    {
        GameObject support = GameObject.Find(objectId);
        if (support == null)
        {
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            return false;
        }

        bounds = CalculateChildBounds(support);
        return true;
    }

    private bool ShouldSnapToGround(string category)
    {
        switch (Normalize(category))
        {
            case "desk":
            case "chair":
            case "sofa":
            case "bookshelf":
            case "coffee_table":
            case "floor_lamp":
            case "lamp":
            case "rug":
            case "plant":
            case "cube":
            case "sphere":
            case "cylinder":
                return true;
            default:
                return false;
        }
    }

    private bool ShouldSnapToSupportSurface(string category)
    {
        switch (Normalize(category))
        {
            case "book":
            case "cup":
                return true;
            default:
                return false;
        }
    }

    private Bounds CalculateChildBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(root.transform.position, Vector3.one);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private void EnsureObjectId(GameObject obj, string objectId)
    {
        VeriRenderObjectId id = obj.GetComponent<VeriRenderObjectId>();
        if (id == null)
        {
            id = obj.AddComponent<VeriRenderObjectId>();
        }

        id.object_id = objectId;
    }

    private Material GetMaterial(string style)
    {
        string key = string.IsNullOrWhiteSpace(style) ? "default" : style.ToLowerInvariant();
        if (materialCache.ContainsKey(key))
        {
            return materialCache[key];
        }

        Material material = new Material(Shader.Find("Standard"));
        material.color = StyleToColor(key);
        materialCache[key] = material;
        return material;
    }

    private Color StyleToColor(string style)
    {
        switch (Normalize(style))
        {
            case "red": return Color.red;
            case "blue": return Color.blue;
            case "green": return Color.green;
            case "yellow": return Color.yellow;
            case "wood": return new Color(0.55f, 0.32f, 0.16f);
            case "fabric": return new Color(0.42f, 0.48f, 0.55f);
            case "warm_gray": return new Color(0.62f, 0.58f, 0.52f);
            case "glass": return new Color(0.55f, 0.78f, 0.95f, 0.45f);
            case "warm_light": return new Color(1.0f, 0.82f, 0.55f);
            case "clay": return new Color(0.55f, 0.28f, 0.15f);
            case "metal": return new Color(0.45f, 0.45f, 0.45f);
            case "black": return Color.black;
            case "white": return Color.white;
            default: return Color.white;
        }
    }

    private float SafeDivide(float value, float divisor)
    {
        return Mathf.Abs(divisor) < 0.0001f ? value : value / Mathf.Abs(divisor);
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
    }
}
