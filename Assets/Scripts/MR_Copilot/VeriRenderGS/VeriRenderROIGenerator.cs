using UnityEngine;

public class VeriRenderROIGenerator : MonoBehaviour
{
    public string GenerateOrUpdateROI(VeriRenderProxyObject proxy)
    {
        if (proxy == null)
        {
            return "";
        }

        proxy.RefreshBounds();
        if (string.IsNullOrWhiteSpace(proxy.gaussian_roi_id))
        {
            proxy.gaussian_roi_id = "roi_" + proxy.object_id;
        }

        if (string.IsNullOrWhiteSpace(proxy.gs_anchor_id))
        {
            proxy.gs_anchor_id = "gs_anchor_" + proxy.object_id;
        }

        proxy.gaussian_position = proxy.visual_bounds_center;
        proxy.gaussian_covariance = proxy.visual_bounds_size == Vector3.zero ? Vector3.one : proxy.visual_bounds_size * 0.5f;
        proxy.gaussian_opacity = 1.0f;
        UnityEngine.Debug.Log("VeriRender-GS ROI selected: " + proxy.object_id + " -> " + proxy.gaussian_roi_id);
        return proxy.gaussian_roi_id;
    }
}
