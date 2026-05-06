using UnityEngine;

public class VeriRenderGSAdapter : MonoBehaviour
{
    public bool simulateGaussianUpdates = true;
    public string lastGaussianOperation = "";

    public void SyncTransform(VeriRenderProxyObject proxy)
    {
        if (proxy == null)
        {
            return;
        }

        lastGaussianOperation = "sync_transform";
        proxy.gaussian_position = proxy.visual_bounds_center;
        proxy.preview_state = "transform_preview_applied";
        proxy.local_visual_update_state = "transform_synced";
        proxy.refinement_state = "pending_refinement";
        proxy.consistency_state = "pending_check";
        UnityEngine.Debug.Log("VeriRender-GS adapter sync transform: " + proxy.object_id);
    }

    public void ApplyLocalMaterialEdit(VeriRenderProxyObject proxy, string materialStyle)
    {
        if (proxy == null)
        {
            return;
        }

        lastGaussianOperation = "local_material_edit";
        proxy.material_style = materialStyle;
        proxy.gaussian_sh_color = ParseColor(materialStyle);
        proxy.preview_state = "material_preview_applied";
        proxy.local_visual_update_state = "material_synced";
        proxy.refinement_state = "pending_refinement";
        proxy.consistency_state = "pending_check";
        UnityEngine.Debug.Log("VeriRender-GS adapter local material edit: " + proxy.object_id + " -> " + materialStyle);
        RequestDensification(proxy.gaussian_roi_id);
    }

    public void CompleteSimulatedRefinement(VeriRenderProxyObject proxy)
    {
        if (proxy == null || !simulateGaussianUpdates)
        {
            return;
        }

        proxy.refinement_state = "completed";
        proxy.consistency_state = "checked";
        lastGaussianOperation = "simulated_refinement_completed";
        UnityEngine.Debug.Log("VeriRender-GS simulated refinement completed: " + proxy.object_id);
    }

    public void RequestPruning(string roiId)
    {
        lastGaussianOperation = "pruning_requested";
        UnityEngine.Debug.Log("VeriRender-GS pruning requested: " + roiId);
    }

    public void RequestDensification(string roiId)
    {
        lastGaussianOperation = "densification_requested";
        UnityEngine.Debug.Log("VeriRender-GS refinement queued: " + roiId);
    }

    private Color ParseColor(string colorName)
    {
        if (string.IsNullOrWhiteSpace(colorName))
        {
            return Color.white;
        }

        switch (colorName.ToLowerInvariant())
        {
            case "red":
                return Color.red;
            case "green":
                return Color.green;
            case "blue":
                return Color.blue;
            case "yellow":
                return Color.yellow;
            case "black":
                return Color.black;
            case "gray":
            case "grey":
                return Color.gray;
            default:
                return Color.white;
        }
    }
}
