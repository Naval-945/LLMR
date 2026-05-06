using System.Diagnostics;
using System.IO;
using UnityEngine;

public class VeriRenderManager : MonoBehaviour
{
    [TextArea(10, 22)]
    public string transactionJson;
    public KeyCode executeKey = KeyCode.F9;
    public bool executeOnKey = true;
    public bool useProgressiveExecution = false;

    public VeriRenderSceneGraph sceneGraph;
    public VeriRenderValidator validator;
    public VeriRenderExecutor executor;
    public VeriRenderProgressiveExecutor progressiveExecutor;
    public VeriRenderFrameBudgetMonitor frameBudgetMonitor;
    public VeriRenderMetricsLogger metricsLogger;
    public VeriRenderSnapshotManager snapshotManager;
    public VeriRenderMemory memory;
    public VeriRenderReferenceResolver referenceResolver;
    public VeriRenderTransactionHistory transactionHistory;

    private void Awake()
    {
        EnsureComponents();
    }

    private void Start()
    {
        EnsureComponents();
        if (executor != null && sceneGraph != null)
        {
            executor.BindAvailableGaussianRenderers(sceneGraph);
        }
    }

    private void Update()
    {
        if (executeOnKey && Input.GetKeyDown(executeKey))
        {
            RunTransactionFromInspector();
        }
    }

    [ContextMenu("Run VeriRender Transaction")]
    public void RunTransactionFromInspector()
    {
        EnsureComponents();
        Stopwatch stopwatch = Stopwatch.StartNew();
        VeriRenderTransaction transaction = null;
        bool jsonValid = false;
        VeriRenderValidationResult validation;
        VeriRenderExecutionResult execution = null;

        try
        {
            transaction = JsonUtility.FromJson<VeriRenderTransaction>(transactionJson);
            jsonValid = transaction != null;
        }
        catch (System.Exception exception)
        {
            validation = VeriRenderValidationResult.Fail("JSONParse", "invalid_json", exception.Message);
            stopwatch.Stop();
            metricsLogger.Log("", "", false, validation, execution, stopwatch.ElapsedMilliseconds);
            UnityEngine.Debug.LogError("VeriRender-GS JSON parse failed: " + exception.Message);
            return;
        }

        sceneGraph.Refresh();
        memory.SyncFromSceneGraph(sceneGraph);
        validation = validator.Validate(transaction, sceneGraph);
        VeriRenderExecutionResult repairResult = TryAutoRepairValidationFailure(transaction, validation);
        if (repairResult.autoRepairAttempted)
        {
            if (repairResult.autoRepairSuccess)
            {
                sceneGraph.Refresh();
                memory.SyncFromSceneGraph(sceneGraph);
                validation = validator.Validate(transaction, sceneGraph);
            }
            else
            {
                execution = repairResult;
            }
        }

        if (validation.success)
        {
            snapshotManager.Capture(sceneGraph);
            VeriRenderMemorySnapshot memorySnapshot = memory.Capture();
            if (transactionHistory != null && ShouldRecordTransactionHistory(transaction))
            {
                transactionHistory.Capture(sceneGraph, memory);
            }
            if (useProgressiveExecution)
            {
                if (frameBudgetMonitor != null)
                {
                    frameBudgetMonitor.ResetMetrics();
                }

                VeriRenderTransaction capturedTransaction = transaction;
                VeriRenderValidationResult capturedValidation = validation;
                bool capturedJsonValid = jsonValid;
                progressiveExecutor.StartExecution(transaction, sceneGraph, executor, (progressiveResult, progressiveLatencyMs) =>
                {
                    CopyRepairMetadata(repairResult, progressiveResult);
                    if (!progressiveResult.success)
                    {
                        progressiveResult.rollbackUsed = true;
                        progressiveResult.rollbackSuccess = snapshotManager.Rollback(sceneGraph);
                        memory.Restore(memorySnapshot);
                        progressiveResult.message += " Rollback used: " + progressiveResult.rollbackSuccess;
                    }
                    else
                    {
                        snapshotManager.Clear();
                    }

                    BackwriteFinalMetadata(capturedTransaction, capturedValidation, progressiveResult);
                    metricsLogger.Log(capturedTransaction.transaction_id, capturedTransaction.raw_text, capturedJsonValid, capturedValidation, progressiveResult, progressiveLatencyMs);
                    metricsLogger.LogPilotTask(capturedTransaction, capturedJsonValid, capturedValidation, progressiveResult, sceneGraph, CapturePilotScreenshot(capturedTransaction));
                    metricsLogger.LogProgressive(
                        capturedTransaction.transaction_id,
                        capturedTransaction.raw_text,
                        capturedTransaction.operations == null ? 0 : capturedTransaction.operations.Count,
                        progressiveExecutor.maxOperationsPerFrame,
                        progressiveExecutor.lastFramesUsed,
                        progressiveExecutor.lastQueueWaitMs,
                        progressiveExecutor.lastProgressiveCompleted,
                        progressiveLatencyMs,
                        frameBudgetMonitor);

                    if (progressiveResult.success)
                    {
                        UnityEngine.Debug.Log("VeriRender-GS progressive transaction executed: " + progressiveResult.message);
                    }
                    else
                    {
                        UnityEngine.Debug.LogError("VeriRender-GS progressive transaction rejected/failed: " + progressiveResult.errorType + " - " + progressiveResult.message);
                    }
                });
                return;
            }

            try
            {
                execution = executor.Execute(transaction, sceneGraph);
                CopyRepairMetadata(repairResult, execution);
            }
            catch (System.Exception exception)
            {
                execution = VeriRenderExecutionResult.Fail("Execution", "runtime_exception", exception.Message);
                CopyRepairMetadata(repairResult, execution);
            }

            if (!execution.success)
            {
                execution.rollbackUsed = true;
                execution.rollbackSuccess = snapshotManager.Rollback(sceneGraph);
                memory.Restore(memorySnapshot);
                execution.message += " Rollback used: " + execution.rollbackSuccess;
            }
            else
            {
                snapshotManager.Clear();
            }
        }
        else
        {
            if (execution == null)
            {
                execution = VeriRenderExecutionResult.Fail(validation.errorStage, validation.errorType, validation.message);
                CopyRepairMetadata(repairResult, execution);
            }

            execution.userConfirmationRequired = validation != null && validation.clarificationRequired || IsClarificationError(execution.errorType);
        }

        BackwriteFinalMetadata(transaction, validation, execution);
        stopwatch.Stop();
        metricsLogger.Log(transaction.transaction_id, transaction.raw_text, jsonValid, validation, execution, stopwatch.ElapsedMilliseconds);
        metricsLogger.LogPilotTask(transaction, jsonValid, validation, execution, sceneGraph, CapturePilotScreenshot(transaction));

        if (execution.success)
        {
            UnityEngine.Debug.Log("VeriRender-GS transaction executed: " + execution.message);
        }
        else
        {
            UnityEngine.Debug.LogError("VeriRender-GS transaction rejected/failed: " + execution.errorType + " - " + execution.message);
        }
    }

