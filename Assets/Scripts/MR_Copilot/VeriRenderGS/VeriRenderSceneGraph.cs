using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderSceneNode
{
    public string object_id;
    public string name;
    public string category;
    public List<string> aliases = new List<string>();
    public List<string> semantic_tags = new List<string>();
    public Vector3 position;
    public Vector3 scale;
    public Color color;
    public bool active;
    public Vector3 visual_bounds_center;
    public Vector3 visual_bounds_size;
    public Vector3 collider_bounds_center;
    public Vector3 collider_bounds_size;
    public bool has_visual_bounds;
    public bool has_collider_bounds;
    public float alignment_error;
    public string proxy_mesh_type;
    public string collider_type;
    public string material_style;
    public string gs_anchor_id;
    public string gaussian_roi_id;
    public string preview_state;
    public string refinement_state;
    public float render_quality_score;
    public string created_by_transaction;
    public string last_modified_by_transaction;
    public List<string> history = new List<string>();
}

[Serializable]
public class VeriRenderSceneGraphDiff
{
    public List<string> added_objects = new List<string>();
    public List<string> removed_objects = new List<string>();
    public List<string> transform_changes = new List<string>();
    public List<string> material_changes = new List<string>();
    public List<string> physics_changes = new List<string>();
    public List<string> proxy_changes = new List<string>();
}

public class VeriRenderSceneGraph : MonoBehaviour
{
    public List<VeriRenderSceneNode> nodes = new List<VeriRenderSceneNode>();
    public VeriRenderSceneGraphDiff lastDiff = new VeriRenderSceneGraphDiff();
    private List<VeriRenderSceneNode> previousNodes = new List<VeriRenderSceneNode>();

    public void Refresh()
    {
        Physics.SyncTransforms();
        previousNodes = CloneNodes(nodes);
        nodes.Clear();
        GameObject[] allObjects = FindObjectsOfType<GameObject>();

        foreach (GameObject obj in allObjects)
        {
            if (!obj.scene.IsValid() || obj.hideFlags != HideFlags.None)
            {
                continue;
            }

            if (IsGeneratedPartOfSemanticObject(obj))
            {
                continue;
            }

            Renderer renderer = obj.GetComponent<Renderer>();
            Collider collider = obj.GetComponent<Collider>();
            VeriRenderProxyObject proxy = obj.GetComponent<VeriRenderProxyObject>();
            bool hasVisualBounds;
            bool hasColliderBounds;
            Bounds visualBounds = CalculateRendererBounds(obj, out hasVisualBounds);
            Bounds colliderBounds = CalculateColliderBounds(obj, out hasColliderBounds);
            nodes.Add(new VeriRenderSceneNode
            {
                object_id = GetObjectId(obj),
                name = obj.name,
                category = InferCategory(obj),
                aliases = BuildAliases(obj),
                semantic_tags = BuildSemanticTags(obj),
                position = obj.transform.position,
                scale = obj.transform.localScale,
                color = ReadMaterialColor(renderer),
                active = obj.activeInHierarchy,
                visual_bounds_center = visualBounds.center,
                visual_bounds_size = visualBounds.size,
                collider_bounds_center = colliderBounds.center,
                collider_bounds_size = colliderBounds.size,
                has_visual_bounds = hasVisualBounds,
                has_collider_bounds = hasColliderBounds,
                alignment_error = hasVisualBounds && hasColliderBounds ? Vector3.Distance(visualBounds.center, colliderBounds.center) : 0f,
                proxy_mesh_type = proxy == null ? "" : proxy.proxy_mesh_type,
                collider_type = collider == null ? "" : collider.GetType().Name,
                material_style = proxy == null ? ColorToName(ReadMaterialColor(renderer)) : proxy.material_style,
                gs_anchor_id = proxy == null ? "" : proxy.gs_anchor_id,
                gaussian_roi_id = proxy == null ? "" : proxy.gaussian_roi_id,
                preview_state = proxy == null ? "" : proxy.preview_state,
                refinement_state = proxy == null ? "" : proxy.refinement_state,
                render_quality_score = proxy == null ? 0f : proxy.quality_score
            });
        }

        lastDiff = BuildDiff(previousNodes, nodes);
    }

    public GameObject FindObject(string objectIdOrName)
    {
        if (string.IsNullOrWhiteSpace(objectIdOrName))
        {
            return null;
        }

        GameObject exact = GameObject.Find(objectIdOrName);
        if (exact != null)
        {
            return exact;
        }

        GameObject[] allObjects = FindObjectsOfType<GameObject>();
        foreach (GameObject obj in allObjects)
        {
            if (string.Equals(GetObjectId(obj), objectIdOrName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(obj.name, objectIdOrName, StringComparison.OrdinalIgnoreCase))
            {
                return obj;
            }
        }

        return null;
    }

    public VeriRenderSceneNode FindNode(string objectId)
    {
        return FindNode(nodes, objectId);
    }

    public List<string> FindObjectIdsByCollectionReference(string reference)
    {
        List<string> matches = new List<string>();
        string normalized = Normalize(reference);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return matches;
        }

        foreach (VeriRenderSceneNode node in nodes)
        {
            if (node == null || string.IsNullOrWhiteSpace(node.object_id))
            {
                continue;
            }

            if (CollectionMatchesNode(normalized, node))
            {
                AddUnique(matches, node.object_id);
            }
        }

        return matches;
    }

