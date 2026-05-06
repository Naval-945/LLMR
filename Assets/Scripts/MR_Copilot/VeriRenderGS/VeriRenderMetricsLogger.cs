using System;
using System.IO;
using UnityEngine;

public class VeriRenderMetricsLogger : MonoBehaviour
{
    public string logFileName = "verirender_gs_runtime_log.csv";
    public string schemaLogFileName = "verirender_gs_runtime_log_stageA.csv";
    public string validationReportLogFileName = "verirender_gs_runtime_log_stageC.csv";
    public string consistencyLogFileName = "verirender_gs_runtime_log_stageD.csv";
    public string proxyLogFileName = "verirender_gs_runtime_log_stageF.csv";
    public string roomAndGsLogFileName = "verirender_gs_runtime_log_room_gs.csv";
    public string fallbackLogFileName = "verirender_gs_runtime_log_fallback.csv";
    public string progressiveLogFileName = "verirender_gs_progressive_log.csv";
    public string pilotTaskLogFileName = "verirender_gs_pilot_20_tasks.csv";

    public string GetLogPath()
    {
        return Path.Combine(Application.dataPath, "../../.agent_cache/experiments", logFileName);
    }

    public void Log(string transactionId, string rawText, bool jsonValid, VeriRenderValidationResult validation, VeriRenderExecutionResult execution, long latencyMs)
    {
        string path = GetSchemaCompatibleLogPath();
        string directory = Path.GetDirectoryName(path);
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!File.Exists(path))
        {
            SafeAppend(path, "timestamp,transaction_id,raw_text,json_valid,schema_valid,repair_attempted,repair_success,clarification_required,execution_refused,refusal_reason,normalized_fields,validator_name,affected_operation_id,suggested_repair,severity,validation_success,execution_success,error_stage,error_type,affected_object,latency_ms,consistency_checked,identity_anchor_preserved,style_anchor_preserved,geometry_anchor_preserved,auto_repair_attempted,auto_repair_type,auto_repair_success,rollback_used,rollback_success,user_confirmation_required,proxy_object_id,gaussian_roi_id,gs_anchor_id,proxy_alignment_error,render_quality_score,preview_state,refinement_state,gs_training_status,output_ply_path,message\n");
        }

        string errorStage = execution != null && !execution.success ? execution.errorStage : validation == null ? "None" : validation.errorStage;
        string errorType = execution != null && !execution.success ? execution.errorType : validation == null ? "None" : validation.errorType;
        string affectedObject = execution == null ? "" : execution.affectedObject;
        string message = execution != null && !string.IsNullOrWhiteSpace(execution.message) ? execution.message : validation == null ? "" : validation.message;
        VeriRenderProxyObject proxy = FindProxy(affectedObject);
        VeriRenderGSTrainingBridge trainingBridge = GetComponent<VeriRenderGSTrainingBridge>();

        string line = string.Join(",",
            Escape(DateTime.Now.ToString("s")),
            Escape(transactionId),
            Escape(rawText),
            jsonValid ? "true" : "false",
            validation != null && validation.schemaValid ? "true" : "false",
            validation != null && validation.repairAttempted ? "true" : "false",
            validation != null && validation.repairSuccess ? "true" : "false",
            validation != null && validation.clarificationRequired ? "true" : "false",
            validation != null && validation.executionRefused ? "true" : "false",
            Escape(validation == null ? "" : validation.refusalReason),
            Escape(validation == null ? "" : validation.normalizedFields),
            Escape(validation == null ? "" : validation.validatorName),
            Escape(validation == null ? "" : validation.affectedOperationId),
            Escape(validation == null ? "" : validation.suggestedRepair),
            Escape(validation == null ? "" : validation.severity),
            validation != null && validation.success ? "true" : "false",
            execution != null && execution.success ? "true" : "false",
            Escape(errorStage),
            Escape(errorType),
            Escape(affectedObject),
            latencyMs.ToString(),
            execution != null && execution.consistencyChecked ? "true" : "false",
            execution == null || execution.identityAnchorPreserved ? "true" : "false",
            execution == null || execution.styleAnchorPreserved ? "true" : "false",
            execution == null || execution.geometryAnchorPreserved ? "true" : "false",
            execution != null && execution.autoRepairAttempted ? "true" : "false",
            Escape(execution == null ? "" : execution.autoRepairType),
            execution != null && execution.autoRepairSuccess ? "true" : "false",
            execution != null && execution.rollbackUsed ? "true" : "false",
            execution != null && execution.rollbackSuccess ? "true" : "false",
            execution != null && execution.userConfirmationRequired ? "true" : "false",
            Escape(proxy == null ? "" : proxy.object_id),
            Escape(proxy == null ? "" : proxy.gaussian_roi_id),
            Escape(proxy == null ? "" : proxy.gs_anchor_id),
            proxy == null ? "" : proxy.alignment_error.ToString("F3"),
            proxy == null ? "" : proxy.quality_score.ToString("F2"),
            Escape(proxy == null ? "" : proxy.preview_state),
            Escape(proxy == null ? "" : proxy.refinement_state),
            Escape(trainingBridge == null ? "" : trainingBridge.training_status),
            Escape(trainingBridge == null ? "" : FirstNonEmpty(trainingBridge.output_ply_path, trainingBridge.gs_asset_path)),
            Escape(message));

