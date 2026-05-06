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
    public bool use_gaussian_transform_override;
    public Vector3 gaussian_position_offset;
    public Vector3 gaussian_rotation_euler_offset;
    public Vector3 gaussian_scale_override;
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
            BackfillDefaultAlignmentEntries();
            return;
        }

        entries.Add(new VeriRenderGSCategoryAsset
        {
            category = "cup",
            source_dataset_path = @"D:\Codex\.agent_cache\datasets\3dgs_object_assets\ShapeSplats_ModelNet_Splats",
            input_ply_path = @"D:\Codex\.agent_cache\datasets\3dgs_object_assets\ShapeSplats_ModelNet_Splats\test\cup_0080\point_cloud.ply",
            gs_asset_path = @"D:\Codex\.agent_cache\datasets\3dgs_object_assets\ShapeSplats_ModelNet_Splats\test\cup_0080\point_cloud.ply",
            unity_gaussian_asset_path = "Assets/GaussianAssets/cup_0080_point_cloud.asset",
            use_gaussian_transform_override = true,
            gaussian_position_offset = new Vector3(0.0f, -0.1034191f, 0.0f),
            gaussian_rotation_euler_offset = new Vector3(-90.0f, 90.0f, 0.0f),
            gaussian_scale_override = new Vector3(0.3f, 0.3f, 0.14f),
            notes = "ShapeSplats ModelNet_Splats cup_0080 object-level 3DGS asset."
        });
    }

    private void BackfillDefaultAlignmentEntries()
    {
        foreach (VeriRenderGSCategoryAsset entry in entries)
        {
            if (entry == null || Normalize(entry.category) != "cup" || entry.use_gaussian_transform_override)
            {
                continue;
            }

            entry.use_gaussian_transform_override = true;
            entry.gaussian_position_offset = new Vector3(0.0f, -0.1034191f, 0.0f);
            entry.gaussian_rotation_euler_offset = new Vector3(-90.0f, 90.0f, 0.0f);
            entry.gaussian_scale_override = new Vector3(0.3f, 0.3f, 0.14f);
        }
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
    }
}
