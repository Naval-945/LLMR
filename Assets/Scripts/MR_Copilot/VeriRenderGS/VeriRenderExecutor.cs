using System.Collections.Generic;
using UnityEngine;

public class VeriRenderExecutor : MonoBehaviour
{
    public float defaultMoveDistance = 1.0f;
    public VeriRenderMemory memory;
    public VeriRenderProxyRegistry proxyRegistry;
    public VeriRenderROIGenerator roiGenerator;
    public VeriRenderGSAdapter gsAdapter;
    public VeriRenderProxyAlignmentChecker alignmentChecker;
    public VeriRenderRenderQualityChecker renderQualityChecker;
    public VeriRenderObjectLibrary objectLibrary;
    public VeriRenderGSTrainingBridge gsTrainingBridge;
    public VeriRenderGSAssetRegistry gsAssetRegistry;
    public VeriRenderGSCategoryAssetLibrary gsCategoryAssetLibrary;
    public VeriRenderGaussianRendererBinder gaussianRendererBinder;
    public VeriRenderTransactionHistory transactionHistory;

    public void BindAvailableGaussianRenderers(VeriRenderSceneGraph sceneGraph)
    {
        EnsureComponents();
        if (sceneGraph == null || gaussianRendererBinder == null)
        {
            return;
        }

        sceneGraph.Refresh();
        proxyRegistry.Refresh();
        foreach (VeriRenderProxyObject proxy in proxyRegistry.proxies)
        {
            if (proxy == null)
            {
                continue;
            }

            proxy.RefreshFromGameObject(sceneGraph);
            roiGenerator.GenerateOrUpdateROI(proxy);
            BindDefaultCategoryGsAsset(proxy, proxy.semantic_category);
            gaussianRendererBinder.BindRenderer(proxy, proxy.semantic_category);
        }
    }

    public VeriRenderExecutionResult Execute(VeriRenderTransaction transaction, VeriRenderSceneGraph sceneGraph)
    {
        EnsureComponents();

        if (transaction == null || transaction.operations == null)
        {
            return VeriRenderExecutionResult.Fail("Execution", "missing_transaction", "No transaction to execute.");
        }

        VeriRenderExecutionResult lastResult = VeriRenderExecutionResult.Ok("No operation executed.", "");

        foreach (VeriRenderOperation operation in transaction.operations)
        {
            lastResult = ExecuteOperation(operation, sceneGraph, transaction.raw_text, transaction);
            if (!lastResult.success)
            {
                return lastResult;
            }

            if (!string.IsNullOrWhiteSpace(lastResult.affectedObject))
            {
                memory.CommitLastValidState(lastResult.affectedObject, sceneGraph, transaction.transaction_id);
            }
        }

        sceneGraph.Refresh();
        lastResult.consistencyChecked = true;
        return lastResult;
    }

    public VeriRenderExecutionResult ExecuteSingleOperation(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, string rawText)
    {
        EnsureComponents();
        return ExecuteOperation(operation, sceneGraph, rawText, null);
    }

    private VeriRenderExecutionResult ExecuteOperation(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, string rawText, VeriRenderTransaction transaction)
    {
        switch (operation.op)
        {
            case "add_object":
                return AddObject(operation, sceneGraph, rawText);
            case "move_object":
                return MoveObject(operation, sceneGraph, rawText);
            case "remove_object":
                return RemoveObject(operation, sceneGraph, rawText);
            case "place_relative":
                return PlaceRelative(operation, sceneGraph, rawText);
            case "group_objects":
                return GroupObjects(operation, sceneGraph, transaction);
            case "modify_material":
                return ModifyMaterial(operation, sceneGraph, rawText);
            case "modify_light":
                return ModifyLight(operation, sceneGraph);
            case "apply_style":
                return ApplyStyle(operation, sceneGraph);
            case "set_postprocess":
                return SetPostprocess(operation);
            case "set_lod":
                return SetLod(operation, sceneGraph);
            case "edit_gaussian_color":
                return EditGaussianColor(operation, sceneGraph);
            case "add_gaussian_proxy":
                return AddGaussianProxy(operation, sceneGraph);
            case "remove_gaussian_roi":
                return RemoveGaussianRoi(operation, sceneGraph);
            case "repair_gaussian_roi":
                return RepairGaussianRoi(operation, sceneGraph);
            case "set_gaussian_interaction":
                return SetGaussianInteraction(operation, sceneGraph);
            case "undo":
                return Undo(sceneGraph);
            case "rollback_object":
                return RollbackObject(operation, sceneGraph);
            case "preserve_state":
                return PreserveState(operation, sceneGraph);
            default:
                return VeriRenderExecutionResult.Fail("Execution", "unsupported_operation", "Unsupported operation: " + operation.op);
        }
    }

