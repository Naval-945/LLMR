using System.Collections.Generic;
using UnityEngine;

public class VeriRenderSnapshotManager : MonoBehaviour
{
    private readonly Dictionary<string, SnapshotState> snapshots = new Dictionary<string, SnapshotState>();
    private readonly HashSet<string> existingObjectIds = new HashSet<string>();

    public bool HasSnapshot
    {
        get { return snapshots.Count > 0; }
    }

    public void Capture(VeriRenderSceneGraph sceneGraph)
    {
        snapshots.Clear();
        existingObjectIds.Clear();

        GameObject[] allObjects = FindObjectsOfType<GameObject>();
        foreach (GameObject obj in allObjects)
        {
            if (!obj.scene.IsValid() || obj.hideFlags != HideFlags.None)
            {
                continue;
            }

            string objectId = sceneGraph.GetObjectId(obj);
            existingObjectIds.Add(objectId);
            snapshots[objectId] = SnapshotState.FromGameObject(obj);
        }
    }

    public bool Rollback(VeriRenderSceneGraph sceneGraph)
    {
        bool success = true;
        GameObject[] allObjects = FindObjectsOfType<GameObject>();

        foreach (GameObject obj in allObjects)
        {
            if (!obj.scene.IsValid() || obj.hideFlags != HideFlags.None)
            {
                continue;
            }

            string objectId = sceneGraph.GetObjectId(obj);
            if (!existingObjectIds.Contains(objectId) && obj.GetComponent<VeriRenderObjectId>() != null)
            {
                Destroy(obj);
                continue;
            }

            SnapshotState snapshot;
            if (snapshots.TryGetValue(objectId, out snapshot))
            {
                success = snapshot.Restore(obj) && success;
            }
        }

        sceneGraph.Refresh();
        return success;
    }

    public void Clear()
    {
        snapshots.Clear();
        existingObjectIds.Clear();
    }

    private class SnapshotState
    {
        public bool active;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
        public bool hasRenderer;
        public bool hasColor;
        public Color color;
        public bool hasCollider;
        public string colliderType;
        public Vector3 boxColliderCenter;
        public Vector3 boxColliderSize;

        public static SnapshotState FromGameObject(GameObject obj)
        {
            Renderer renderer = obj.GetComponent<Renderer>();
            Material material = renderer == null ? null : renderer.sharedMaterial;
            bool canReadColor = material != null && (material.HasProperty("_Color") || material.HasProperty("_BaseColor"));
            Collider collider = obj.GetComponent<Collider>();
            BoxCollider boxCollider = collider as BoxCollider;

            return new SnapshotState
            {
                active = obj.activeSelf,
                position = obj.transform.position,
                rotation = obj.transform.rotation,
                scale = obj.transform.localScale,
                hasRenderer = renderer != null,
                hasColor = canReadColor,
                color = canReadColor ? ReadColor(material) : Color.clear,
                hasCollider = collider != null,
                colliderType = collider == null ? "" : collider.GetType().Name,
                boxColliderCenter = boxCollider == null ? Vector3.zero : boxCollider.center,
                boxColliderSize = boxCollider == null ? Vector3.one : boxCollider.size
            };
        }

        public bool Restore(GameObject obj)
        {
            obj.SetActive(active);
            obj.transform.position = position;
            obj.transform.rotation = rotation;
            obj.transform.localScale = scale;
            RestoreCollider(obj);

            if (!hasRenderer || !hasColor)
            {
                return true;
            }

            Renderer renderer = obj.GetComponent<Renderer>();
            if (renderer == null)
            {
                return false;
            }

            renderer.material = new Material(renderer.material);
            Material material = renderer.material;
            if (material.HasProperty("_Color"))
            {
                material.color = color;
                return true;
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
                return true;
            }

            return false;
        }

        private void RestoreCollider(GameObject obj)
        {
            Collider collider = obj.GetComponent<Collider>();
            if (!hasCollider)
            {
                if (collider != null)
                {
                    UnityEngine.Object.Destroy(collider);
                }

                return;
            }

            if (collider == null)
            {
                collider = obj.AddComponent<BoxCollider>();
            }

            BoxCollider boxCollider = collider as BoxCollider;
            if (boxCollider != null && colliderType == "BoxCollider")
            {
                boxCollider.center = boxColliderCenter;
                boxCollider.size = boxColliderSize;
            }
        }

        private static Color ReadColor(Material material)
        {
            if (material.HasProperty("_Color"))
            {
                return material.color;
            }

            return material.GetColor("_BaseColor");
        }
    }
}
