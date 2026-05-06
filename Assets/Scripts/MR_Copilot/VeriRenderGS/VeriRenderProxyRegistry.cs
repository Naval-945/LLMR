using System.Collections.Generic;
using UnityEngine;

public class VeriRenderProxyRegistry : MonoBehaviour
{
    public List<VeriRenderProxyObject> proxies = new List<VeriRenderProxyObject>();

    public void Refresh()
    {
        proxies.Clear();
        VeriRenderProxyObject[] found = FindObjectsOfType<VeriRenderProxyObject>();
        foreach (VeriRenderProxyObject proxy in found)
        {
            if (proxy != null && proxy.gameObject.scene.IsValid())
            {
                proxies.Add(proxy);
            }
        }
    }

    public VeriRenderProxyObject RegisterProxy(GameObject obj, string objectId, string category, VeriRenderSceneGraph sceneGraph)
    {
        VeriRenderProxyObject proxy = obj.GetComponent<VeriRenderProxyObject>();
        if (proxy == null)
        {
            proxy = obj.AddComponent<VeriRenderProxyObject>();
        }

        proxy.object_id = objectId;
        proxy.semantic_category = category;
        proxy.RefreshFromGameObject(sceneGraph);
        Refresh();
        UnityEngine.Debug.Log("VeriRender-GS proxy registered: " + objectId);
        return proxy;
    }

    public VeriRenderProxyObject FindProxy(string objectId)
    {
        Refresh();
        foreach (VeriRenderProxyObject proxy in proxies)
        {
            if (proxy != null && string.Equals(proxy.object_id, objectId, System.StringComparison.OrdinalIgnoreCase))
            {
                return proxy;
            }
        }

        return null;
    }
}
