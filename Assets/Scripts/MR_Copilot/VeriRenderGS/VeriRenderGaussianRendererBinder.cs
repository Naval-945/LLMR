using System;
using GaussianSplatting.Runtime;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class VeriRenderGaussianRendererBinder : MonoBehaviour
{
    public VeriRenderGSCategoryAssetLibrary categoryAssetLibrary;
    public VeriRenderProxyRegistry proxyRegistry;
    public VeriRenderSceneGraph sceneGraph;
    public bool hideProxyRenderersWhenSplatVisible = false;
    public float defaultSplatScale = 1.0f;
    public float defaultOpacityScale = 1.0f;
    public string lastRendererState = "";

    public GaussianSplatRenderer BindRenderer(VeriRenderProxyObject proxy, string category)
    {
        EnsureComponents();
        if (proxy == null)
        {
            lastRendererState = "missing_proxy";
            return null;
        }

        VeriRenderGSCategoryAsset categoryAsset;
        if (categoryAssetLibrary == null || !categoryAssetLibrary.TryFind(category, out categoryAsset))
        {
            lastRendererState = "missing_category_asset:" + category;
            return null;
        }

        GaussianSplatAsset unityAsset = LoadUnityGaussianAsset(categoryAsset.unity_gaussian_asset_path);
        if (unityAsset == null)
        {
            lastRendererState = "missing_unity_gaussian_asset:" + categoryAsset.unity_gaussian_asset_path;
            Debug.LogWarning("VeriRender-GS Gaussian renderer asset not found. Import PLY first: " + categoryAsset.unity_gaussian_asset_path);
            return null;
        }

        GaussianSplatRenderer renderer = FindOrCreateRenderer(proxy.object_id);
        AssignRendererResources(renderer);
        renderer.m_Asset = unityAsset;
        renderer.m_SplatScale = defaultSplatScale;
        renderer.m_OpacityScale = defaultOpacityScale;
        renderer.m_SHOnly = false;
        renderer.m_RenderMode = GaussianSplatRenderer.RenderMode.Splats;
        AlignRenderer(renderer, proxy, unityAsset, categoryAsset);
        renderer.EnsureMaterials();
        renderer.EnsureSorterAndRegister();

        if (hideProxyRenderersWhenSplatVisible)
        {
            SetProxyRendererVisibility(proxy.gameObject, false);
        }

        lastRendererState = "bound:" + proxy.object_id;
        Debug.Log("VeriRender-GS Gaussian renderer bound: " + proxy.object_id + " -> " + categoryAsset.unity_gaussian_asset_path);
        return renderer;
    }

    private void AssignRendererResources(GaussianSplatRenderer renderer)
    {
        if (renderer == null)
        {
            return;
        }

#if UNITY_EDITOR
        if (renderer.m_ShaderSplats == null)
        {
            renderer.m_ShaderSplats = AssetDatabase.LoadAssetAtPath<Shader>("Packages/org.nesnausk.gaussian-splatting/Shaders/RenderGaussianSplats.shader");
        }

        if (renderer.m_ShaderComposite == null)
        {
            renderer.m_ShaderComposite = AssetDatabase.LoadAssetAtPath<Shader>("Packages/org.nesnausk.gaussian-splatting/Shaders/GaussianComposite.shader");
        }

        if (renderer.m_ShaderDebugPoints == null)
        {
            renderer.m_ShaderDebugPoints = AssetDatabase.LoadAssetAtPath<Shader>("Packages/org.nesnausk.gaussian-splatting/Shaders/GaussianDebugRenderPoints.shader");
        }

        if (renderer.m_ShaderDebugBoxes == null)
        {
            renderer.m_ShaderDebugBoxes = AssetDatabase.LoadAssetAtPath<Shader>("Packages/org.nesnausk.gaussian-splatting/Shaders/GaussianDebugRenderBoxes.shader");
        }

        if (renderer.m_CSSplatUtilities == null)
        {
            renderer.m_CSSplatUtilities = AssetDatabase.LoadAssetAtPath<ComputeShader>("Packages/org.nesnausk.gaussian-splatting/Shaders/SplatUtilities.compute");
        }

        if (renderer.m_ShaderSplats == null ||
            renderer.m_ShaderComposite == null ||
            renderer.m_ShaderDebugPoints == null ||
            renderer.m_ShaderDebugBoxes == null ||
            renderer.m_CSSplatUtilities == null)
        {
            lastRendererState = "missing_renderer_resources";
            Debug.LogWarning("VeriRender-GS Gaussian renderer resource references are incomplete. Check the Unity Gaussian Splatting package import.");
        }
#endif
    }

    public void SyncRendererTransform(VeriRenderProxyObject proxy, string category)
    {
        GaussianSplatRenderer renderer = FindRenderer(proxy == null ? "" : proxy.object_id);
        if (renderer == null || renderer.m_Asset == null || proxy == null)
        {
            return;
        }

        VeriRenderGSCategoryAsset categoryAsset;
        if (categoryAssetLibrary == null || !categoryAssetLibrary.TryFind(category, out categoryAsset))
        {
            categoryAsset = null;
        }

        AlignRenderer(renderer, proxy, renderer.m_Asset, categoryAsset);
        lastRendererState = "transform_synced:" + proxy.object_id;
    }

    public void ApplyVisualEdit(VeriRenderProxyObject proxy, string category, string style)
    {
        GaussianSplatRenderer renderer = BindRenderer(proxy, category);
        if (renderer == null)
        {
            return;
        }

        string normalized = Normalize(style);
        if (normalized.Contains("blue") || normalized.Contains("red") || normalized.Contains("green") || normalized.Contains("warm"))
        {
            renderer.m_OpacityScale = Mathf.Clamp(defaultOpacityScale * 1.15f, 0.05f, 20.0f);
            renderer.m_SplatScale = Mathf.Clamp(defaultSplatScale * 1.05f, 0.1f, 2.0f);
        }

        proxy.local_visual_update_state = "gaussian_renderer_style_" + (string.IsNullOrWhiteSpace(normalized) ? "updated" : normalized);
        lastRendererState = "visual_edit:" + proxy.object_id + ":" + normalized;
        Debug.Log("VeriRender-GS Gaussian renderer visual edit requested: " + proxy.object_id + " -> " + style);
    }

    public GaussianSplatRenderer FindRenderer(string objectId)
    {
        if (string.IsNullOrWhiteSpace(objectId))
        {
            return null;
        }

        GameObject obj = GameObject.Find(objectId + "_GaussianRenderer");
        return obj == null ? null : obj.GetComponent<GaussianSplatRenderer>();
    }

    private GaussianSplatRenderer FindOrCreateRenderer(string objectId)
    {
        GameObject obj = GameObject.Find(objectId + "_GaussianRenderer");
        if (obj == null)
        {
            obj = new GameObject(objectId + "_GaussianRenderer");
        }

        GaussianSplatRenderer renderer = obj.GetComponent<GaussianSplatRenderer>();
        if (renderer == null)
        {
            renderer = obj.AddComponent<GaussianSplatRenderer>();
        }

        return renderer;
    }

    private void AlignRenderer(GaussianSplatRenderer renderer, VeriRenderProxyObject proxy, GaussianSplatAsset asset, VeriRenderGSCategoryAsset categoryAsset)
    {
        proxy.RefreshBounds();
        Vector3 assetSize = asset.boundsMax - asset.boundsMin;
        Vector3 proxySize = proxy.visual_bounds_size;
        Vector3 scale = new Vector3(
            SafeScale(proxySize.x, assetSize.x),
            SafeScale(proxySize.y, assetSize.y),
            SafeScale(proxySize.z, assetSize.z));

        Vector3 assetCenter = (asset.boundsMin + asset.boundsMax) * 0.5f;
        renderer.transform.rotation = proxy.transform.rotation;
        renderer.transform.localScale = scale;
        renderer.transform.position = proxy.visual_bounds_center - renderer.transform.rotation * Vector3.Scale(assetCenter, scale);

        if (categoryAsset != null && categoryAsset.use_gaussian_transform_override)
        {
            renderer.transform.rotation = proxy.transform.rotation * Quaternion.Euler(categoryAsset.gaussian_rotation_euler_offset);
            renderer.transform.localScale = categoryAsset.gaussian_scale_override;
            renderer.transform.position = proxy.transform.TransformPoint(categoryAsset.gaussian_position_offset);
        }
    }

    private float SafeScale(float target, float source)
    {
        if (Mathf.Abs(source) < 0.0001f)
        {
            return 1.0f;
        }

        return Mathf.Max(0.0001f, target / source);
    }

    private GaussianSplatAsset LoadUnityGaussianAsset(string assetPath)
    {
#if UNITY_EDITOR
        if (!string.IsNullOrWhiteSpace(assetPath))
        {
            return AssetDatabase.LoadAssetAtPath<GaussianSplatAsset>(assetPath);
        }
#endif
        return null;
    }

    private void SetProxyRendererVisibility(GameObject proxyRoot, bool visible)
    {
        if (proxyRoot == null)
        {
            return;
        }

        foreach (Renderer renderer in proxyRoot.GetComponentsInChildren<Renderer>())
        {
            renderer.enabled = visible;
        }
    }

    private void EnsureComponents()
    {
        if (categoryAssetLibrary == null)
        {
            categoryAssetLibrary = GetComponent<VeriRenderGSCategoryAssetLibrary>();
            if (categoryAssetLibrary == null) categoryAssetLibrary = gameObject.AddComponent<VeriRenderGSCategoryAssetLibrary>();
        }

        if (proxyRegistry == null)
        {
            proxyRegistry = GetComponent<VeriRenderProxyRegistry>();
            if (proxyRegistry == null) proxyRegistry = gameObject.AddComponent<VeriRenderProxyRegistry>();
        }

        if (sceneGraph == null)
        {
            sceneGraph = GetComponent<VeriRenderSceneGraph>();
            if (sceneGraph == null) sceneGraph = gameObject.AddComponent<VeriRenderSceneGraph>();
        }
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant().Replace(" ", "_");
    }
}
