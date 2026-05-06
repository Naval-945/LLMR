using System;

[Serializable]
public class VeriRenderGSAsset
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
    public string training_status = "idle";
    public string edit_status = "idle";
    public string last_error = "";
    public float alignment_error;
    public float quality_score;
}