    private VeriRenderExecutionResult AddObject(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, string rawText)
    {
        sceneGraph.Refresh();
        string category = Normalize(operation.category);
        string preferredObjectId = string.IsNullOrWhiteSpace(operation.object_id) ? category + "_01" : operation.object_id;
        string objectId = MakeUniqueObjectId(preferredObjectId, category, sceneGraph);
        if (objectId != preferredObjectId)
        {
            UnityEngine.Debug.Log("VeriRender-GS remapped duplicate object_id: " + preferredObjectId + " -> " + objectId);
        }

        Vector3 position = operation.transform == null ? Vector3.zero : operation.transform.ToVector3();
        string materialStyle = FirstNonEmpty(GetOperationColor(operation), operation.rendering == null ? "" : operation.rendering.style);
        GameObject created = objectLibrary.CreateObject(category, objectId, position, materialStyle);
        if (created == null)
        {
            return VeriRenderExecutionResult.Fail("Execution", "unsupported_category", "Object library cannot create category: " + category);
        }

        memory.RegisterObject(objectId, created.name, category, materialStyle, rawText);
        RegisterProxy(created, objectId, category, materialStyle, sceneGraph);
        sceneGraph.Refresh();

        string relation = FirstNonEmpty(operation.spatial_relation, operation.direction);
        if (!string.IsNullOrWhiteSpace(operation.anchor) && !string.IsNullOrWhiteSpace(relation))
        {
            GameObject anchor = sceneGraph.FindObject(operation.anchor);
            if (anchor == null)
            {
                return VeriRenderExecutionResult.Fail("Execution", "anchor_not_found", "Anchor object not found: " + operation.anchor);
            }

            ApplyRelativePlacement(created, anchor, relation);
            Physics.SyncTransforms();
            sceneGraph.Refresh();
            SyncProxyTransform(objectId, sceneGraph);
            UnityEngine.Debug.Log("VeriRender-GS placed created object relative to anchor: " + objectId + " " + relation + " " + sceneGraph.GetObjectId(anchor));
        }

        memory.CommitLastValidState(objectId, sceneGraph, "");
        VeriRenderExecutionResult result = VeriRenderExecutionResult.Ok(string.IsNullOrWhiteSpace(operation.anchor) ? "Object created." : "Object created and placed relative to anchor.", objectId);
        result.consistencyChecked = true;
        return result;
    }

    private VeriRenderExecutionResult MoveObject(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, string rawText)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        Vector3 delta = operation.transform != null ? operation.transform.ToVector3() : Vector3.zero;
        if (delta == Vector3.zero)
        {
            delta = DirectionToVector(operation.direction) * defaultMoveDistance;
        }