    private void BackwriteFinalMetadata(VeriRenderTransaction transaction, VeriRenderValidationResult validation, VeriRenderExecutionResult execution)
    {
        if (transaction == null)
        {
            return;
        }

        if (transaction.metadata == null)
        {
            transaction.metadata = new VeriRenderMetadata();
        }

        bool failed = execution != null && !execution.success;
        if (failed)
        {
            string errorType = !string.IsNullOrWhiteSpace(execution.errorType) ? execution.errorType : validation == null ? "" : validation.errorType;
            string message = !string.IsNullOrWhiteSpace(execution.message) ? execution.message : validation == null ? "" : validation.message;

            transaction.metadata.execution_refused = true;
            transaction.metadata.clarification_required = validation != null && validation.clarificationRequired || IsClarificationError(errorType);
            transaction.metadata.refusal_reason = message;
        }
        else
        {
            transaction.metadata.execution_refused = false;
            transaction.metadata.clarification_required = validation != null && validation.clarificationRequired;
            transaction.metadata.refusal_reason = "";
        }

        transactionJson = JsonUtility.ToJson(transaction, true);
    }

    private VeriRenderExecutionResult TryAutoRepairValidationFailure(VeriRenderTransaction transaction, VeriRenderValidationResult validation)
    {
        VeriRenderExecutionResult result = VeriRenderExecutionResult.Ok("No auto-repair needed.", "");
        if (transaction == null || validation == null || validation.success)
        {
            return result;
        }

        switch (validation.errorType)
        {
            case "missing_collider":
                result.autoRepairAttempted = true;
                result.autoRepairType = "refit_collider";
                result.autoRepairSuccess = TryRepairMissingCollider(transaction, validation);
                result.success = result.autoRepairSuccess;
                result.message = result.autoRepairSuccess ? "Auto-repair added/refit collider." : "Auto-repair failed to add/refit collider.";
                if (!result.success)
                {
                    result.errorStage = validation.errorStage;
                    result.errorType = validation.errorType;
                }
                return result;
            case "out_of_bounds":
                result.autoRepairAttempted = true;
                result.autoRepairType = "clamp_transform";
                result.autoRepairSuccess = TryRepairOutOfBoundsMove(transaction, validation);
                result.success = result.autoRepairSuccess;
                result.message = result.autoRepairSuccess ? "Auto-repair clamped move transform." : "Auto-repair failed to clamp move transform.";
                if (!result.success)
                {
                    result.errorStage = validation.errorStage;
                    result.errorType = validation.errorType;
                }
                return result;
            default:
                return result;
        }
    }

