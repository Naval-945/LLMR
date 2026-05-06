using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderObjectState
{
    public string object_id;
    public bool active;
    public Vector3 position;
    public Quaternion rotation;
    public Vector3 scale;
    public List<VeriRenderRendererState> renderer_states = new List<VeriRenderRendererState>();
}

[Serializable]
public class VeriRenderRendererState
{
    public string path;
    public Color color = Color.white;
    public bool has_color;
}

[Serializable]
public class VeriRenderLightState
{
    public string path;
    public Color color = Color.white;
    public float intensity;
    public bool enabled;
}

[Serializable]
public class VeriRenderEnvironmentState
{
    public Color ambient_light = Color.white;
    public bool fog;
    public Color fog_color = Color.white;
    public float fog_density;
    public Color camera_background = Color.black;
    public bool has_camera;
    public List<VeriRenderLightState> light_states = new List<VeriRenderLightState>();
}

public class VeriRenderTransactionHistory : MonoBehaviour
{
    public int maxSnapshots = 20;
    private readonly List<List<VeriRenderObjectState>> snapshots = new List<List<VeriRenderObjectState>>();
    private readonly List<VeriRenderMemorySnapshot> memorySnapshots = new List<VeriRenderMemorySnapshot>();
    private readonly List<VeriRenderEnvironmentState> environmentSnapshots = new List<VeriRenderEnvironmentState>();
    private readonly Dictionary<string, VeriRenderObjectState> preservedObjectStates = new Dictionary<string, VeriRenderObjectState>(StringComparer.OrdinalIgnoreCase);

    public void Capture(VeriRenderSceneGraph sceneGraph, VeriRenderMemory memory)
    {
        if (sceneGraph == null)
        {
            return;
        }

        sceneGraph.Refresh();
        List<VeriRenderObjectState> snapshot = new List<VeriRenderObjectState>();
        foreach (VeriRenderSceneNode node in sceneGraph.nodes)
        {
            GameObject obj = sceneGraph.FindObject(node.object_id);
            if (obj == null || obj.GetComponent<VeriRenderObjectId>() == null)
            {
                continue;
            }

            snapshot.Add(CaptureObjectState(node.object_id, obj));
        }

        snapshots.Add(snapshot);
        memorySnapshots.Add(memory == null ? null : memory.Capture());
        environmentSnapshots.Add(CaptureEnvironmentState());

        while (snapshots.Count > maxSnapshots)
        {
            snapshots.RemoveAt(0);
            memorySnapshots.RemoveAt(0);
            environmentSnapshots.RemoveAt(0);
        }
    }

    public bool RestoreLast(VeriRenderSceneGraph sceneGraph, VeriRenderMemory memory)
    {
        if (snapshots.Count == 0)
        {
            return false;
        }

        int lastIndex = snapshots.Count - 1;
        bool restored = RestoreStates(sceneGraph, snapshots[lastIndex], "");
        if (memory != null && memorySnapshots[lastIndex] != null)
        {
            memory.Restore(memorySnapshots[lastIndex]);
        }

        RestoreEnvironmentState(environmentSnapshots[lastIndex]);
        snapshots.RemoveAt(lastIndex);
        memorySnapshots.RemoveAt(lastIndex);
        environmentSnapshots.RemoveAt(lastIndex);
        return restored;
    }

    public bool RestoreObject(string objectId, VeriRenderSceneGraph sceneGraph)
    {
        if (string.IsNullOrWhiteSpace(objectId))
        {
            return false;
        }

        VeriRenderObjectState preservedState;
        if (preservedObjectStates.TryGetValue(objectId, out preservedState))
        {
            return RestoreStates(sceneGraph, new List<VeriRenderObjectState> { preservedState }, objectId);
        }

        for (int i = snapshots.Count - 1; i >= 0; i--)
        {
            if (RestoreStates(sceneGraph, snapshots[i], objectId))
            {
                return true;
            }
        }

        return false;
    }

    public bool PreserveObject(string objectId, VeriRenderSceneGraph sceneGraph)
    {
        if (sceneGraph == null || string.IsNullOrWhiteSpace(objectId))
        {
            return false;
        }

        sceneGraph.Refresh();
        GameObject obj = sceneGraph.FindObject(objectId);
        if (obj == null || obj.GetComponent<VeriRenderObjectId>() == null)
        {
            return false;
        }

        preservedObjectStates[objectId] = CaptureObjectState(objectId, obj);
        return true;
    }