        SafeAppend(path, line + "\n");
    }

    private string GetSchemaCompatibleLogPath()
    {
        string path = GetLogPath();
        if (!File.Exists(path))
        {
            return path;
        }

        string header = ReadHeader(path);
        if (!string.IsNullOrWhiteSpace(header) && header.Contains("gs_training_status"))
        {
            return path;
        }

        string directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(header) && header.Contains("consistency_checked"))
        {
            return Path.Combine(directory, roomAndGsLogFileName);
        }

        if (!string.IsNullOrWhiteSpace(header) && header.Contains("validator_name"))
        {
            return GetProxyCompatiblePath(Path.Combine(directory, consistencyLogFileName), directory);
        }

        if (!string.IsNullOrWhiteSpace(header) && header.Contains("schema_valid"))
        {
            return GetProxyCompatiblePath(GetConsistencyCompatiblePath(Path.Combine(directory, validationReportLogFileName), directory), directory);
        }

        string schemaPath = Path.Combine(directory, schemaLogFileName);
        if (!File.Exists(schemaPath))
        {
            return schemaPath;
        }

        string schemaHeader = ReadHeader(schemaPath);
        if (!string.IsNullOrWhiteSpace(schemaHeader) && schemaHeader.Contains("gs_training_status"))
        {
            return schemaPath;
        }

        if (!string.IsNullOrWhiteSpace(schemaHeader) && schemaHeader.Contains("consistency_checked"))
        {
            return Path.Combine(directory, roomAndGsLogFileName);
        }

        if (!string.IsNullOrWhiteSpace(schemaHeader) && schemaHeader.Contains("validator_name"))
        {
            return GetProxyCompatiblePath(Path.Combine(directory, consistencyLogFileName), directory);
        }

        return GetProxyCompatiblePath(GetConsistencyCompatiblePath(Path.Combine(directory, validationReportLogFileName), directory), directory);
    }

    private string GetProxyCompatiblePath(string candidatePath, string directory)
    {
        if (!File.Exists(candidatePath))
        {
            return candidatePath;
        }

        string candidateHeader = ReadHeader(candidatePath);
        if (!string.IsNullOrWhiteSpace(candidateHeader) && candidateHeader.Contains("gs_training_status"))
        {
            return candidatePath;
        }

        return Path.Combine(directory, roomAndGsLogFileName);
    }

    private string GetConsistencyCompatiblePath(string candidatePath, string directory)
    {
        if (!File.Exists(candidatePath))
        {
            return candidatePath;
        }

        string candidateHeader = ReadHeader(candidatePath);
        if (!string.IsNullOrWhiteSpace(candidateHeader) && candidateHeader.Contains("consistency_checked"))
        {
            return candidatePath;
        }

        return Path.Combine(directory, consistencyLogFileName);
    }

    private string ReadHeader(string path)
    {
        try
        {
            using (StreamReader reader = new StreamReader(path))
            {
                return reader.ReadLine();
            }
        }
        catch (IOException)
        {
            return "";
        }
    }

    public void LogProgressive(
        string transactionId,
        string rawText,
        int operationCount,
        int maxOperationsPerFrame,
        int framesUsed,
        int queueWaitMs,
        bool progressiveCompleted,
        long latencyMs,
        VeriRenderFrameBudgetMonitor frameBudgetMonitor)
    {
        string path = Path.Combine(Path.GetDirectoryName(GetLogPath()), progressiveLogFileName);
        string directory = Path.GetDirectoryName(path);
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!File.Exists(path))
        {
            SafeAppend(path, "timestamp,transaction_id,raw_text,operation_count,max_operations_per_frame,frames_used,queue_wait_ms,progressive_completed,latency_ms,avg_frame_time_ms,max_frame_time_ms,p95_frame_time_ms,budget_exceeded,dropped_frame_count\n");
        }

        bool budgetExceeded = frameBudgetMonitor != null && frameBudgetMonitor.IsBudgetExceeded();
        string line = string.Join(",",
            Escape(DateTime.Now.ToString("s")),
            Escape(transactionId),
            Escape(rawText),
            operationCount.ToString(),
            maxOperationsPerFrame.ToString(),
            framesUsed.ToString(),
            queueWaitMs.ToString(),
            progressiveCompleted ? "true" : "false",
            latencyMs.ToString(),
            frameBudgetMonitor == null ? "0" : frameBudgetMonitor.GetAverageFrameTimeMs().ToString("F2"),
            frameBudgetMonitor == null ? "0" : frameBudgetMonitor.GetMaxFrameTimeMs().ToString("F2"),
            frameBudgetMonitor == null ? "0" : frameBudgetMonitor.GetP95FrameTimeMs().ToString("F2"),
            budgetExceeded ? "true" : "false",
            frameBudgetMonitor == null ? "0" : frameBudgetMonitor.droppedFrameCount.ToString());

        SafeAppend(path, line + "\n");
    }

    public void LogPilotTask(
        VeriRenderTransaction transaction,
        bool jsonValid,
        VeriRenderValidationResult validation,
        VeriRenderExecutionResult execution,
        VeriRenderSceneGraph sceneGraph,
        string screenshotId)
    {
        string path = Path.Combine(Path.GetDirectoryName(GetLogPath()), pilotTaskLogFileName);
        string directory = Path.GetDirectoryName(path);
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!File.Exists(path))
        {
            SafeAppend(path, "timestamp,transaction_id,prompt,final_op,target_objects,json_valid,schema_valid,validation_passed,execution_success,error_type,affected_object,scenegraph_diff,identity_preserved,style_preserved,geometry_preserved,rollback_used,rollback_success,proxy_alignment_error,render_quality_score,screenshot_id,notes\n");
        }

        string finalOp = GetFinalOperation(transaction);
        string targetObjects = transaction == null || transaction.target_objects == null ? "" : string.Join("|", transaction.target_objects.ToArray());
        string errorType = execution != null && !execution.success ? execution.errorType : validation == null ? "None" : validation.errorType;
        string affectedObject = execution == null ? "" : execution.affectedObject;
        VeriRenderProxyObject proxy = FindProxy(affectedObject);

        string line = string.Join(",",
            Escape(DateTime.Now.ToString("s")),
            Escape(transaction == null ? "" : transaction.transaction_id),
            Escape(transaction == null ? "" : transaction.raw_text),
            Escape(finalOp),
            Escape(targetObjects),
            jsonValid ? "true" : "false",
            validation != null && validation.schemaValid ? "true" : "false",
            validation != null && validation.success ? "true" : "false",
            execution != null && execution.success ? "true" : "false",
            Escape(errorType),
            Escape(affectedObject),
            Escape(FormatSceneGraphDiff(sceneGraph == null ? null : sceneGraph.lastDiff)),
            execution == null || execution.identityAnchorPreserved ? "true" : "false",
            execution == null || execution.styleAnchorPreserved ? "true" : "false",
            execution == null || execution.geometryAnchorPreserved ? "true" : "false",
            execution != null && execution.rollbackUsed ? "true" : "false",
            execution != null && execution.rollbackSuccess ? "true" : "false",
            proxy == null ? "" : proxy.alignment_error.ToString("F3"),
            proxy == null ? "" : proxy.quality_score.ToString("F2"),
            Escape(screenshotId),
            Escape(BuildPilotNotes(validation, execution)));

        SafeAppend(path, line + "\n");
    }

    private void SafeAppend(string path, string content)
    {
        try
        {
            File.AppendAllText(path, content);
        }
        catch (IOException exception)
        {
            string fallbackPath = Path.Combine(Path.GetDirectoryName(path), fallbackLogFileName);
            File.AppendAllText(fallbackPath, content);
            UnityEngine.Debug.LogWarning("VeriRender-GS log file is locked. Wrote fallback log instead: " + fallbackPath + ". " + exception.Message);
        }
    }

    private VeriRenderProxyObject FindProxy(string objectId)
    {
        if (string.IsNullOrWhiteSpace(objectId))
        {
            return null;
        }

        VeriRenderProxyRegistry registry = GetComponent<VeriRenderProxyRegistry>();
        return registry == null ? null : registry.FindProxy(objectId);
    }

    private string GetFinalOperation(VeriRenderTransaction transaction)
    {
        if (transaction == null || transaction.operations == null || transaction.operations.Count == 0 || transaction.operations[0] == null)
        {
            return "";
        }

        return transaction.operations[0].op;
    }

    private string FormatSceneGraphDiff(VeriRenderSceneGraphDiff diff)
    {
        if (diff == null)
        {
            return "";
        }

        return "added=" + JoinList(diff.added_objects) +
               ";removed=" + JoinList(diff.removed_objects) +
               ";transform=" + JoinList(diff.transform_changes) +
               ";material=" + JoinList(diff.material_changes) +
               ";physics=" + JoinList(diff.physics_changes) +
               ";proxy=" + JoinList(diff.proxy_changes);
    }

    private string JoinList(System.Collections.Generic.List<string> values)
    {
        return values == null || values.Count == 0 ? "" : string.Join("|", values.ToArray());
    }

    private string FirstNonEmpty(string first, string second)
    {
        return string.IsNullOrWhiteSpace(first) ? second : first;
    }

    private string BuildPilotNotes(VeriRenderValidationResult validation, VeriRenderExecutionResult execution)
    {
        if (execution == null)
        {
            return validation == null ? "" : validation.message;
        }

        if (!execution.success)
        {
            return "failed: " + execution.errorType + " - " + execution.message;
        }

        if (execution.rollbackUsed)
        {
            return "success with rollback";
        }

        if (execution.autoRepairAttempted)
        {
            return "success with auto_repair: " + execution.autoRepairType;
        }

        return "success: " + execution.message;
    }

    private string Escape(string value)
    {
        if (value == null)
        {
            return "";
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
