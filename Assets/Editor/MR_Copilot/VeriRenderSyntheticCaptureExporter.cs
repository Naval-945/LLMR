using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VeriRenderSyntheticCaptureExporter
{
    private const string RoomDemoScenePath = "Assets/Scenes/Playground_verirender_gs_room_demo.unity";
    private const string OutputRoot = @"D:\Codex\.agent_cache\datasets\unity_synthetic_room";
    private const int DefaultImageWidth = 1024;
    private const int DefaultImageHeight = 768;
    private const int RoomViewCount = 96;
    private const int ObjectViewCount = 64;

    [MenuItem("Tools/VeriRender-GS/Synthetic Capture/Clean External Gaussian Binding")]
    public static void CleanExternalGaussianBinding()
    {
        Scene scene = OpenRoomDemoScene();
        RemoveLegacyExternalGaussianRendererObject();
        ResetTrainingBridgePaths();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("VeriRender-GS cleaned external Gaussian binding from room demo scene.");
    }

    [MenuItem("Tools/VeriRender-GS/Synthetic Capture/Capture Room Dataset")]
    public static void CaptureRoomDataset()
    {
        Scene scene = OpenRoomDemoScene();
        VeriRenderRoomDemoBuilder builder = EnsureRoomDemo();
        builder.BuildRoomDemo();

        string datasetPath = Path.Combine(OutputRoot, "room_demo");
        PrepareDirectory(datasetPath);

        Camera camera = CreateCaptureCamera();
        CaptureIndoorRoomDataset(camera, datasetPath, "room_demo");
        UnityEngine.Object.DestroyImmediate(camera.gameObject);

        ConfigureSyntheticDatasetPaths(datasetPath);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("VeriRender-GS synthetic room dataset captured: " + datasetPath);
    }

    [MenuItem("Tools/VeriRender-GS/Synthetic Capture/Capture Object Library Dataset")]
    public static void CaptureObjectLibraryDataset()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject libraryObject = new GameObject("SyntheticCaptureObjectLibrary");
        VeriRenderObjectLibrary library = libraryObject.AddComponent<VeriRenderObjectLibrary>();
        library.EnsureDefaultEntries();

        Camera camera = CreateCaptureCamera();
        EnsureCaptureLighting();
        string rootPath = Path.Combine(OutputRoot, "objects");
        PrepareDirectory(rootPath);

        foreach (VeriRenderObjectLibraryEntry entry in library.entries)
        {
            if (entry == null || !IsCapturableObject(entry))
            {
                continue;
            }

            string category = Sanitize(entry.category);
            string objectId = category + "_capture_01";
            GameObject target = library.CreateObject(entry.category, objectId, Vector3.zero, entry.default_material);
            CenterObjectAtOrigin(target);

            string datasetPath = Path.Combine(rootPath, category);
            PrepareDirectory(datasetPath);
            Bounds bounds = CalculateObjectBounds(target);
            CaptureOrbitDataset(camera, bounds, datasetPath, category, ObjectViewCount, 1.45f);
            WriteObjectMetadata(datasetPath, entry);

            UnityEngine.Object.DestroyImmediate(target);
            CleanupGeneratedRoots();
        }

        UnityEngine.Object.DestroyImmediate(camera.gameObject);
        UnityEngine.Object.DestroyImmediate(libraryObject);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("VeriRender-GS synthetic object library datasets captured: " + rootPath);
    }

    [MenuItem("Tools/VeriRender-GS/Synthetic Capture/Clean Then Capture All")]
    public static void CleanThenCaptureAll()
    {
        CleanExternalGaussianBinding();
        CaptureRoomDataset();
        CaptureObjectLibraryDataset();
    }

    private static Scene OpenRoomDemoScene()
    {
        return EditorSceneManager.OpenScene(RoomDemoScenePath, OpenSceneMode.Single);
    }

    private static VeriRenderRoomDemoBuilder EnsureRoomDemo()
    {
        GameObject manager = GameObject.Find("VeriRenderGS_Manager") ?? GameObject.Find("VeriRenderGS_Manager ");
        if (manager == null)
        {
            manager = new GameObject("VeriRenderGS_Manager");
        }

        VeriRenderRoomDemoBuilder builder = manager.GetComponent<VeriRenderRoomDemoBuilder>();
        if (builder == null)
        {
            builder = manager.AddComponent<VeriRenderRoomDemoBuilder>();
        }

        return builder;
    }

    private static void RemoveLegacyExternalGaussianRendererObject()
    {
        GameObject playroomRenderer = GameObject.Find("GS_Playroom_Renderer");
        if (playroomRenderer != null)
        {
            UnityEngine.Object.DestroyImmediate(playroomRenderer);
        }
    }

    private static void ResetTrainingBridgePaths()
    {
        VeriRenderGSTrainingBridge[] bridges = UnityEngine.Object.FindObjectsOfType<VeriRenderGSTrainingBridge>(true);
        foreach (VeriRenderGSTrainingBridge bridge in bridges)
        {
            bridge.trainer_mode = "simulated";
            bridge.dataset_path = "";
            bridge.input_ply_path = "";
            bridge.output_ply_path = "";
            bridge.metrics_json_path = "";
            bridge.gs_asset_path = "";
            bridge.training_status = "idle";
            bridge.last_error = "";
        }

        VeriRenderGSExternalProcessRunner[] runners = UnityEngine.Object.FindObjectsOfType<VeriRenderGSExternalProcessRunner>(true);
        foreach (VeriRenderGSExternalProcessRunner runner in runners)
        {
            runner.dataset_path = "";
            runner.input_ply_path = "";
            runner.output_path = "";
            runner.lastCommand = "";
            runner.lastExitCode = -1;
            runner.lastError = "";
        }
    }

    private static void ConfigureSyntheticDatasetPaths(string datasetPath)
    {
        VeriRenderGSTrainingBridge[] bridges = UnityEngine.Object.FindObjectsOfType<VeriRenderGSTrainingBridge>(true);
        foreach (VeriRenderGSTrainingBridge bridge in bridges)
        {
            bridge.trainer_mode = "simulated";
            bridge.dataset_path = datasetPath;
            bridge.input_ply_path = "";
            bridge.output_path = Path.Combine(OutputRoot, "trained_outputs");
            bridge.output_ply_path = "";
            bridge.metrics_json_path = "";
            bridge.gs_asset_path = "";
        }

        VeriRenderGSExternalProcessRunner[] runners = UnityEngine.Object.FindObjectsOfType<VeriRenderGSExternalProcessRunner>(true);
        foreach (VeriRenderGSExternalProcessRunner runner in runners)
        {
            runner.dataset_path = datasetPath;
            runner.input_ply_path = "";
            runner.output_path = Path.Combine(OutputRoot, "trained_outputs");
        }
    }

    private static Camera CreateCaptureCamera()
    {
        GameObject cameraObject = new GameObject("SyntheticCaptureCamera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 55.0f;
        camera.nearClipPlane = 0.03f;
        camera.farClipPlane = 100.0f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.78f, 0.8f, 0.82f, 1.0f);
        return camera;
    }

    private static void EnsureCaptureLighting()
    {
        GameObject lightObject = new GameObject("SyntheticCaptureLight");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.0f;
        lightObject.transform.eulerAngles = new Vector3(45, -35, 0);
    }

    private static void CaptureOrbitDataset(Camera camera, Bounds bounds, string datasetPath, string datasetName, int viewCount, float radiusMultiplier)
    {
        string imagesPath = Path.Combine(datasetPath, "images");
        Directory.CreateDirectory(imagesPath);

        float radius = Mathf.Max(bounds.extents.magnitude * radiusMultiplier, 1.0f);
        Vector3 center = bounds.center;
        float height = Mathf.Max(bounds.size.y * 0.45f, 0.35f);
        List<string> frames = new List<string>();

        RenderTexture renderTexture = new RenderTexture(DefaultImageWidth, DefaultImageHeight, 24, RenderTextureFormat.ARGB32);
        Texture2D texture = new Texture2D(DefaultImageWidth, DefaultImageHeight, TextureFormat.RGB24, false);

        try
        {
            for (int i = 0; i < viewCount; i++)
            {
                float t = viewCount <= 1 ? 0.0f : (float)i / viewCount;
                float angle = t * Mathf.PI * 2.0f;
                float elevation = Mathf.Lerp(-0.18f, 0.22f, (i % 4) / 3.0f);
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, height + elevation * radius, Mathf.Sin(angle) * radius);
                camera.transform.position = center + offset;
                camera.transform.LookAt(center);

                string fileName = "frame_" + i.ToString("D4", CultureInfo.InvariantCulture) + ".png";
                string imagePath = Path.Combine(imagesPath, fileName);
                RenderCamera(camera, renderTexture, texture, imagePath);
                frames.Add(BuildFrameJson("images/" + fileName, camera.transform.localToWorldMatrix));
            }
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = null;
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(texture);
        }

        WriteTransformsJson(datasetPath, datasetName, camera, frames);
    }

    private static void CaptureIndoorRoomDataset(Camera camera, string datasetPath, string datasetName)
    {
        string imagesPath = Path.Combine(datasetPath, "images");
        Directory.CreateDirectory(imagesPath);

        Vector3[] cameraPositions =
        {
            new Vector3(-2.8f, 1.35f, -2.2f),
            new Vector3(0.0f, 1.35f, -2.35f),
            new Vector3(2.8f, 1.35f, -2.2f),
            new Vector3(-3.0f, 1.45f, 0.0f),
            new Vector3(0.0f, 1.45f, 0.0f),
            new Vector3(3.0f, 1.45f, 0.0f),
            new Vector3(-2.8f, 1.35f, 2.15f),
            new Vector3(0.0f, 1.35f, 2.2f),
            new Vector3(2.8f, 1.35f, 2.15f),
            new Vector3(-1.6f, 1.05f, 0.5f),
            new Vector3(1.6f, 1.05f, -0.8f),
            new Vector3(0.0f, 1.8f, -0.2f)
        };

        Vector3[] focusTargets =
        {
            new Vector3(1.6f, 0.5f, -1.2f),   // sofa area
            new Vector3(-1.7f, 0.65f, 1.45f), // desk/chair area
            new Vector3(3.0f, 0.95f, -0.2f),  // bookshelf/lamp area
            new Vector3(0.0f, 0.8f, 0.0f),    // room center
            new Vector3(-2.2f, 1.45f, 2.8f),  // window wall
            new Vector3(1.6f, 0.4f, -0.35f)   // coffee table/rug area
        };

        List<string> frames = new List<string>();
        RenderTexture renderTexture = new RenderTexture(DefaultImageWidth, DefaultImageHeight, 24, RenderTextureFormat.ARGB32);
        Texture2D texture = new Texture2D(DefaultImageWidth, DefaultImageHeight, TextureFormat.RGB24, false);

        try
        {
            int frameIndex = 0;
            foreach (Vector3 position in cameraPositions)
            {
                foreach (Vector3 target in focusTargets)
                {
                    camera.transform.position = position;
                    camera.transform.LookAt(target);

                    string fileName = "frame_" + frameIndex.ToString("D4", CultureInfo.InvariantCulture) + ".png";
                    RenderCamera(camera, renderTexture, texture, Path.Combine(imagesPath, fileName));
                    frames.Add(BuildFrameJson("images/" + fileName, camera.transform.localToWorldMatrix));
                    frameIndex++;
                }
            }

            while (frameIndex < RoomViewCount)
            {
                float t = (float)frameIndex / RoomViewCount;
                float angle = t * Mathf.PI * 2.0f;
                Vector3 center = new Vector3(0.0f, 0.9f, 0.0f);
                Vector3 position = new Vector3(Mathf.Cos(angle) * 2.9f, 1.35f + 0.25f * Mathf.Sin(angle * 2.0f), Mathf.Sin(angle) * 2.1f);
                Vector3 target = center + new Vector3(0.45f * Mathf.Sin(angle * 1.7f), 0.0f, 0.35f * Mathf.Cos(angle * 1.3f));
                camera.transform.position = position;
                camera.transform.LookAt(target);

                string fileName = "frame_" + frameIndex.ToString("D4", CultureInfo.InvariantCulture) + ".png";
                RenderCamera(camera, renderTexture, texture, Path.Combine(imagesPath, fileName));
                frames.Add(BuildFrameJson("images/" + fileName, camera.transform.localToWorldMatrix));
                frameIndex++;
            }
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = null;
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(texture);
        }

        WriteTransformsJson(datasetPath, datasetName, camera, frames);
        WriteRoomCaptureMetadata(datasetPath, frames.Count);
    }

    private static void RenderCamera(Camera camera, RenderTexture renderTexture, Texture2D texture, string imagePath)
    {
        camera.targetTexture = renderTexture;
        RenderTexture.active = renderTexture;
        camera.Render();
        texture.ReadPixels(new Rect(0, 0, DefaultImageWidth, DefaultImageHeight), 0, 0);
        texture.Apply();
        File.WriteAllBytes(imagePath, texture.EncodeToPNG());
    }

    private static string BuildFrameJson(string relativeImagePath, Matrix4x4 unityCameraToWorld)
    {
        Matrix4x4 nerfCameraToWorld = unityCameraToWorld * Matrix4x4.Scale(new Vector3(1, 1, -1));
        StringBuilder builder = new StringBuilder();
        builder.Append("    {\n");
        builder.Append("      \"file_path\": \"").Append(Escape(relativeImagePath)).Append("\",\n");
        builder.Append("      \"transform_matrix\": ");
        AppendMatrix(builder, nerfCameraToWorld, 6);
        builder.Append("\n    }");
        return builder.ToString();
    }

    private static void WriteTransformsJson(string datasetPath, string datasetName, Camera camera, List<string> frames)
    {
        float cameraAngleX = 2.0f * Mathf.Atan(Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f) * camera.aspect);
        StringBuilder builder = new StringBuilder();
        builder.Append("{\n");
        builder.Append("  \"dataset_name\": \"").Append(Escape(datasetName)).Append("\",\n");
        builder.Append("  \"source\": \"Unity synthetic capture from VeriRender-GS room/object library\",\n");
        builder.Append("  \"coordinate_note\": \"Unity camera-to-world matrix with local Z flipped for NeRF-style training import.\",\n");
        builder.Append("  \"w\": ").Append(DefaultImageWidth).Append(",\n");
        builder.Append("  \"h\": ").Append(DefaultImageHeight).Append(",\n");
        builder.Append("  \"camera_angle_x\": ").Append(Float(cameraAngleX)).Append(",\n");
        builder.Append("  \"frames\": [\n");
        for (int i = 0; i < frames.Count; i++)
        {
            builder.Append(frames[i]);
            if (i < frames.Count - 1)
            {
                builder.Append(",");
            }

            builder.Append("\n");
        }

        builder.Append("  ]\n");
        builder.Append("}\n");
        File.WriteAllText(Path.Combine(datasetPath, "transforms.json"), builder.ToString(), Encoding.UTF8);
    }

    private static void WriteObjectMetadata(string datasetPath, VeriRenderObjectLibraryEntry entry)
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("{\n");
        builder.Append("  \"category\": \"").Append(Escape(entry.category)).Append("\",\n");
        builder.Append("  \"default_object_id_prefix\": \"").Append(Escape(entry.default_object_id_prefix)).Append("\",\n");
        builder.Append("  \"generation_mode\": \"").Append(Escape(entry.generation_mode)).Append("\",\n");
        builder.Append("  \"default_material\": \"").Append(Escape(entry.default_material)).Append("\",\n");
        builder.Append("  \"proxy_mesh_type\": \"").Append(Escape(entry.proxy_mesh_type)).Append("\",\n");
        builder.Append("  \"collider_type\": \"").Append(Escape(entry.collider_type)).Append("\",\n");
        builder.Append("  \"gs_role\": \"").Append(Escape(entry.gs_role)).Append("\"\n");
        builder.Append("}\n");
        File.WriteAllText(Path.Combine(datasetPath, "metadata.json"), builder.ToString(), Encoding.UTF8);
    }

    private static void WriteRoomCaptureMetadata(string datasetPath, int frameCount)
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("{\n");
        builder.Append("  \"capture_type\": \"indoor_room_path\",\n");
        builder.Append("  \"frame_count\": ").Append(frameCount).Append(",\n");
        builder.Append("  \"camera_height_m\": \"1.05-1.80\",\n");
        builder.Append("  \"strategy\": \"inside-room viewpoints looking at sofa, desk/chair, bookshelf/lamp, window wall, coffee table, and room center\",\n");
        builder.Append("  \"purpose\": \"3DGS room-level synthetic training set from the current VeriRender-GS Unity demo scene\"\n");
        builder.Append("}\n");
        File.WriteAllText(Path.Combine(datasetPath, "metadata.json"), builder.ToString(), Encoding.UTF8);
    }

    private static void AppendMatrix(StringBuilder builder, Matrix4x4 matrix, int indent)
    {
        string pad = new string(' ', indent);
        builder.Append("[\n");
        for (int row = 0; row < 4; row++)
        {
            builder.Append(pad).Append("[");
            for (int col = 0; col < 4; col++)
            {
                builder.Append(Float(matrix[row, col]));
                if (col < 3) builder.Append(", ");
            }

            builder.Append("]");
            if (row < 3) builder.Append(",");
            builder.Append("\n");
        }

        builder.Append(new string(' ', indent - 2)).Append("]");
    }

    private static Bounds CalculateSceneBounds()
    {
        Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        bool found = false;
        Bounds bounds = new Bounds(Vector3.zero, Vector3.one);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled || renderer.gameObject.name == "SyntheticCaptureCamera")
            {
                continue;
            }

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found ? bounds : new Bounds(Vector3.zero, Vector3.one);
    }

    private static Bounds CalculateObjectBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(target.transform.position, Vector3.one);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private static void CenterObjectAtOrigin(GameObject target)
    {
        Bounds bounds = CalculateObjectBounds(target);
        target.transform.position -= bounds.center;
    }

    private static void CleanupGeneratedRoots()
    {
        string[] names = { "RoomRoot", "Furniture_Editable", "Decor_Editable", "Lighting", "Room_Static" };
        foreach (string name in names)
        {
            GameObject obj = GameObject.Find(name);
            if (obj != null)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }

    private static bool IsCapturableObject(VeriRenderObjectLibraryEntry entry)
    {
        string role = (entry.gs_role ?? "").Trim().ToLowerInvariant();
        string category = (entry.category ?? "").Trim().ToLowerInvariant();
        return role == "editable_proxy" &&
               category != "room" &&
               category != "floor" &&
               category != "wall" &&
               category != "window" &&
               category != "door";
    }

    private static void PrepareDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }

        Directory.CreateDirectory(path);
    }

    private static string Sanitize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "unnamed";
        }

        StringBuilder builder = new StringBuilder();
        foreach (char c in value.Trim().ToLowerInvariant())
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
        }

        return builder.ToString();
    }

    private static string Float(float value)
    {
        return value.ToString("0.######", CultureInfo.InvariantCulture);
    }

    private static string Escape(string value)
    {
        return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
