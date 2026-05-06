using UnityEngine;

public class VeriRenderProxyAlignmentChecker : MonoBehaviour
{
    public float ComputeAlignmentError(VeriRenderProxyObject proxy)
    {
        if (proxy == null)
        {
            return 0.0f;
        }

        proxy.RefreshBounds();
        float centerError = Vector3.Distance(proxy.visual_bounds_center, proxy.collider_bounds_center);
        float sizeError = Vector3.Distance(proxy.visual_bounds_size, proxy.collider_bounds_size);
        proxy.alignment_error = centerError + sizeError;
        proxy.consistency_state = proxy.alignment_error <= 0.05f ? "checked" : "misaligned";
        UnityEngine.Debug.Log("VeriRender-GS proxy alignment error: " + proxy.object_id + " = " + proxy.alignment_error.ToString("F3"));
        return proxy.alignment_error;
    }
}