    public string GetObjectId(GameObject obj)
    {
        VeriRenderObjectId existing = obj.GetComponent<VeriRenderObjectId>();
        if (existing != null && !string.IsNullOrWhiteSpace(existing.object_id))
        {
            return existing.object_id;
        }

        return obj.name;
    }

    public string EnsureObjectId(GameObject obj, string preferredId)
    {
        VeriRenderObjectId objectId = obj.GetComponent<VeriRenderObjectId>();
        if (objectId == null)
        {
            objectId = obj.AddComponent<VeriRenderObjectId>();
        }

        objectId.object_id = string.IsNullOrWhiteSpace(preferredId) ? obj.name : preferredId;
        return objectId.object_id;
    }

    private bool IsGeneratedPartOfSemanticObject(GameObject obj)
    {
        if (obj.GetComponent<VeriRenderObjectId>() != null)
        {
            return false;
        }

        Transform parent = obj.transform.parent;
        while (parent != null)
        {
            if (parent.GetComponent<VeriRenderObjectId>() != null)
            {
                return true;
            }

            parent = parent.parent;
        }

        return false;
    }

    private string InferCategory(GameObject obj)
    {
        string lower = obj.name.ToLowerInvariant();
        if (lower.Contains("coffee_table")) return "coffee_table";
        if (lower.Contains("picture_frame")) return "picture_frame";
        if (lower.Contains("ceiling_light")) return "ceiling_light";
        if (lower.Contains("desk_lamp")) return "desk_lamp";
        if (lower.Contains("floor_lamp")) return "floor_lamp";
        if (lower.Contains("bookshelf")) return "bookshelf";
        if (lower.Contains("desk")) return "desk";
        if (lower.Contains("chair")) return "chair";
        if (lower.Contains("sofa")) return "sofa";
        if (lower.Contains("rug")) return "rug";
        if (lower.Contains("plant")) return "plant";
        if (lower.Contains("book")) return "book";
        if (lower.Contains("cup")) return "cup";
        if (lower.Contains("wall")) return "wall";
        if (lower.Contains("floor")) return "floor";
        if (lower.Contains("window")) return "window";
        if (lower.Contains("door")) return "door";
        if (lower.Contains("cube")) return "cube";
        if (lower.Contains("sphere")) return "sphere";
        if (lower.Contains("cylinder")) return "cylinder";
        if (lower.Contains("light")) return "light";
        if (lower.Contains("camera")) return "camera";

        MeshFilter meshFilter = obj.GetComponent<MeshFilter>();
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            return meshFilter.sharedMesh.name.ToLowerInvariant();
        }

