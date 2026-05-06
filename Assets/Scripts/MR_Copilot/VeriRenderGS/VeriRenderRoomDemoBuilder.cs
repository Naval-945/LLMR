using UnityEngine;

public class VeriRenderRoomDemoBuilder : MonoBehaviour
{
    public bool buildOnStart = true;
    public KeyCode rebuildKey = KeyCode.F8;
    public bool rebuildOnKey = true;

    public VeriRenderObjectLibrary objectLibrary;
    public VeriRenderSceneGraph sceneGraph;
    public VeriRenderMemory memory;
    public VeriRenderProxyRegistry proxyRegistry;
    public VeriRenderROIGenerator roiGenerator;
    public VeriRenderProxyAlignmentChecker alignmentChecker;
    public VeriRenderRenderQualityChecker renderQualityChecker;
    public VeriRenderGSAdapter gsAdapter;

    private void Start()
    {
        EnsureComponents();
        if (buildOnStart)
        {
            BuildRoomDemo();
        }
    }

    private void Update()
    {
        if (rebuildOnKey && Input.GetKeyDown(rebuildKey))
        {
            BuildRoomDemo();
        }
    }

    [ContextMenu("Build VeriRender Room Demo")]
    public void BuildRoomDemo()
    {
        EnsureComponents();
        objectLibrary.EnsureDemoRoom();
        sceneGraph.Refresh();
        memory.SyncFromSceneGraph(sceneGraph);
        RegisterEditableProxies();
        sceneGraph.Refresh();
        memory.SyncFromSceneGraph(sceneGraph);
        UnityEngine.Debug.Log("VeriRender-GS room demo scene initialized.");
    }

    private void RegisterEditableProxies()
    {
        VeriRenderObjectId[] objectIds = FindObjectsOfType<VeriRenderObjectId>();
        foreach (VeriRenderObjectId objectId in objectIds)
        {
            if (objectId == null || string.IsNullOrWhiteSpace(objectId.object_id))
            {
                continue;
            }

            string category = InferCategory(objectId.object_id);
            if (IsStaticCategory(category))
            {
                continue;
            }

            VeriRenderProxyObject proxy = proxyRegistry.RegisterProxy(objectId.gameObject, objectId.object_id, category, sceneGraph);
            roiGenerator.GenerateOrUpdateROI(proxy);
            alignmentChecker.ComputeAlignmentError(proxy);
            renderQualityChecker.EvaluateProxyQuality(proxy);
            gsAdapter.CompleteSimulatedRefinement(proxy);
        }
    }

    private bool IsStaticCategory(string category)
    {
        string normalized = Normalize(category);
        return normalized == "floor" || normalized == "wall" || normalized == "window" || normalized == "door" || normalized == "room";
    }

    private string InferCategory(string objectId)
    {
        string normalized = Normalize(objectId);
        int underscore = normalized.LastIndexOf('_');
        if (underscore > 0)
        {
            return normalized.Substring(0, underscore);
        }

        return normalized;
    }

    private void EnsureComponents()
    {
        if (objectLibrary == null)
        {
            objectLibrary = GetComponent<VeriRenderObjectLibrary>();
            if (objectLibrary == null) objectLibrary = gameObject.AddComponent<VeriRenderObjectLibrary>();
        }

        if (sceneGraph == null)
        {
            sceneGraph = GetComponent<VeriRenderSceneGraph>();
            if (sceneGraph == null) sceneGraph = gameObject.AddComponent<VeriRenderSceneGraph>();
        }

        if (memory == null)
        {
            memory = GetComponent<VeriRenderMemory>();
            if (memory == null) memory = gameObject.AddComponent<VeriRenderMemory>();
        }

        if (proxyRegistry == null)
        {
            proxyRegistry = GetComponent<VeriRenderProxyRegistry>();
            if (proxyRegistry == null) proxyRegistry = gameObject.AddComponent<VeriRenderProxyRegistry>();
        }

        if (roiGenerator == null)
        {
            roiGenerator = GetComponent<VeriRenderROIGenerator>();
            if (roiGenerator == null) roiGenerator = gameObject.AddComponent<VeriRenderROIGenerator>();
        }

        if (alignmentChecker == null)
        {
            alignmentChecker = GetComponent<VeriRenderProxyAlignmentChecker>();
            if (alignmentChecker == null) alignmentChecker = gameObject.AddComponent<VeriRenderProxyAlignmentChecker>();
        }

        if (renderQualityChecker == null)
        {
            renderQualityChecker = GetComponent<VeriRenderRenderQualityChecker>();
            if (renderQualityChecker == null) renderQualityChecker = gameObject.AddComponent<VeriRenderRenderQualityChecker>();
        }

        if (gsAdapter == null)
        {
            gsAdapter = GetComponent<VeriRenderGSAdapter>();
            if (gsAdapter == null) gsAdapter = gameObject.AddComponent<VeriRenderGSAdapter>();
        }
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
    }
}
