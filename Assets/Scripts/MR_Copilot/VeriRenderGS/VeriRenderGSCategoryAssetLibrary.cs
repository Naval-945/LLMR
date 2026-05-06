using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderGSCategoryAsset
{
    public string category;
    public string source_dataset_path;
    public string input_ply_path;
    public string gs_asset_path;
    public string unity_gaussian_asset_path;
    public string notes;
}

public class VeriRenderGSCategoryAssetLibrary : MonoBehaviour
{
    public List<VeriRenderGSCategoryAsset> entries = new List<VeriRenderGSCategoryAsset>();

    public bool TryFind(string category, out VeriRenderGSCategoryAsset asset)
    {
        EnsureDefaultEntries();
        string normalized = Normalize(category);
        foreach (VeriRenderGSCategoryAsset entry in entries)
        {
            if (Normalize(entry.category) == normalized && !string.IsNullOrWhiteSpace(entry.input_ply_path))
            {
                asset = entry;
                return true;
            }
        }

        asset = null;
        return false;
    }

    public void EnsureDefaultEntries()
    {
        if (entries.Count > 0)
        {
            return;
        }

        entries.Add(new VeriRenderGSCategoryAsset
        {
            category = "cup",
            source_dataset_path = @"D:\Codex\.agent_cache\datasets\3dgs_object_assets\ShapeSplats_ModelNet_Splats",
            input_ply_path = @"D:\Codex\.agent_cache\datasets\3dgs_object_assets\ShapeSplats_ModelNet_Splats\test\cup_0080\point_cloud.ply",
            gs_asset_path = @"D:\Codex\.agent_cache\datasets\3dgs_object_assets\ShapeSplats_ModelNet_Splats\test\cup_0080\point_cloud.ply",
            unity_gaussian_asset_path = "Assets/GaussianAssets/cup_0080_point_cloud.asset",
            notes = "ShapeSplats ModelNet_Splats cup_0080 object-level 3DGS asset."
        });
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
    }
}