        return "unknown";
    }

    private Color ReadMaterialColor(Renderer renderer)
    {
        if (renderer == null || renderer.sharedMaterial == null)
        {
            return Color.clear;
        }

        Material material = renderer.sharedMaterial;
        if (material.HasProperty("_Color"))
        {
            return material.color;
        }

        if (material.HasProperty("_BaseColor"))
        {
            return material.GetColor("_BaseColor");
        }

        return Color.clear;
    }

    private Bounds CalculateRendererBounds(GameObject obj, out bool hasBounds)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        hasBounds = renderers.Length > 0;
        if (!hasBounds)
        {
            return new Bounds();
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private Bounds CalculateColliderBounds(GameObject obj, out bool hasBounds)
    {
        Collider[] colliders = obj.GetComponentsInChildren<Collider>();
        hasBounds = colliders.Length > 0;
        if (!hasBounds)
        {
            return new Bounds();
        }

        Bounds bounds = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++)
        {
            bounds.Encapsulate(colliders[i].bounds);
        }

        return bounds;
    }

    private List<string> BuildAliases(GameObject obj)
    {
        List<string> aliases = new List<string>();
        AddAlias(aliases, GetObjectId(obj));
        AddAlias(aliases, obj.name);
        AddAlias(aliases, InferCategory(obj));
        string color = ColorToName(ReadMaterialColor(obj.GetComponent<Renderer>()));
        string category = InferCategory(obj);
        if (!string.IsNullOrWhiteSpace(color) && !string.IsNullOrWhiteSpace(category))
        {
            AddAlias(aliases, color + " " + category);
        }

        return aliases;
    }

    private List<string> BuildSemanticTags(GameObject obj)
    {
        List<string> tags = new List<string>();
        AddAlias(tags, InferCategory(obj));
        if (obj.GetComponentInChildren<Renderer>() != null) AddAlias(tags, "renderable");
        if (obj.GetComponentInChildren<Collider>() != null) AddAlias(tags, "collidable");
        if (obj.GetComponent<VeriRenderProxyObject>() != null) AddAlias(tags, "proxy");
        return tags;
    }

    private bool CollectionMatchesNode(string collection, VeriRenderSceneNode node)
    {
        string category = Normalize(node.category);
        if (collection == "furniture" || collection == "all_furniture")
        {
            return category == "desk" ||
                   category == "chair" ||
                   category == "sofa" ||
                   category == "bookshelf" ||
                   category == "coffee_table";
        }

        if (collection == "decor" || collection == "decorations" || collection == "all_decor")
        {
            return category == "rug" ||
                   category == "plant" ||
                   category == "picture_frame" ||
                   category == "book" ||
                   category == "cup";
        }

        if (collection == "lights" || collection == "all_lights" || collection == "scene_lights")
        {
            return category == "light" ||
                   category == "ceiling_light" ||
                   category == "desk_lamp" ||
                   category == "floor_lamp" ||
                   category == "lamp";
        }

        return false;
    }

    private void AddAlias(List<string> values, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        foreach (string existing in values)
        {
            if (string.Equals(existing, value, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        values.Add(value);
    }

    private void AddUnique(List<string> values, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        foreach (string existing in values)
        {
            if (string.Equals(existing, value, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        values.Add(value);
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant().Replace(" ", "_");
    }

    private VeriRenderSceneGraphDiff BuildDiff(List<VeriRenderSceneNode> before, List<VeriRenderSceneNode> after)
    {
        VeriRenderSceneGraphDiff diff = new VeriRenderSceneGraphDiff();
        foreach (VeriRenderSceneNode node in after)
        {
            VeriRenderSceneNode old = FindNode(before, node.object_id);
            if (old == null)
            {
                diff.added_objects.Add(node.object_id);
                continue;
            }

            if (old.position != node.position || old.scale != node.scale)
            {
                diff.transform_changes.Add(node.object_id);
            }

            if (old.color != node.color)
            {
                diff.material_changes.Add(node.object_id);
            }

            if (old.collider_bounds_center != node.collider_bounds_center || old.collider_bounds_size != node.collider_bounds_size)
            {
                diff.physics_changes.Add(node.object_id);
            }

            if (old.gaussian_roi_id != node.gaussian_roi_id || old.alignment_error != node.alignment_error)
            {
                diff.proxy_changes.Add(node.object_id);
            }
        }

        foreach (VeriRenderSceneNode node in before)
        {
            if (FindNode(after, node.object_id) == null)
            {
                diff.removed_objects.Add(node.object_id);
            }
        }

        return diff;
    }

    private VeriRenderSceneNode FindNode(List<VeriRenderSceneNode> source, string objectId)
    {
        foreach (VeriRenderSceneNode node in source)
        {
            if (string.Equals(node.object_id, objectId, StringComparison.OrdinalIgnoreCase))
            {
                return node;
            }
        }

        return null;
    }

    private List<VeriRenderSceneNode> CloneNodes(List<VeriRenderSceneNode> source)
    {
        List<VeriRenderSceneNode> clones = new List<VeriRenderSceneNode>();
        foreach (VeriRenderSceneNode node in source)
        {
            clones.Add(new VeriRenderSceneNode
            {
                object_id = node.object_id,
                name = node.name,
                category = node.category,
                position = node.position,
                scale = node.scale,
                color = node.color,
                active = node.active,
                visual_bounds_center = node.visual_bounds_center,
                visual_bounds_size = node.visual_bounds_size,
                collider_bounds_center = node.collider_bounds_center,
                collider_bounds_size = node.collider_bounds_size,
                has_visual_bounds = node.has_visual_bounds,
                has_collider_bounds = node.has_collider_bounds,
                alignment_error = node.alignment_error,
                proxy_mesh_type = node.proxy_mesh_type,
                collider_type = node.collider_type,
                material_style = node.material_style,
                gs_anchor_id = node.gs_anchor_id,
                gaussian_roi_id = node.gaussian_roi_id,
                preview_state = node.preview_state,
                refinement_state = node.refinement_state,
                render_quality_score = node.render_quality_score
            });
        }

        return clones;
    }

    private string ColorToName(Color color)
    {
        if (color == Color.red) return "red";
        if (color == Color.green) return "green";
        if (color == Color.blue) return "blue";
        if (color == Color.yellow) return "yellow";
        if (color == Color.white) return "white";
        if (color == Color.black) return "black";
        if (color == Color.gray || color == Color.grey) return "gray";
        return "";
    }
}