        obj.transform.position += delta;
        Physics.SyncTransforms();
        sceneGraph.Refresh();
        string objectId = sceneGraph.GetObjectId(obj);
        memory.MarkSelected(objectId, rawText);
        SyncProxyTransform(objectId, sceneGraph);
        memory.CommitLastValidState(objectId, sceneGraph, "");
        VeriRenderExecutionResult result = VeriRenderExecutionResult.Ok("Object moved.", objectId);
        result.consistencyChecked = true;
        return result;
    }

    private VeriRenderExecutionResult RemoveObject(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, string rawText)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string objectId = sceneGraph.GetObjectId(obj);
        memory.MarkSelected(objectId, rawText);
        Destroy(obj);
        Physics.SyncTransforms();
        sceneGraph.Refresh();
        VeriRenderExecutionResult result = VeriRenderExecutionResult.Ok("Object removed.", objectId);
        result.consistencyChecked = true;
        return result;
    }

    private VeriRenderExecutionResult PlaceRelative(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, string rawText)
    {
        GameObject target = FindTargetObject(operation, sceneGraph);
        if (target == null)
        {
            return TargetNotFound(operation);
        }

        GameObject anchor = sceneGraph.FindObject(operation.anchor);
        if (anchor == null)
        {
            return VeriRenderExecutionResult.Fail("Execution", "anchor_not_found", "Anchor object not found: " + operation.anchor);
        }

        string relation = FirstNonEmpty(operation.spatial_relation, operation.direction);
        ApplyRelativePlacement(target, anchor, relation);
        Physics.SyncTransforms();
        sceneGraph.Refresh();
        string objectId = sceneGraph.GetObjectId(target);
        memory.MarkSelected(objectId, rawText);
        SyncProxyTransform(objectId, sceneGraph);
        VeriRenderExecutionResult result = VeriRenderExecutionResult.Ok("Object placed relative to anchor.", objectId);
        result.consistencyChecked = true;
        return result;
    }

    private void ApplyRelativePlacement(GameObject target, GameObject anchor, string relation)
    {
        Bounds anchorBounds = CalculateBounds(anchor);
        Bounds targetBounds = CalculateBounds(target);
        Vector3 newPosition = target.transform.position;
        switch (Normalize(relation))
        {
            case "near":
            case "next_to":
            case "beside":
            case "right":
                newPosition = new Vector3(anchorBounds.max.x + targetBounds.extents.x + 0.1f, target.transform.position.y, anchor.transform.position.z);
                break;
            case "left":
                newPosition = new Vector3(anchorBounds.min.x - targetBounds.extents.x - 0.1f, target.transform.position.y, anchor.transform.position.z);
                break;
            case "on":
            case "above":
                newPosition = new Vector3(anchor.transform.position.x, anchorBounds.max.y + targetBounds.extents.y + 0.02f, anchor.transform.position.z);
                break;
            case "under":
            case "below":
                newPosition = new Vector3(anchor.transform.position.x, anchorBounds.min.y - targetBounds.extents.y - 0.02f, anchor.transform.position.z);
                break;
            case "front":
            case "in_front_of":
                newPosition = new Vector3(anchor.transform.position.x, target.transform.position.y, anchorBounds.min.z - targetBounds.extents.z - 0.1f);
                break;
            case "behind":
            case "back":
                newPosition = new Vector3(anchor.transform.position.x, target.transform.position.y, anchorBounds.max.z + targetBounds.extents.z + 0.1f);
                break;
            default:
                newPosition = anchor.transform.position + Vector3.right * (targetBounds.extents.x + anchorBounds.extents.x + 0.2f);
                break;
        }

        target.transform.position = newPosition;
        SnapToGroundUnlessStacked(target, relation);
    }

    private void SnapToGroundUnlessStacked(GameObject target, string relation)
    {
        string normalizedRelation = Normalize(relation);
        if (target == null || normalizedRelation == "on" || normalizedRelation == "above" || normalizedRelation == "under" || normalizedRelation == "below")
        {
            return;
        }

        Bounds bounds = CalculateBounds(target);
        target.transform.position += Vector3.up * (0.0f - bounds.min.y);
    }

    private VeriRenderExecutionResult GroupObjects(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, VeriRenderTransaction transaction)
    {
        List<GameObject> members = new List<GameObject>();
        AddMember(members, sceneGraph.FindObject(operation.target));
        AddMember(members, sceneGraph.FindObject(operation.anchor));

        if (transaction != null && transaction.target_objects != null)
        {
            foreach (string targetId in transaction.target_objects)
            {
                AddMember(members, sceneGraph.FindObject(targetId));
            }
        }

        if (members.Count < 2)
        {
            return VeriRenderExecutionResult.Fail("Execution", "insufficient_group_members", "group_objects requires at least two resolved objects.");
        }

        string groupId = MakeUniqueObjectId(string.IsNullOrWhiteSpace(operation.object_id) ? "group_01" : operation.object_id, "group", sceneGraph);
        GameObject group = new GameObject(groupId);
        sceneGraph.EnsureObjectId(group, groupId);

        Vector3 center = Vector3.zero;
        foreach (GameObject member in members)
        {
            center += member.transform.position;
        }
        group.transform.position = center / members.Count;

        foreach (GameObject member in members)
        {
            member.transform.SetParent(group.transform, true);
        }

        sceneGraph.Refresh();
        memory.RegisterObject(groupId, group.name, "group", "default", "group_objects");
        VeriRenderExecutionResult result = VeriRenderExecutionResult.Ok("Objects grouped.", groupId);
        result.consistencyChecked = true;
        return result;
    }

    private VeriRenderExecutionResult ModifyMaterial(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph, string rawText)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string color = GetOperationColor(operation);
        if (string.IsNullOrWhiteSpace(color))
        {
            color = FirstNonEmpty(operation.rendering == null ? "" : operation.rendering.material, operation.rendering == null ? "" : operation.rendering.style);
        }

        if (string.IsNullOrWhiteSpace(color))
        {
            return VeriRenderExecutionResult.Fail("Execution", "missing_color", "modify_material requires color or material style.");
        }

        ApplyColor(obj, color);
        Physics.SyncTransforms();
        sceneGraph.Refresh();
        string objectId = sceneGraph.GetObjectId(obj);
        memory.UpdateColor(objectId, color, rawText);
        SyncProxyMaterial(objectId, color, sceneGraph);
        memory.CommitLastValidState(objectId, sceneGraph, "");
        VeriRenderExecutionResult result = VeriRenderExecutionResult.Ok("Material modified.", objectId);
        result.consistencyChecked = true;
        return result;
    }

    private VeriRenderExecutionResult ModifyLight(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        string color = GetOperationColor(operation);
        if (string.IsNullOrWhiteSpace(color))
        {
            color = operation.rendering == null ? "" : operation.rendering.style;
        }

        Light[] lights = FindLights(operation, sceneGraph);
        if (lights.Length == 0)
        {
            return VeriRenderExecutionResult.Fail("Execution", "target_light_not_found", "No matching light found for modify_light.");
        }

        foreach (Light light in lights)
        {
            ApplyLightStyle(light, color);
        }

        string affectedObject = lights.Length == 1 ? lights[0].gameObject.name : "lights";
        return VeriRenderExecutionResult.Ok("Light modified.", affectedObject);
    }

    private VeriRenderExecutionResult ApplyStyle(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        string style = FirstNonEmpty(operation.rendering == null ? "" : operation.rendering.style, FirstNonEmpty(operation.color, operation.category));
        ApplySceneStyle(style);
        int surfaceCount = ApplyRoomSurfaceStyle(style);

        Light[] lights = FindObjectsOfType<Light>();
        foreach (Light light in lights)
        {
            ApplyLightStyle(light, style);
        }

        DynamicGI.UpdateEnvironment();
        UnityEngine.Debug.Log("VeriRender-GS applied scene style: " + style + ", room_surfaces=" + surfaceCount + ", lights=" + lights.Length);
        sceneGraph.Refresh();
        if (surfaceCount == 0 && lights.Length == 0)
        {
            return VeriRenderExecutionResult.Fail("Execution", "style_target_not_found", "No room surfaces or lights were found for scene style.");
        }

        return VeriRenderExecutionResult.Ok("Scene style applied.", "scene");
    }

    private VeriRenderExecutionResult SetPostprocess(VeriRenderOperation operation)
    {
        string style = FirstNonEmpty(operation.rendering == null ? "" : operation.rendering.style, operation.color);
        ApplySceneStyle(style);
        int surfaceCount = ApplyRoomSurfaceStyle(style);

        Light[] lights = FindObjectsOfType<Light>();
        foreach (Light light in lights)
        {
            ApplyLightStyle(light, style);
        }

        DynamicGI.UpdateEnvironment();
        UnityEngine.Debug.Log("VeriRender-GS applied postprocess/style: " + style + ", room_surfaces=" + surfaceCount + ", lights=" + lights.Length);
        if (surfaceCount == 0 && lights.Length == 0)
        {
            return VeriRenderExecutionResult.Fail("Execution", "style_target_not_found", "No room surfaces or lights were found for postprocess/style update.");
        }

        return VeriRenderExecutionResult.Ok("Postprocess and scene style updated.", "scene");
    }

    private void ApplySceneStyle(string style)
    {
        string normalized = Normalize(style);
        Color styleColor = ParseColorOrStyle(style);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = styleColor;

        bool atmosphericStyle = normalized.Contains("dusk") ||
                                normalized.Contains("sunset") ||
                                normalized.Contains("night") ||
                                normalized.Contains("warm") ||
                                normalized.Contains("scifi") ||
                                normalized.Contains("sci_fi");
        RenderSettings.fog = atmosphericStyle;
        RenderSettings.fogColor = Color.Lerp(styleColor, Color.black, normalized.Contains("night") ? 0.45f : 0.2f);
        RenderSettings.fogDensity = normalized.Contains("night") ? 0.035f : 0.018f;

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = Color.Lerp(styleColor, Color.black, normalized.Contains("night") ? 0.55f : 0.3f);
        }
    }

    private int ApplyRoomSurfaceStyle(string style)
    {
        Color styleColor = ParseColorOrStyle(style);
        int changed = 0;
        foreach (Renderer renderer in FindObjectsOfType<Renderer>())
        {
            if (renderer == null || !IsRoomSurface(renderer.gameObject))
            {
                continue;
            }

            if (renderer.sharedMaterial == null)
            {
                renderer.material = new Material(Shader.Find("Standard"));
            }
            else
            {
                renderer.material = new Material(renderer.sharedMaterial);
            }

            if (renderer.material.HasProperty("_Color"))
            {
                renderer.material.color = styleColor;
                changed++;
            }
            else if (renderer.material.HasProperty("_BaseColor"))
            {
                renderer.material.SetColor("_BaseColor", styleColor);
                changed++;
            }
        }

        return changed;
    }

    private bool IsRoomSurface(GameObject obj)
    {
        if (obj == null)
        {
            return false;
        }

        string name = Normalize(obj.name);
        if (name.Contains("wall") || name.Contains("floor") || name.Contains("ceiling") || name.Contains("window") || name.Contains("door"))
        {
            return true;
        }

        Transform current = obj.transform.parent;
        while (current != null)
        {
            string parentName = Normalize(current.name);
            if (parentName.Contains("room_static"))
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private VeriRenderExecutionResult SetLod(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string lod = FirstNonEmpty(operation.rendering == null ? "" : operation.rendering.style, operation.category);
        bool low = Normalize(lod).Contains("low");
        foreach (Renderer renderer in obj.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = low
                ? UnityEngine.Rendering.ShadowCastingMode.Off
                : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        string objectId = sceneGraph.GetObjectId(obj);
        VeriRenderProxyObject proxy = EnsureProxy(obj, objectId, operation.category, sceneGraph);
        proxy.local_visual_update_state = low ? "lod_low" : "lod_high";
        renderQualityChecker.EvaluateProxyQuality(proxy);
        return VeriRenderExecutionResult.Ok("LOD proxy updated.", objectId);
    }

    private VeriRenderExecutionResult EditGaussianColor(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string color = GetOperationColor(operation);
        if (string.IsNullOrWhiteSpace(color))
        {
            return VeriRenderExecutionResult.Fail("Execution", "missing_color", "edit_gaussian_color requires color.");
        }

        string objectId = sceneGraph.GetObjectId(obj);
        VeriRenderProxyObject proxy = EnsureProxy(obj, objectId, operation.category, sceneGraph);
        gsAdapter.ApplyLocalMaterialEdit(proxy, color);
        ApplyColor(obj, color);
        if (gaussianRendererBinder != null)
        {
            gaussianRendererBinder.ApplyVisualEdit(proxy, proxy.semantic_category, color);
        }
        RequestTraining(proxy, "edit_gaussian_color");
        return VeriRenderExecutionResult.Ok("Gaussian ROI color edit simulated.", objectId);
    }

    private VeriRenderExecutionResult AddGaussianProxy(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string objectId = sceneGraph.GetObjectId(obj);
        VeriRenderProxyObject proxy = EnsureProxy(obj, objectId, operation.category, sceneGraph);
        proxy.preview_state = "gaussian_proxy_added";
        if (gaussianRendererBinder != null)
        {
            gaussianRendererBinder.BindRenderer(proxy, proxy.semantic_category);
        }
        RequestTraining(proxy, "add_gaussian_proxy");
        return VeriRenderExecutionResult.Ok("Gaussian proxy added.", objectId);
    }

    private VeriRenderExecutionResult RemoveGaussianRoi(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string objectId = sceneGraph.GetObjectId(obj);
        VeriRenderProxyObject proxy = EnsureProxy(obj, objectId, operation.category, sceneGraph);
        proxy.gaussian_opacity = 0.0f;
        proxy.preview_state = "roi_removed";
        RequestTraining(proxy, "remove_gaussian_roi");
        return VeriRenderExecutionResult.Ok("Gaussian ROI removed in proxy layer.", objectId);
    }

    private VeriRenderExecutionResult RepairGaussianRoi(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string objectId = sceneGraph.GetObjectId(obj);
        VeriRenderProxyObject proxy = EnsureProxy(obj, objectId, operation.category, sceneGraph);
        proxy.preview_state = "roi_repair_requested";
        if (gaussianRendererBinder != null)
        {
            gaussianRendererBinder.BindRenderer(proxy, proxy.semantic_category);
        }
        RequestTraining(proxy, "repair_gaussian_roi");
        return VeriRenderExecutionResult.Ok("Gaussian ROI repair requested.", objectId);
    }

    private VeriRenderExecutionResult SetGaussianInteraction(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string objectId = sceneGraph.GetObjectId(obj);
        VeriRenderProxyObject proxy = EnsureProxy(obj, objectId, operation.category, sceneGraph);
        if (obj.GetComponent<Collider>() == null)
        {
            obj.AddComponent<BoxCollider>();
        }

        proxy.preview_state = "interactive_proxy_enabled";
        proxy.consistency_state = "interaction_ready";
        return VeriRenderExecutionResult.Ok("Gaussian interaction proxy enabled.", objectId);
    }

    private VeriRenderExecutionResult Undo(VeriRenderSceneGraph sceneGraph)
    {
        if (transactionHistory == null || !transactionHistory.RestoreLast(sceneGraph, memory))
        {
            return VeriRenderExecutionResult.Fail("Execution", "history_not_available", "No transaction history snapshot is available for undo.");
        }

        return VeriRenderExecutionResult.Ok("Last transaction undone.", "scene");
    }

    private VeriRenderExecutionResult RollbackObject(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string objectId = sceneGraph.GetObjectId(obj);
        bool restored = transactionHistory != null && transactionHistory.RestoreObject(objectId, sceneGraph);
        if (!restored)
        {
            return VeriRenderExecutionResult.Fail("Execution", "last_valid_state_not_found", "No last valid state for object: " + objectId);
        }

        SyncProxyTransform(objectId, sceneGraph);
        return VeriRenderExecutionResult.Ok("Object rolled back to last valid state.", objectId);
    }

    private VeriRenderExecutionResult PreserveState(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj == null)
        {
            return TargetNotFound(operation);
        }

        string objectId = sceneGraph.GetObjectId(obj);
        bool preserved = transactionHistory != null && transactionHistory.PreserveObject(objectId, sceneGraph);
        memory.CommitLastValidState(objectId, sceneGraph, "preserve_state");
        if (!preserved)
        {
            return VeriRenderExecutionResult.Fail("Execution", "preserve_snapshot_failed", "Could not preserve object snapshot: " + objectId);
        }

        UnityEngine.Debug.Log("VeriRender-GS preserved object snapshot: " + objectId);
        return VeriRenderExecutionResult.Ok("Object state preserved.", objectId);
    }

    private void EnsureComponents()
    {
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

        if (gsAdapter == null)
        {
            gsAdapter = GetComponent<VeriRenderGSAdapter>();
            if (gsAdapter == null) gsAdapter = gameObject.AddComponent<VeriRenderGSAdapter>();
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

        if (objectLibrary == null)
        {
            objectLibrary = GetComponent<VeriRenderObjectLibrary>();
            if (objectLibrary == null) objectLibrary = gameObject.AddComponent<VeriRenderObjectLibrary>();
        }

        if (gsTrainingBridge == null)
        {
            gsTrainingBridge = GetComponent<VeriRenderGSTrainingBridge>();
            if (gsTrainingBridge == null) gsTrainingBridge = gameObject.AddComponent<VeriRenderGSTrainingBridge>();
        }

        if (gsAssetRegistry == null)
        {
            gsAssetRegistry = GetComponent<VeriRenderGSAssetRegistry>();
            if (gsAssetRegistry == null) gsAssetRegistry = gameObject.AddComponent<VeriRenderGSAssetRegistry>();
        }

        if (gsCategoryAssetLibrary == null)
        {
            gsCategoryAssetLibrary = GetComponent<VeriRenderGSCategoryAssetLibrary>();
            if (gsCategoryAssetLibrary == null) gsCategoryAssetLibrary = gameObject.AddComponent<VeriRenderGSCategoryAssetLibrary>();
        }

        if (transactionHistory == null)
        {
            transactionHistory = GetComponent<VeriRenderTransactionHistory>();
            if (transactionHistory == null) transactionHistory = gameObject.AddComponent<VeriRenderTransactionHistory>();
        }

        if (gaussianRendererBinder == null)
        {
            gaussianRendererBinder = GetComponent<VeriRenderGaussianRendererBinder>();
            if (gaussianRendererBinder == null) gaussianRendererBinder = gameObject.AddComponent<VeriRenderGaussianRendererBinder>();
        }
    }

    private GameObject FindTargetObject(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        string target = FirstNonEmpty(operation.target, operation.object_id);
        return sceneGraph.FindObject(target);
    }

    private VeriRenderExecutionResult TargetNotFound(VeriRenderOperation operation)
    {
        string target = FirstNonEmpty(operation.target, operation.object_id);
        return VeriRenderExecutionResult.Fail("Execution", "target_not_found", "Target object not found: " + target);
    }

    private void RegisterProxy(GameObject obj, string objectId, string category, string materialStyle, VeriRenderSceneGraph sceneGraph)
    {
        VeriRenderProxyObject proxy = EnsureProxy(obj, objectId, category, sceneGraph);
        proxy.material_style = string.IsNullOrWhiteSpace(materialStyle) ? "default" : materialStyle;
        gsAdapter.CompleteSimulatedRefinement(proxy);
    }

    private void BindDefaultCategoryGsAsset(VeriRenderProxyObject proxy, string category)
    {
        if (proxy == null || gsCategoryAssetLibrary == null || gsAssetRegistry == null)
        {
            return;
        }

        VeriRenderGSCategoryAsset categoryAsset;
        if (!gsCategoryAssetLibrary.TryFind(category, out categoryAsset))
        {
            return;
        }

        VeriRenderGSAsset existingAsset = gsAssetRegistry.FindAssetByObjectId(proxy.object_id);
        if (existingAsset != null && string.Equals(existingAsset.input_ply_path, categoryAsset.input_ply_path, System.StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        gsAssetRegistry.BindProxy(proxy, categoryAsset.source_dataset_path, categoryAsset.input_ply_path);
        gsAssetRegistry.BindOutput(proxy.gaussian_roi_id, proxy.gs_anchor_id, categoryAsset.input_ply_path, categoryAsset.gs_asset_path, "", "bound", "");

        if (gsTrainingBridge != null)
        {
            gsTrainingBridge.dataset_path = categoryAsset.source_dataset_path;
            gsTrainingBridge.input_ply_path = categoryAsset.input_ply_path;
            gsTrainingBridge.gs_asset_path = categoryAsset.gs_asset_path;
            gsTrainingBridge.training_status = "bound";
            gsTrainingBridge.last_error = "";
        }

        UnityEngine.Debug.Log("VeriRender-GS bound default category asset: " + category + " -> " + categoryAsset.input_ply_path + " for " + proxy.object_id);
    }

    private VeriRenderProxyObject EnsureProxy(GameObject obj, string objectId, string category, VeriRenderSceneGraph sceneGraph)
    {
        VeriRenderProxyObject proxy = proxyRegistry.RegisterProxy(obj, objectId, category, sceneGraph);
        roiGenerator.GenerateOrUpdateROI(proxy);
        BindDefaultCategoryGsAsset(proxy, FirstNonEmpty(category, proxy.semantic_category));
        alignmentChecker.ComputeAlignmentError(proxy);
        renderQualityChecker.EvaluateProxyQuality(proxy);
        if (gaussianRendererBinder != null)
        {
            gaussianRendererBinder.BindRenderer(proxy, proxy.semantic_category);
        }
        return proxy;
    }

    private void SyncProxyTransform(string objectId, VeriRenderSceneGraph sceneGraph)
    {
        VeriRenderProxyObject proxy = proxyRegistry.FindProxy(objectId);
        if (proxy == null)
        {
            return;
        }

        proxy.RefreshFromGameObject(sceneGraph);
        roiGenerator.GenerateOrUpdateROI(proxy);
        gsAdapter.SyncTransform(proxy);
        alignmentChecker.ComputeAlignmentError(proxy);
        renderQualityChecker.EvaluateProxyQuality(proxy);
        gsAdapter.CompleteSimulatedRefinement(proxy);
        if (gaussianRendererBinder != null)
        {
            gaussianRendererBinder.BindRenderer(proxy, proxy.semantic_category);
            gaussianRendererBinder.SyncRendererTransform(proxy, proxy.semantic_category);
        }
    }

    private void SyncProxyMaterial(string objectId, string materialStyle, VeriRenderSceneGraph sceneGraph)
    {
        VeriRenderProxyObject proxy = proxyRegistry.FindProxy(objectId);
        if (proxy == null)
        {
            return;
        }

        proxy.RefreshFromGameObject(sceneGraph);
        roiGenerator.GenerateOrUpdateROI(proxy);
        gsAdapter.ApplyLocalMaterialEdit(proxy, materialStyle);
        alignmentChecker.ComputeAlignmentError(proxy);
        renderQualityChecker.EvaluateProxyQuality(proxy);
        gsAdapter.CompleteSimulatedRefinement(proxy);
        if (gaussianRendererBinder != null)
        {
            gaussianRendererBinder.ApplyVisualEdit(proxy, proxy.semantic_category, materialStyle);
        }
    }

    private void RequestTraining(VeriRenderProxyObject proxy, string operationType)
    {
        if (gsTrainingBridge != null)
        {
            gsTrainingBridge.RequestTraining(proxy, operationType);
        }
    }

    private string MakeUniqueObjectId(string preferredObjectId, string category, VeriRenderSceneGraph sceneGraph)
    {
        string baseId = NormalizeBaseObjectId(preferredObjectId, category);
        int index = 1;
        string candidate = baseId + "_" + index.ToString("00");

        while (ObjectIdExists(candidate, sceneGraph))
        {
            index++;
            candidate = baseId + "_" + index.ToString("00");
        }

        return candidate;
    }

    private string NormalizeBaseObjectId(string preferredObjectId, string category)
    {
        string value = string.IsNullOrWhiteSpace(preferredObjectId) ? category : preferredObjectId.Trim().ToLowerInvariant();
        int underscoreIndex = value.LastIndexOf('_');
        if (underscoreIndex > 0 && underscoreIndex < value.Length - 1)
        {
            string suffix = value.Substring(underscoreIndex + 1);
            int parsed;
            if (int.TryParse(suffix, out parsed))
            {
                return value.Substring(0, underscoreIndex);
            }
        }

        return string.IsNullOrWhiteSpace(value) ? "object" : value;
    }

    private bool ObjectIdExists(string objectId, VeriRenderSceneGraph sceneGraph)
    {
        foreach (VeriRenderSceneNode node in sceneGraph.nodes)
        {
            if (string.Equals(node.object_id, objectId, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(node.name, objectId, System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return sceneGraph.FindObject(objectId) != null;
    }

    private string GetOperationColor(VeriRenderOperation operation)
    {
        if (operation == null)
        {
            return "";
        }

        if (!string.IsNullOrWhiteSpace(operation.color))
        {
            return operation.color;
        }

        return operation.rendering == null ? "" : operation.rendering.color;
    }

    private Vector3 DirectionToVector(string direction)
    {
        switch (Normalize(direction))
        {
            case "left":
                return Vector3.left;
            case "right":
                return Vector3.right;
            case "up":
                return Vector3.up;
            case "down":
                return Vector3.down;
            case "forward":
                return Vector3.forward;
            case "back":
            case "backward":
                return Vector3.back;
            default:
                return Vector3.zero;
        }
    }

    private void ApplyColor(GameObject obj, string colorName)
    {
        Color color = ParseColorOrStyle(colorName);
        foreach (Renderer renderer in obj.GetComponentsInChildren<Renderer>())
        {
            if (renderer.sharedMaterial == null)
            {
                renderer.material = new Material(Shader.Find("Standard"));
            }
            else
            {
                renderer.material = new Material(renderer.sharedMaterial);
            }

            if (renderer.material.HasProperty("_Color"))
            {
                renderer.material.color = color;
            }
        }
    }

    private Light[] FindLights(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        string target = FirstNonEmpty(operation.target, operation.object_id);
        if (string.IsNullOrWhiteSpace(target) || IsLightCollectionReference(target))
        {
            return FindObjectsOfType<Light>();
        }

        GameObject obj = FindTargetObject(operation, sceneGraph);
        if (obj != null)
        {
            Light localLight = obj.GetComponentInChildren<Light>();
            if (localLight != null)
            {
                return new[] { localLight };
            }
        }

        return FindObjectsOfType<Light>();
    }

    private bool IsLightCollectionReference(string value)
    {
        string normalized = Normalize(value);
        return normalized == "light" ||
               normalized == "lights" ||
               normalized == "all_lights" ||
               normalized == "scene_lights";
    }

    private void ApplyLightStyle(Light light, string style)
    {
        string normalized = Normalize(style);
        light.color = ParseColorOrStyle(style);
        if (normalized.Contains("dim") || normalized.Contains("night"))
        {
            light.intensity = 0.8f;
        }
        else if (normalized.Contains("bright") || normalized.Contains("day"))
        {
            light.intensity = 1.6f;
        }
        else if (normalized.Contains("warm") || normalized.Contains("sunset") || normalized.Contains("dusk"))
        {
            light.intensity = normalized.Contains("dusk") || normalized.Contains("sunset") ? 0.75f : 1.2f;
        }
        else if (normalized.Contains("scifi") || normalized.Contains("sci_fi"))
        {
            light.intensity = 1.45f;
        }
    }

    private Color ParseColorOrStyle(string colorName)
    {
        switch (Normalize(colorName))
        {
            case "red":
                return Color.red;
            case "green":
                return Color.green;
            case "blue":
            case "blue_fabric":
                return Color.blue;
            case "yellow":
                return Color.yellow;
            case "gray":
            case "grey":
                return Color.gray;
            case "black":
                return Color.black;
            case "wood":
                return new Color(0.55f, 0.32f, 0.15f);
            case "fabric":
                return new Color(0.55f, 0.58f, 0.65f);
            case "warm":
            case "warm_light":
            case "sunset":
            case "dusk":
                return new Color(1.0f, 0.72f, 0.42f);
            case "scifi":
            case "sci_fi":
                return new Color(0.25f, 0.75f, 1.0f);
            case "night":
                return new Color(0.08f, 0.1f, 0.2f);
            case "white":
            default:
                return Color.white;
        }
    }

    private Bounds CalculateBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        Collider collider = obj.GetComponentInChildren<Collider>();
        if (collider != null)
        {
            return collider.bounds;
        }

        return new Bounds(obj.transform.position, Vector3.one);
    }

    private void AddMember(List<GameObject> members, GameObject obj)
    {
        if (obj == null || members.Contains(obj))
        {
            return;
        }

        members.Add(obj);
    }

    private string FirstNonEmpty(string first, string second)
    {
        return string.IsNullOrWhiteSpace(first) ? second : first;
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant().Replace(" ", "_");
    }
}
