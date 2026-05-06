using System;
using System.IO;
using System.Reflection;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEngine;

public static class VeriRenderImportGaussianAsset
{
    private const string CupSourcePly = @"D:\Codex\.agent_cache\datasets\3dgs_object_assets\ShapeSplats_ModelNet_Splats\test\cup_0080\point_cloud.ply";
    private const string CupProjectPly = "Assets/GaussianSources/cup_0080_point_cloud.ply";
    private const string OutputFolder = "Assets/GaussianAssets";
    private const string ExpectedCupAsset = "Assets/GaussianAssets/cup_0080_point_cloud.asset";

    [MenuItem("VeriRender-GS/Import Cup Gaussian Asset")]
    public static void ImportCupGaussianAsset()
    {
        string projectPlyPath = EnsureProjectPly(CupSourcePly, CupProjectPly);
        ImportGaussianAsset(projectPlyPath, OutputFolder, ExpectedCupAsset);
    }

    public static void ImportCupGaussianAssetBatch()
    {
        ImportCupGaussianAsset();
        GaussianSplatAsset asset = AssetDatabase.LoadAssetAtPath<GaussianSplatAsset>(ExpectedCupAsset);
        if (asset == null)
        {
            throw new Exception("GaussianSplatAsset import failed: " + ExpectedCupAsset);
        }

        Debug.Log("VeriRender-GS imported cup Gaussian asset: " + ExpectedCupAsset + ", splats=" + asset.splatCount);
    }

    private static void ImportGaussianAsset(string inputPlyPath, string outputFolder, string expectedAssetPath)
    {
        GaussianSplatAsset existing = AssetDatabase.LoadAssetAtPath<GaussianSplatAsset>(expectedAssetPath);
        if (existing != null)
        {
            Debug.Log("VeriRender-GS Gaussian asset already exists: " + expectedAssetPath);
            return;
        }

        if (!File.Exists(inputPlyPath))
        {
            throw new Exception("Input PLY not found: " + inputPlyPath);
        }

        Type creatorType = Type.GetType("GaussianSplatting.Editor.GaussianSplatAssetCreator, GaussianSplattingEditor");
        if (creatorType == null)
        {
            throw new Exception("GaussianSplatAssetCreator type not found.");
        }

        ScriptableObject creator = ScriptableObject.CreateInstance(creatorType);
        SetPrivateField(creatorType, creator, "m_InputFile", inputPlyPath);
        SetPrivateField(creatorType, creator, "m_OutputFolder", outputFolder);
        SetPrivateField(creatorType, creator, "m_ImportCameras", false);

        MethodInfo applyQuality = creatorType.GetMethod("ApplyQualityLevel", BindingFlags.Instance | BindingFlags.NonPublic);
        if (applyQuality != null)
        {
            applyQuality.Invoke(creator, null);
        }

        MethodInfo createAsset = creatorType.GetMethod("CreateAsset", BindingFlags.Instance | BindingFlags.NonPublic);
        if (createAsset == null)
        {
            throw new Exception("GaussianSplatAssetCreator.CreateAsset method not found.");
        }

        createAsset.Invoke(creator, null);
        UnityEngine.Object.DestroyImmediate(creator);
        AssetDatabase.Refresh();

        GaussianSplatAsset imported = AssetDatabase.LoadAssetAtPath<GaussianSplatAsset>(expectedAssetPath);
        if (imported == null)
        {
            throw new Exception("Expected imported asset not found: " + expectedAssetPath);
        }
    }

    private static string EnsureProjectPly(string sourcePlyPath, string projectPlyPath)
    {
        if (!File.Exists(sourcePlyPath))
        {
            throw new Exception("Source PLY not found: " + sourcePlyPath);
        }

        string absoluteProjectPlyPath = Path.GetFullPath(projectPlyPath);
        string directory = Path.GetDirectoryName(absoluteProjectPlyPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!File.Exists(absoluteProjectPlyPath) || new FileInfo(absoluteProjectPlyPath).Length != new FileInfo(sourcePlyPath).Length)
        {
            File.Copy(sourcePlyPath, absoluteProjectPlyPath, true);
            AssetDatabase.ImportAsset(projectPlyPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();
            Debug.Log("VeriRender-GS copied source PLY into project: " + projectPlyPath);
        }

        return projectPlyPath;
    }

    private static void SetPrivateField(Type type, object instance, string fieldName, object value)
    {
        FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
        {
            throw new Exception("Field not found: " + fieldName);
        }

        field.SetValue(instance, value);
    }
}
