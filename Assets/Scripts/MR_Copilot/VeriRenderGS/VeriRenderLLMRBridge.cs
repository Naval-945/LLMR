using System.Diagnostics;
using UnityEngine;

public class VeriRenderLLMRBridge : MonoBehaviour
{
    public VeriRenderManager manager;
    public VeriRenderJsonNormalizer normalizer;
    public VeriRenderMetricsLogger metricsLogger;
    public bool executeNormalizedTransaction = true;

    private void Awake()
    {
        EnsureComponents();
    }

    public void ExecuteBuilderJson(string builderJson, string fallbackRawText)
    {
        EnsureComponents();
        Stopwatch stopwatch = Stopwatch.StartNew();

        VeriRenderTransaction transaction;
        if (!normalizer.TryNormalize(builderJson, fallbackRawText, out transaction))
        {
            stopwatch.Stop();
            VeriRenderValidationResult validationFailure = normalizer.BuildFailureResult();
            metricsLogger.Log("", fallbackRawText, false, validationFailure, null, stopwatch.ElapsedMilliseconds);
            UnityEngine.Debug.LogError("VeriRender-GS normalization failed: " + validationFailure.errorType + " - " + validationFailure.message);
            return;
        }

        manager.transactionJson = JsonUtility.ToJson(transaction, true);
        UnityEngine.Debug.Log("VeriRender-GS normalized transaction: " + manager.transactionJson);

        if (executeNormalizedTransaction)
        {
            manager.RunTransactionFromInspector();
        }
    }

    private void EnsureComponents()
    {
        if (manager == null)
        {
            manager = GetComponent<VeriRenderManager>();
            if (manager == null) manager = gameObject.AddComponent<VeriRenderManager>();
        }

        if (normalizer == null)
        {
            normalizer = GetComponent<VeriRenderJsonNormalizer>();
            if (normalizer == null) normalizer = gameObject.AddComponent<VeriRenderJsonNormalizer>();
        }

        if (metricsLogger == null)
        {
            metricsLogger = GetComponent<VeriRenderMetricsLogger>();
            if (metricsLogger == null) metricsLogger = gameObject.AddComponent<VeriRenderMetricsLogger>();
        }
    }
}
