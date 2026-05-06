using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderTransaction
{
    public string schema_version = "1.0";
    public string transaction_id;
    public string raw_text;
    public List<string> target_objects = new List<string>();
    public string intent;
    public List<string> preconditions = new List<string>();
    public List<VeriRenderOperation> operations = new List<VeriRenderOperation>();
    public VeriRenderConstraints constraints = new VeriRenderConstraints();
    public VeriRenderBudget render_budget = new VeriRenderBudget();
    public VeriRenderRollback rollback = new VeriRenderRollback();
    public VeriRenderMetadata metadata = new VeriRenderMetadata();
    public List<string> rollback_plan = new List<string>();
}

[Serializable]
public class VeriRenderOperation
{
    public string operation_id;
    public string op;
    public string object_id;
    public string target;
    public string raw_target;
    public string category;
    public string color;
    public string direction;
    public string spatial_relation;
    public string anchor;
    public string raw_anchor;
    public int priority = 1;
    public float estimated_cost = 1.0f;
    public Vector3Delta transform = new Vector3Delta();
    public VeriRenderRendering rendering = new VeriRenderRendering();
    public VeriRenderGeometry geometry = new VeriRenderGeometry();
    public VeriRenderPhysics physics = new VeriRenderPhysics();
    public VeriRenderAnimation animation = new VeriRenderAnimation();
}

[Serializable]
public class Vector3Delta
{
    public float x;
    public float y;
    public float z;

    public Vector3 ToVector3()
    {
        return new Vector3(x, y, z);
    }
}

[Serializable]
public class VeriRenderConstraints
{
    public bool no_collision = true;
    public bool stay_in_bounds = true;
}

[Serializable]
public class VeriRenderBudget
{
    public int target_fps = 90;
    public float max_frame_time_ms = 13.0f;
    public int max_operations_per_frame = 1;
    public bool preview_first = true;
    public bool allow_degradation = true;
}

[Serializable]
public class VeriRenderRollback
{
    public string strategy = "snapshot";
    public List<string> affected_objects = new List<string>();
}

[Serializable]
public class VeriRenderMetadata
{
    public bool repair_attempted;
    public bool repair_success;
    public bool clarification_required;
    public bool execution_refused;
    public string refusal_reason = "";
    public List<string> normalized_fields = new List<string>();
}

[Serializable]
public class VeriRenderRendering
{
    public string color;
    public string material;
    public string style;
}

[Serializable]
public class VeriRenderGeometry
{
    public string proxy_mesh_type;
    public Vector3Delta bounds_center = new Vector3Delta();
    public Vector3Delta bounds_size = new Vector3Delta();
}

[Serializable]
public class VeriRenderPhysics
{
    public string collider_type;
    public bool requires_collider = true;
}

[Serializable]
public class VeriRenderAnimation
{
    public string type;
    public float duration_s;
}

public class VeriRenderValidationResult
{
    public bool success;
    public string errorStage = "None";
    public string errorType = "None";
    public string message = "";
    public string validatorName = "";
    public string affectedOperationId = "";
    public string suggestedRepair = "";
    public string severity = "info";
    public bool schemaValid = true;
    public bool repairAttempted;
    public bool repairSuccess;
    public bool clarificationRequired;
    public bool executionRefused;
    public string refusalReason = "";
    public string normalizedFields = "";

    public static VeriRenderValidationResult Ok(string message = "Validation passed")
    {
        return new VeriRenderValidationResult
        {
            success = true,
            message = message,
            validatorName = "None",
            severity = "info"
        };
    }

    public static VeriRenderValidationResult Fail(string stage, string type, string message)
    {
        return new VeriRenderValidationResult
        {
            success = false,
            errorStage = stage,
            errorType = type,
            message = message,
            validatorName = stage + " Validator",
            severity = "error",
            schemaValid = stage != "Schema" && stage != "JSONParse"
        };
    }

    public VeriRenderValidationResult WithReport(string validator, string operationId, string repair, string level = "error")
    {
        validatorName = string.IsNullOrWhiteSpace(validator) ? validatorName : validator;
        affectedOperationId = string.IsNullOrWhiteSpace(operationId) ? affectedOperationId : operationId;
        suggestedRepair = string.IsNullOrWhiteSpace(repair) ? suggestedRepair : repair;
        severity = string.IsNullOrWhiteSpace(level) ? severity : level;
        return this;
    }
}

public class VeriRenderExecutionResult
{
    public bool success;
    public string errorStage = "None";
    public string errorType = "None";
    public string message = "";
    public string affectedObject = "";
    public bool consistencyChecked;
    public bool identityAnchorPreserved = true;
    public bool styleAnchorPreserved = true;
    public bool geometryAnchorPreserved = true;
    public bool autoRepairAttempted;
    public string autoRepairType = "";
    public bool autoRepairSuccess;
    public bool rollbackUsed;
    public bool rollbackSuccess;
    public bool userConfirmationRequired;

    public static VeriRenderExecutionResult Ok(string message, string affectedObject)
    {
        return new VeriRenderExecutionResult
        {
            success = true,
            message = message,
            affectedObject = affectedObject
        };
    }

    public static VeriRenderExecutionResult Fail(string stage, string type, string message)
    {
        return new VeriRenderExecutionResult
        {
            success = false,
            errorStage = stage,
            errorType = type,
            message = message
        };
    }
}
