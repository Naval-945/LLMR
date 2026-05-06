using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderGSAssetBinding
{
    public string object_id;
    public string proxy_object_id;
    public string gaussian_roi_id;
    public string gs_anchor_id;
    public string gs_asset_id;
    public string gs_asset_path;
    public string source_dataset_path;
    public string input_ply_path;
    public string output_ply_path;
    public string metrics_json_path;
    public string status = "idle";
    public string edit_status = "idle";
    public string last_error = "";
    public float alignment_error;
    public float quality_score;
}

public class VeriRenderGSAssetRegistry : MonoBehaviour
{
    public List<VeriRenderGSAssetBinding> bindings = new List<VeriRenderGSAssetBinding>();
    public List<VeriRenderGSAsset> assets = new List<VeriRenderGSAsset>();

    public VeriRenderGSAssetBinding FindOrCreate(string gaussianRoiId, string gsAnchorId)
    {
        foreach (VeriRenderGSAssetBinding binding in bindings)
        {
            if (string.Equals(binding.gaussian_roi_id, gaussianRoiId, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(gsAnchorId))
                {
                    binding.gs_anchor_id = gsAnchorId;
                }

                return binding;
            }
        }

        VeriRenderGSAssetBinding created = new VeriRenderGSAssetBinding
        {
            gaussian_roi_id = gaussianRoiId,
            gs_anchor_id = gsAnchorId,
            gs_asset_id = BuildGsAssetId(gaussianRoiId)
        };
        bindings.Add(created);
        return created;
    }

    public void BindOutput(string gaussianRoiId, string gsAnchorId, string inputPlyPath, string outputPlyPath, string metricsJsonPath, string status, string lastError)
    {
        VeriRenderGSAssetBinding binding = FindOrCreate(gaussianRoiId, gsAnchorId);
        binding.input_ply_path = inputPlyPath;
        binding.output_ply_path = outputPlyPath;
        binding.metrics_json_path = metricsJsonPath;
        binding.status = status;
        binding.last_error = lastError;

        VeriRenderGSAsset asset = FindOrCreateAsset(binding.object_id, binding.proxy_object_id, gaussianRoiId, gsAnchorId);
        asset.input_ply_path = inputPlyPath;
        asset.output_ply_path = outputPlyPath;
        asset.metrics_json_path = metricsJsonPath;
        asset.training_status = status;
        asset.last_error = lastError;
        asset.gs_asset_path = string.IsNullOrWhiteSpace(outputPlyPath) ? asset.gs_asset_path : outputPlyPath;
    }

    public VeriRenderGSAsset BindProxy(VeriRenderProxyObject proxy, string sourceDatasetPath, string inputPlyPath)
    {
        if (proxy == null)
        {
            return null;
        }

        VeriRenderGSAssetBinding binding = FindOrCreate(proxy.gaussian_roi_id, proxy.gs_anchor_id);
        binding.object_id = proxy.object_id;
        binding.proxy_object_id = proxy.object_id;
        binding.source_dataset_path = sourceDatasetPath;
        binding.input_ply_path = inputPlyPath;
        binding.alignment_error = proxy.alignment_error;
        binding.quality_score = proxy.quality_score;
        binding.gs_asset_id = BuildGsAssetId(proxy.gaussian_roi_id);
        if (string.IsNullOrWhiteSpace(binding.gs_asset_path))
        {
            binding.gs_asset_path = string.IsNullOrWhiteSpace(inputPlyPath) ? "" : inputPlyPath;
        }

        VeriRenderGSAsset asset = FindOrCreateAsset(proxy.object_id, proxy.object_id, proxy.gaussian_roi_id, proxy.gs_anchor_id);
        asset.gs_asset_id = binding.gs_asset_id;
        asset.gs_asset_path = binding.gs_asset_path;
        asset.source_dataset_path = sourceDatasetPath;
        asset.input_ply_path = inputPlyPath;
        asset.alignment_error = proxy.alignment_error;
        asset.quality_score = proxy.quality_score;
        asset.training_status = binding.status;
        asset.edit_status = binding.edit_status;
        return asset;
    }

    public VeriRenderGSAsset FindAssetByObjectId(string objectId)
    {
        foreach (VeriRenderGSAsset asset in assets)
        {
            if (string.Equals(asset.object_id, objectId, StringComparison.OrdinalIgnoreCase))
            {
                return asset;
            }
        }

        return null;
    }

    public VeriRenderGSAsset FindAssetByRoiId(string gaussianRoiId)
    {
        foreach (VeriRenderGSAsset asset in assets)
        {
            if (string.Equals(asset.gaussian_roi_id, gaussianRoiId, StringComparison.OrdinalIgnoreCase))
            {
                return asset;
            }
        }

        return null;
    }

    private VeriRenderGSAsset FindOrCreateAsset(string objectId, string proxyObjectId, string gaussianRoiId, string gsAnchorId)
    {
        VeriRenderGSAsset asset = FindAssetByRoiId(gaussianRoiId);
        if (asset == null)
        {
            asset = new VeriRenderGSAsset();
            assets.Add(asset);
        }

        asset.object_id = objectId;
        asset.proxy_object_id = proxyObjectId;
        asset.gaussian_roi_id = gaussianRoiId;
        asset.gs_anchor_id = gsAnchorId;
        if (string.IsNullOrWhiteSpace(asset.gs_asset_id))
        {
            asset.gs_asset_id = BuildGsAssetId(gaussianRoiId);
        }

        return asset;
    }

    private string BuildGsAssetId(string gaussianRoiId)
    {
        return string.IsNullOrWhiteSpace(gaussianRoiId) ? "gs_asset_unbound" : "gs_asset_" + gaussianRoiId;
    }
}