    private bool RestoreStates(VeriRenderSceneGraph sceneGraph, List<VeriRenderObjectState> states, string onlyObjectId)
    {
        bool anyRestored = false;
        foreach (VeriRenderObjectState state in states)
        {
            if (!string.IsNullOrWhiteSpace(onlyObjectId) && !string.Equals(state.object_id, onlyObjectId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            GameObject obj = sceneGraph.FindObject(state.object_id);
            if (obj == null)
            {
                continue;
            }

            obj.SetActive(state.active);
            obj.transform.position = state.position;
            obj.transform.rotation = state.rotation;
            obj.transform.localScale = state.scale;
            RestoreRendererStates(obj, state);

            anyRestored = true;
        }

        Physics.SyncTransforms();
        sceneGraph.Refresh();
        return anyRestored;
    }

    private List<VeriRenderRendererState> CaptureRendererStates(GameObject root)
    {
        List<VeriRenderRendererState> states = new List<VeriRenderRendererState>();
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            Material material = renderer.sharedMaterial;
            bool hasColor = material != null && (material.HasProperty("_Color") || material.HasProperty("_BaseColor"));
            states.Add(new VeriRenderRendererState
            {
                path = GetRelativePath(root.transform, renderer.transform),
                has_color = hasColor,
                color = hasColor ? ReadColor(material) : Color.clear
            });
        }

        return states;
    }

    private VeriRenderObjectState CaptureObjectState(string objectId, GameObject obj)
    {
        return new VeriRenderObjectState
        {
            object_id = objectId,
            active = obj.activeSelf,
            position = obj.transform.position,
            rotation = obj.transform.rotation,
            scale = obj.transform.localScale,
            renderer_states = CaptureRendererStates(obj)
        };
    }

    private void RestoreRendererStates(GameObject root, VeriRenderObjectState state)
    {
        if (state.renderer_states == null)
        {
            return;
        }

        foreach (VeriRenderRendererState rendererState in state.renderer_states)
        {
            Transform rendererTransform = FindRelativeTransform(root.transform, rendererState.path);
            if (rendererTransform == null)
            {
                continue;
            }

            Renderer renderer = rendererTransform.GetComponent<Renderer>();
            if (renderer == null || renderer.sharedMaterial == null || !rendererState.has_color)
            {
                continue;
            }

            renderer.material = new Material(renderer.sharedMaterial);
            WriteColor(renderer.material, rendererState.color);
        }
    }

    private string GetRelativePath(Transform root, Transform target)
    {
        if (root == target)
        {
            return "";
        }

        List<string> parts = new List<string>();
        Transform current = target;
        while (current != null && current != root)
        {
            parts.Insert(0, current.GetSiblingIndex().ToString());
            current = current.parent;
        }

        return string.Join("/", parts.ToArray());
    }

    private Transform FindRelativeTransform(Transform root, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return root;
        }

        string[] parts = path.Split('/');
        Transform current = root;
        foreach (string part in parts)
        {
            int index;
            if (!int.TryParse(part, out index) || index < 0 || index >= current.childCount)
            {
                return null;
            }

            current = current.GetChild(index);
        }

        return current;
    }

    private Color ReadColor(Material material)
    {
        if (material.HasProperty("_Color"))
        {
            return material.color;
        }

        return material.GetColor("_BaseColor");
    }

    private void WriteColor(Material material, Color color)
    {
        if (material.HasProperty("_Color"))
        {
            material.color = color;
        }

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }
    }

    private VeriRenderEnvironmentState CaptureEnvironmentState()
    {
        VeriRenderEnvironmentState state = new VeriRenderEnvironmentState
        {
            ambient_light = RenderSettings.ambientLight,
            fog = RenderSettings.fog,
            fog_color = RenderSettings.fogColor,
            fog_density = RenderSettings.fogDensity
        };

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            state.has_camera = true;
            state.camera_background = mainCamera.backgroundColor;
        }

        foreach (Light light in FindObjectsOfType<Light>())
        {
            state.light_states.Add(new VeriRenderLightState
            {
                path = GetScenePath(light.transform),
                color = light.color,
                intensity = light.intensity,
                enabled = light.enabled
            });
        }

        return state;
    }

    private void RestoreEnvironmentState(VeriRenderEnvironmentState state)
    {
        if (state == null)
        {
            return;
        }

        RenderSettings.ambientLight = state.ambient_light;
        RenderSettings.fog = state.fog;
        RenderSettings.fogColor = state.fog_color;
        RenderSettings.fogDensity = state.fog_density;

        Camera mainCamera = Camera.main;
        if (mainCamera != null && state.has_camera)
        {
            mainCamera.backgroundColor = state.camera_background;
        }

        if (state.light_states == null)
        {
            return;
        }

        foreach (VeriRenderLightState lightState in state.light_states)
        {
            Transform lightTransform = FindScenePath(lightState.path);
            if (lightTransform == null)
            {
                continue;
            }

            Light light = lightTransform.GetComponent<Light>();
            if (light == null)
            {
                continue;
            }

            light.color = lightState.color;
            light.intensity = lightState.intensity;
            light.enabled = lightState.enabled;
        }
    }

    private string GetScenePath(Transform target)
    {
        List<string> parts = new List<string>();
        Transform current = target;
        while (current != null)
        {
            parts.Insert(0, current.name);
            current = current.parent;
        }

        return string.Join("/", parts.ToArray());
    }

    private Transform FindScenePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string[] parts = path.Split('/');
        if (parts.Length == 0)
        {
            return null;
        }

        GameObject root = GameObject.Find(parts[0]);
        if (root == null)
        {
            return null;
        }

        Transform current = root.transform;
        for (int i = 1; i < parts.Length; i++)
        {
            current = current.Find(parts[i]);
            if (current == null)
            {
                return null;
            }
        }

        return current;
    }
}
