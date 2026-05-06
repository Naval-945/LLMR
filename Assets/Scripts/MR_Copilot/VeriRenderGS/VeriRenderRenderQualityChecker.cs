using UnityEngine;

public class VeriRenderRenderQualityChecker : MonoBehaviour
{
    public float EvaluateProxyQuality(VeriRenderProxyObject proxy)
    {
        if (proxy == null)
        {
            return 0.0f;
        }

        float score = 1.0f;
        if (proxy.visual_bounds_size == Vector3.zero) score -= 0.25f;
        if (proxy.collider_bounds_size == Vector3.zero) score -= 0.25f;
        score -= Mathf.Clamp01(proxy.alignment_error / 10.0f) * 0.5f;
        score = Mathf.Clamp01(score);
        proxy.quality_score = score;
        UnityEngine.Debug.Log("VeriRender-GS render quality proxy score: " + proxy.object_id + " = " + score.ToString("F2"));
        return score;
    }
}
