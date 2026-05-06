using System.IO;
using UnityEngine;

public class VeriRenderGSTrainingBridge : MonoBehaviour
{
    public string trainer_mode = "simulated"; // disabled / simulated / external_process
    public string python_executable = "python";
    public string trainer_repo_path = "";
    public string trainer_script_path = "";
    public string dataset_path = "";
    public string output_path = "";
    public string input_ply_path = "";
    public string output_ply_path = "";
    public string metrics_json_path = "";
    public string gs_asset_path = "";
    public int max_training_steps = 100;
    public string training_status = "idle";
    public string last_error = "";
    public bool fallback_to_simulated = true;

    public VeriRenderGSAssetRegistry assetRegistry;
    public VeriRenderGSExternalProcessRunner externalProcessRunner;

    public bool RequestTraining(VeriRenderProxyObject proxy, string operationType)
    {
        EnsureComponents();
        if (proxy == null)
        {
            training_status = "failed";
            last_error = "Proxy object is missing.";
            return false;
        }

        if (trainer_mode == "disabled")
        {
            training_status = "idle";
            assetRegistry.BindProxy(proxy, dataset_path, input_ply_path);
            return false;
        }

        if (trainer_mode == "simulated")
        {
            CompleteSimulated(proxy, operationType);
            return true;
        }

        if (trainer_mode == "external_process")
        {
            return RunExternal(proxy, operationType);
        }

        training_status = "failed";
        last_error = "Unknown trainer mode: " + trainer_mode;
        return false;
    }

    private bool RunExternal(VeriRenderProxyObject proxy, string operationType)
    {
        training_status = "running";
        assetRegistry.BindProxy(proxy, dataset_path, input_ply_path);
        string roiJsonPath = WriteRoiRequest(proxy, operationType);

        externalProcessRunner.python_executable = python_executable;
        externalProcessRunner.trainer_repo_path = trainer_repo_path;
        externalProcessRunner.trainer_script_path = trainer_script_path;
        externalProcessRunner.dataset_path = dataset_path;
        externalProcessRunner.output_path = ResolveOutputPath(proxy);
        externalProcessRunner.input_ply_path = input_ply_path;
        externalProcessRunner.max_training_steps = max_training_steps;

        string outputPly;
        string metricsJson;
        string error;
        bool success = externalProcessRunner.RunTraining(roiJsonPath, out outputPly, out metricsJson, out error);
        if (success)
        {
            output_ply_path = outputPly;
            metrics_json_path = metricsJson;
            gs_asset_path = outputPly;
            training_status = "completed";
            last_error = "";
            proxy.refinement_state = "external_completed";
            assetRegistry.BindOutput(proxy.gaussian_roi_id, proxy.gs_anchor_id, input_ply_path, output_ply_path, metrics_json_path, training_status, "");
            UnityEngine.Debug.Log("VeriRender-GS external trainer completed: " + proxy.gaussian_roi_id);
            return true;
        }

        last_error = error;
        if (fallback_to_simulated)
        {
            CompleteSimulated(proxy, operationType);
            training_status = "failed_fallback_simulated";
            assetRegistry.BindOutput(proxy.gaussian_roi_id, proxy.gs_anchor_id, input_ply_path, "", "", training_status, last_error);
            UnityEngine.Debug.LogWarning("VeriRender-GS external trainer failed; fallback simulated mode used. " + error);
            return true;
        }

        training_status = "failed";
        proxy.refinement_state = "external_failed";
        assetRegistry.BindOutput(proxy.gaussian_roi_id, proxy.gs_anchor_id, input_ply_path, "", "", training_status, last_error);
        UnityEngine.Debug.LogError("VeriRender-GS external trainer failed: " + error);
        return false;
    }

    private void CompleteSimulated(VeriRenderProxyObject proxy, string operationType)
    {
        training_status = "completed";
        last_error = "";
        gs_asset_path = string.IsNullOrWhiteSpace(input_ply_path) ? gs_asset_path : input_ply_path;
        proxy.refinement_state = "simulated_completed";
        proxy.preview_state = string.IsNullOrWhiteSpace(operationType) ? proxy.preview_state : operationType + "_preview_applied";
        assetRegistry.BindProxy(proxy, dataset_path, input_ply_path);
        assetRegistry.BindOutput(proxy.gaussian_roi_id, proxy.gs_anchor_id, input_ply_path, "", "", training_status, "");
    }

    private string WriteRoiRequest(VeriRenderProxyObject proxy, string operationType)
    {
        string directory = Path.Combine(Application.dataPath, "../../.agent_cache/experiments/gs_roi_requests");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, proxy.gaussian_roi_id + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".json");
        string json =
            "{\n" +
            "  \"gaussian_roi_id\": \"" + Escape(proxy.gaussian_roi_id) + "\",\n" +
            "  \"gs_anchor_id\": \"" + Escape(proxy.gs_anchor_id) + "\",\n" +
            "  \"object_id\": \"" + Escape(proxy.object_id) + "\",\n" +
            "  \"operation\": \"" + Escape(operationType) + "\",\n" +
            "  \"source_dataset_path\": \"" + Escape(dataset_path) + "\",\n" +
            "  \"input_ply_path\": \"" + Escape(input_ply_path) + "\",\n" +
            "  \"bounds_center\": \"" + proxy.visual_bounds_center + "\",\n" +
            "  \"bounds_size\": \"" + proxy.visual_bounds_size + "\"\n" +
            "}\n";
        File.WriteAllText(path, json);
        return path;
    }

    private string ResolveOutputPath(VeriRenderProxyObject proxy)
    {
        if (!string.IsNullOrWhiteSpace(output_path))
        {
            return output_path;
        }

        return Path.Combine(Application.dataPath, "../../.agent_cache/experiments/gs_outputs", proxy.gaussian_roi_id);
    }

    private void EnsureComponents()
    {
        if (assetRegistry == null)
        {
            assetRegistry = GetComponent<VeriRenderGSAssetRegistry>();
            if (assetRegistry == null) assetRegistry = gameObject.AddComponent<VeriRenderGSAssetRegistry>();
        }

        if (externalProcessRunner == null)
        {
            externalProcessRunner = GetComponent<VeriRenderGSExternalProcessRunner>();
            if (externalProcessRunner == null) externalProcessRunner = gameObject.AddComponent<VeriRenderGSExternalProcessRunner>();
        }
    }

    private string Escape(string value)
    {
        return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