    private void CopyRepairMetadata(VeriRenderExecutionResult source, VeriRenderExecutionResult target)
    {
        if (source == null || target == null || !source.autoRepairAttempted)
        {
            return;
        }

        target.autoRepairAttempted = true;
        target.autoRepairType = source.autoRepairType;
        target.autoRepairSuccess = source.autoRepairSuccess;
    }

    private bool TryRepairMissingCollider(VeriRenderTransaction transaction, VeriRenderValidationResult validation)
    {
        VeriRenderOperation operation = FindOperation(transaction, validation.affectedOperationId);
        if (operation == null)
        {
            return false;
        }

        string target = string.IsNullOrWhiteSpace(operation.target) ? operation.object_id : operation.target;
        GameObject obj = sceneGraph.FindObject(target);
        if (obj == null)
        {
            return false;
        }

        BoxCollider boxCollider = obj.GetComponent<BoxCollider>();
        if (boxCollider == null)
        {
            boxCollider = obj.AddComponent<BoxCollider>();
        }

        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer != null)
        {
            Bounds localBounds = TransformWorldBoundsToLocal(obj.transform, renderer.bounds);
            boxCollider.center = localBounds.center;
            boxCollider.size = localBounds.size;
        }

        Physics.SyncTransforms();
        UnityEngine.Debug.Log("VeriRender-GS auto-repair: refit collider for " + target);
        return true;
    }

    private bool TryRepairOutOfBoundsMove(VeriRenderTransaction transaction, VeriRenderValidationResult validation)
    {
        VeriRenderOperation operation = FindOperation(transaction, validation.affectedOperationId);
        if (operation == null)
        {
            return false;
        }

        VeriRenderGeometryValidator geometryValidator = validator == null ? null : validator.geometryValidator;
        if (geometryValidator == null)
        {
            geometryValidator = GetComponent<VeriRenderGeometryValidator>();
        }

        if (geometryValidator == null)
        {
            return false;
        }

        string target = string.IsNullOrWhiteSpace(operation.target) ? operation.object_id : operation.target;
        GameObject obj = sceneGraph.FindObject(target);
        if (obj == null)
        {
            return false;
        }

        Vector3 requestedDelta = operation.transform != null ? operation.transform.ToVector3() : Vector3.zero;
        if (requestedDelta == Vector3.zero)
        {
            requestedDelta = DirectionToVector(operation.direction) * geometryValidator.defaultMoveDistance;
        }

        Vector3 requestedPosition = obj.transform.position + requestedDelta;
        Vector3 clampedPosition = new Vector3(
            Mathf.Clamp(requestedPosition.x, geometryValidator.minBounds.x, geometryValidator.maxBounds.x),
            Mathf.Clamp(requestedPosition.y, geometryValidator.minBounds.y, geometryValidator.maxBounds.y),
            Mathf.Clamp(requestedPosition.z, geometryValidator.minBounds.z, geometryValidator.maxBounds.z));

        Vector3 repairedDelta = clampedPosition - obj.transform.position;
        if (repairedDelta == Vector3.zero)
        {
            return false;
        }

        operation.transform.x = repairedDelta.x;
        operation.transform.y = repairedDelta.y;
        operation.transform.z = repairedDelta.z;
        operation.direction = "";
        UnityEngine.Debug.Log("VeriRender-GS auto-repair: clamped transform for " + target + " to " + clampedPosition);
        return true;
    }

    private VeriRenderOperation FindOperation(VeriRenderTransaction transaction, string operationId)
    {
        if (transaction == null || transaction.operations == null)
        {
            return null;
        }

        foreach (VeriRenderOperation operation in transaction.operations)
        {
            if (operation == null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(operationId) || string.Equals(operation.operation_id, operationId, System.StringComparison.OrdinalIgnoreCase))
            {
                return operation;
            }
        }

        return null;
    }

    private Bounds TransformWorldBoundsToLocal(Transform targetTransform, Bounds worldBounds)
    {
        Vector3 localCenter = targetTransform.InverseTransformPoint(worldBounds.center);
        Vector3 localSize = new Vector3(
            SafeDivide(worldBounds.size.x, targetTransform.lossyScale.x),
            SafeDivide(worldBounds.size.y, targetTransform.lossyScale.y),
            SafeDivide(worldBounds.size.z, targetTransform.lossyScale.z));

        return new Bounds(localCenter, localSize);
    }

    private float SafeDivide(float value, float divisor)
    {
        return Mathf.Abs(divisor) < 0.0001f ? value : value / Mathf.Abs(divisor);
    }

    private Vector3 DirectionToVector(string direction)
    {
        if (string.IsNullOrWhiteSpace(direction))
        {
            return Vector3.zero;
        }

        switch (direction.ToLowerInvariant())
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

    private bool IsClarificationError(string errorType)
    {
        switch (errorType)
        {
            case "missing_target":
            case "no_last_selected_object":
            case "last_selected_object_not_found":
            case "ambiguous_last_selected_object":
            case "ambiguous_target":
            case "target_not_found":
                return true;
            default:
                return false;
        }
    }

    private bool ShouldRecordTransactionHistory(VeriRenderTransaction transaction)
    {
        if (transaction == null || transaction.operations == null)
        {
            return false;
        }

        foreach (VeriRenderOperation operation in transaction.operations)
        {
            if (operation == null)
            {
                continue;
            }

            switch (operation.op)
            {
                case "undo":
                case "rollback_object":
                case "preserve_state":
                    continue;
                default:
                    return true;
            }
        }

        return false;
    }

    private string CapturePilotScreenshot(VeriRenderTransaction transaction)
    {
        string transactionId = transaction == null || string.IsNullOrWhiteSpace(transaction.transaction_id)
            ? "tx_unknown_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")
            : transaction.transaction_id;
        string screenshotId = transactionId + ".png";
        string directory = Path.Combine(Application.dataPath, "../../.agent_cache/screenshots");
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string path = Path.Combine(directory, screenshotId);
        ScreenCapture.CaptureScreenshot(path);
        return screenshotId;
    }

    private void EnsureComponents()
    {
        if (sceneGraph == null)
        {
            sceneGraph = GetComponent<VeriRenderSceneGraph>();
            if (sceneGraph == null) sceneGraph = gameObject.AddComponent<VeriRenderSceneGraph>();
        }

        if (validator == null)
        {
            validator = GetComponent<VeriRenderValidator>();
            if (validator == null) validator = gameObject.AddComponent<VeriRenderValidator>();
        }

        if (executor == null)
        {
            executor = GetComponent<VeriRenderExecutor>();
            if (executor == null) executor = gameObject.AddComponent<VeriRenderExecutor>();
        }

        if (progressiveExecutor == null)
        {
            progressiveExecutor = GetComponent<VeriRenderProgressiveExecutor>();
            if (progressiveExecutor == null) progressiveExecutor = gameObject.AddComponent<VeriRenderProgressiveExecutor>();
        }

        if (frameBudgetMonitor == null)
        {
            frameBudgetMonitor = GetComponent<VeriRenderFrameBudgetMonitor>();
            if (frameBudgetMonitor == null) frameBudgetMonitor = gameObject.AddComponent<VeriRenderFrameBudgetMonitor>();
        }

        if (metricsLogger == null)
        {
            metricsLogger = GetComponent<VeriRenderMetricsLogger>();
            if (metricsLogger == null) metricsLogger = gameObject.AddComponent<VeriRenderMetricsLogger>();
        }

        if (snapshotManager == null)
        {
            snapshotManager = GetComponent<VeriRenderSnapshotManager>();
            if (snapshotManager == null) snapshotManager = gameObject.AddComponent<VeriRenderSnapshotManager>();
        }

        if (memory == null)
        {
            memory = GetComponent<VeriRenderMemory>();
            if (memory == null) memory = gameObject.AddComponent<VeriRenderMemory>();
        }

        if (referenceResolver == null)
        {
            referenceResolver = GetComponent<VeriRenderReferenceResolver>();
            if (referenceResolver == null) referenceResolver = gameObject.AddComponent<VeriRenderReferenceResolver>();
        }

        if (transactionHistory == null)
        {
            transactionHistory = GetComponent<VeriRenderTransactionHistory>();
            if (transactionHistory == null) transactionHistory = gameObject.AddComponent<VeriRenderTransactionHistory>();
        }
    }
}
