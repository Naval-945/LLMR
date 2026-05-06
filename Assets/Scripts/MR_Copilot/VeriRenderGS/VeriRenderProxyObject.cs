using UnityEngine;

public class VeriRenderProxyObject : MonoBehaviour
{
    public string object_id;
    public string semantic_category;
    public string proxy_mesh_type;
    public string collider_type;
    public string material_style;
    public string gs_anchor_id;
    public string gaussian_roi_id;
    public Vector3 gaussian_position;
    public Vector3 gaussian_covariance = Vector3.one;
    public float gaussian_opacity = 1.0f;
    public Color gaussian_sh_color = Color.white;
    public string preview_state = "none";
    public string refinement_state = "none";
    public string local_visual_update_state = "none";
    public string consistency_state = "unchecked";
    public Vector3 visual_bounds_center;
    public Vector3 visual_bounds_size;
    public Vector3 collider_bounds_center;
    public Vector3 collider_bounds_size;
    public float alignment_error;
    public float quality_score;

    public void RefreshFromGameObject(VeriRenderSceneGraph sceneGraph)
    {
        object_id = sceneGraph.GetObjectId(gameObject);
        if (string.IsNullOrWhiteSpace(semantic_category))
        {
            semantic_category = InferCategory();
        }

        proxy_mesh_type = InferMeshType();
        collider_type = InferColliderType();
        RefreshBounds();
        gaussian_position = visual_bounds_center;
    }

    public void RefreshBounds()
    {
        Physics.SyncTransforms();
        Renderer renderer = GetComponent<Renderer>();
        Renderer[] childRenderers = GetComponentsInChildren<Renderer>();
        if (renderer != null)
        {
            visual_bounds_center = renderer.bounds.center;
            visual_bounds_size = renderer.bounds.size;
        }
        else if (childRenderers.Length > 0)
        {
            Bounds bounds = childRenderers[0].bounds;
            for (int i = 1; i < childRenderers.Length; i++)
            {
                bounds.Encapsulate(childRenderers[i].bounds);
            }

            visual_bounds_center = bounds.center;
            visual_bounds_size = bounds.size;
        }

        Collider collider = GetComponent<Collider>();
        Collider[] childColliders = GetComponentsInChildren<Collider>();
        if (collider != null)
        {
            collider_bounds_center = collider.bounds.center;
            collider_bounds_size = collider.bounds.size;
        }
        else if (childColliders.Length > 0)
        {
            Bounds bounds = childColliders[0].bounds;
            for (int i = 1; i < childColliders.Length; i++)
            {
                bounds.Encapsulate(childColliders[i].bounds);
            }

            collider_bounds_center = bounds.center;
            collider_bounds_size = bounds.size;
        }
    }

    private string InferCategory()
    {
        string lowerName = gameObject.name.ToLowerInvariant();
        if (lowerName.Contains("cube")) return "cube";
        if (lowerName.Contains("sphere")) return "sphere";
        if (lowerName.Contains("cylinder")) return "cylinder";
        return "unknown";
    }

    private string InferMeshType()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();
        if (meshFilter == null || meshFilter.sharedMesh == null)
        {
            return "none";
        }

        return meshFilter.sharedMesh.name;
    }

    private string InferColliderType()
    {
        Collider collider = GetComponent<Collider>();
        return collider == null ? "none" : collider.GetType().Name;
    }
}
