using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderFlatJson
{
    public string transaction_id;
    public string raw_text;
    public string intent;
    public List<string> target_objects;
    public string operation;
    public string op;
    public string target;
    public string object_id;
    public string category;
    public string color;
    public string spatial_relation;
    public string anchor;
    public string direction;
    public string scale;
    public string animation;
}

public class VeriRenderJsonNormalizer : MonoBehaviour
{
    private static readonly HashSet<string> SupportedConcreteCategories = new HashSet<string>
    {
        "room",
        "floor",
        "wall",
        "window",
        "door",
        "desk",
        "chair",
        "sofa",
        "bookshelf",
        "coffee_table",
        "ceiling_light",
        "desk_lamp",
        "floor_lamp",
        "rug",
        "plant",
        "picture_frame",
        "book",
        "cup",
        "lamp",
        "cube",
        "sphere",
        "cylinder"
    };

    public bool rejectAmbiguousCategory = true;
    public string lastErrorStage = "None";
    public string lastErrorType = "None";
    public string lastMessage = "";
    public List<string> lastNormalizedFields = new List<string>();

    public bool TryNormalize(string rawJson, string fallbackRawText, out VeriRenderTransaction transaction)
    {
        transaction = null;
        ResetLastError();
        lastNormalizedFields.Clear();

        if (string.IsNullOrWhiteSpace(rawJson))
        {
            SetError("JSONParse", "empty_json", "Builder JSON output is empty.");
            return false;
        }

        string cleanedJson = StripMarkdownFence(rawJson.Trim());
        VeriRenderFlatJson flat;
        try
        {
            flat = JsonUtility.FromJson<VeriRenderFlatJson>(cleanedJson);
        }
        catch (Exception exception)
        {
            SetError("JSONParse", "invalid_json", exception.Message);
            return false;
        }

        if (flat == null)
        {
            SetError("JSONParse", "invalid_json", "JsonUtility returned null.");
            return false;
        }

        string operationName = CanonicalOperationName(FirstNonEmpty(flat.op, flat.operation));
        if (string.IsNullOrWhiteSpace(operationName))
        {
            operationName = InferOperationFromIntent(flat.intent);
        }

        VeriRenderOperation operation = new VeriRenderOperation
        {
            operation_id = "op_001",
            op = operationName,
            object_id = flat.object_id,
            target = flat.target,
            category = flat.category,
            color = flat.color,
            direction = flat.direction,
            spatial_relation = flat.spatial_relation,
            anchor = flat.anchor
        };

        operation.rendering.color = flat.color;
        operation.animation.type = flat.animation;

        RepairApplyStyleOperationCompatibility(flat, operation);
        RepairOperationCompatibility(operation);
        RepairGroupOperationCompatibility(flat, operation);

        if (operation.op == "add_object")
        {
            NormalizeCreateOperation(flat, operation);
        }
        else if (operation.op == "move_object")
        {
            NormalizeMoveOperation(flat, fallbackRawText, operation);
        }
        else if (RequiresPronounRepair(operation.op))
        {
            RepairPronounTarget(flat, fallbackRawText, operation);
        }

        transaction = new VeriRenderTransaction
        {
            transaction_id = RepairString(flat.transaction_id, GenerateTransactionId(), "transaction_id"),
            raw_text = RepairString(flat.raw_text, fallbackRawText, "raw_text"),
            intent = RepairString(flat.intent, InferIntentFromOperation(operation.op), "intent"),
            target_objects = CopyTargetObjects(flat.target_objects),
            operations = new List<VeriRenderOperation> { operation }
        };

        RepairCoreTransactionFields(transaction, operation);

        if (rejectAmbiguousCategory && operation.op == "add_object" && !SupportedConcreteCategories.Contains(NormalizeToken(operation.category)))
        {
            SetError("Semantic", "ambiguous_category", "Cannot execute add_object with ambiguous category: " + operation.category);
            return false;
        }

        return true;
    }

    public VeriRenderValidationResult BuildFailureResult()
    {
        VeriRenderValidationResult result = VeriRenderValidationResult.Fail(lastErrorStage, lastErrorType, lastMessage);
        result.schemaValid = false;
        result.repairAttempted = lastNormalizedFields.Count > 0;
        result.repairSuccess = false;
        result.executionRefused = true;
        result.refusalReason = lastMessage;
        result.normalizedFields = string.Join("|", lastNormalizedFields.ToArray());
        return result;
    }

    private void NormalizeCreateOperation(VeriRenderFlatJson flat, VeriRenderOperation operation)
    {
        string category = NormalizeToken(operation.category);
        string target = NormalizeToken(operation.target);

        if (string.IsNullOrWhiteSpace(category) && IsConcreteCategory(target))
        {
            operation.category = target;
            operation.target = "";
            AddNormalizedField("operations[0].category");
            return;
        }

        if (!IsConcreteCategory(category) && IsConcreteCategory(target))
        {
            operation.object_id = string.IsNullOrWhiteSpace(operation.object_id) ? target + "_01" : operation.object_id;
            operation.category = target;
            operation.target = "";
            AddNormalizedField("operations[0].object_id");
            AddNormalizedField("operations[0].category");
        }
    }

    private void NormalizeMoveOperation(VeriRenderFlatJson flat, string fallbackRawText, VeriRenderOperation operation)
    {
        RepairPronounTarget(flat, fallbackRawText, operation);

        if (!string.IsNullOrWhiteSpace(operation.direction))
        {
            return;
        }

        string spatialDirection = NormalizeDirectionToken(flat.spatial_relation);
        if (!string.IsNullOrWhiteSpace(spatialDirection))
        {
            operation.direction = spatialDirection;
            AddNormalizedField("operations[0].direction");
            UnityEngine.Debug.Log("VeriRender-GS normalized spatial_relation to move direction: " + operation.direction);
            return;
        }

        string source = FirstNonEmpty(flat.raw_text, fallbackRawText);
        operation.direction = InferDirectionFromText(source);
        if (!string.IsNullOrWhiteSpace(operation.direction))
        {
            AddNormalizedField("operations[0].direction");
            UnityEngine.Debug.Log("VeriRender-GS inferred move direction from raw text: " + operation.direction);
        }
    }

    private void RepairPronounTarget(VeriRenderFlatJson flat, string fallbackRawText, VeriRenderOperation operation)
    {
        if (!string.IsNullOrWhiteSpace(operation.target) || !string.IsNullOrWhiteSpace(operation.object_id))
        {
            return;
        }

        string source = FirstNonEmpty(flat.raw_text, fallbackRawText);
        string pronoun = InferPronounReference(source);
        if (string.IsNullOrWhiteSpace(pronoun))
        {
            return;
        }

        operation.target = pronoun;
        AddNormalizedField("operations[0].target");
        UnityEngine.Debug.Log("VeriRender-GS inferred pronoun target from raw text: " + pronoun);
    }

    private string InferPronounReference(string text)
    {
        string normalized = " " + NormalizeToken(text) + " ";
        if (normalized.Contains(" it ")) return "it";
        if (normalized.Contains(" this ")) return "this";
        if (normalized.Contains(" that ")) return "that";
        if (normalized.Contains(" the object ")) return "the object";
        return "";
    }

    private string RepairString(string value, string fallback, string fieldName)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        AddNormalizedField(fieldName);
        return string.IsNullOrWhiteSpace(fallback) ? "" : fallback;
    }

    private void RepairCoreTransactionFields(VeriRenderTransaction transaction, VeriRenderOperation operation)
    {
        if (string.IsNullOrWhiteSpace(transaction.schema_version))
        {
            transaction.schema_version = "1.0";
            AddNormalizedField("schema_version");
        }

        if (transaction.target_objects == null)
        {
            transaction.target_objects = new List<string>();
            AddNormalizedField("target_objects");
        }

        string targetObject = FirstNonEmpty(operation.object_id, operation.target);
        if (!string.IsNullOrWhiteSpace(targetObject) && transaction.target_objects.Count == 0)
        {
            transaction.target_objects.Add(targetObject);
            AddNormalizedField("target_objects");
        }

        if (transaction.preconditions == null)
        {
            transaction.preconditions = new List<string>();
            AddNormalizedField("preconditions");
        }

        if (transaction.constraints == null)
        {
            transaction.constraints = new VeriRenderConstraints();
            AddNormalizedField("constraints");
        }

        if (transaction.rollback == null)
        {
            transaction.rollback = new VeriRenderRollback();
            AddNormalizedField("rollback");
        }

        if (transaction.metadata == null)
        {
            transaction.metadata = new VeriRenderMetadata();
            AddNormalizedField("metadata");
        }

        RepairPreconditions(transaction, operation);

        if (NormalizeToken(transaction.intent) == "modify_material" && NormalizeToken(operation.op) == "modify_light")
        {
            transaction.intent = "modify_light";
            AddNormalizedField("intent");
        }

        if (NormalizeToken(transaction.intent) != "group_objects" && NormalizeToken(operation.op) == "group_objects")
        {
            transaction.intent = "group_objects";
            AddNormalizedField("intent");
        }

        if (string.IsNullOrWhiteSpace(operation.operation_id))
        {
            operation.operation_id = "op_001";
            AddNormalizedField("operations[0].operation_id");
        }

        if (operation.rendering == null)
        {
            operation.rendering = new VeriRenderRendering();
            AddNormalizedField("operations[0].rendering");
        }

        if (string.IsNullOrWhiteSpace(operation.rendering.color) && !string.IsNullOrWhiteSpace(operation.color))
        {
            operation.rendering.color = operation.color;
            AddNormalizedField("operations[0].rendering.color");
        }

        transaction.metadata.repair_attempted = lastNormalizedFields.Count > 0;
        transaction.metadata.repair_success = true;
        transaction.metadata.normalized_fields = new List<string>(lastNormalizedFields);
    }

    private void RepairOperationCompatibility(VeriRenderOperation operation)
    {
        if (operation == null || NormalizeToken(operation.op) != "modify_material")
        {
            return;
        }

        string category = NormalizeToken(operation.category);
        string target = NormalizeToken(operation.target);
        if (!IsLightCategory(category) && !IsLightCollectionReference(target))
        {
            return;
        }

        operation.op = "modify_light";
        if (operation.rendering != null && string.IsNullOrWhiteSpace(operation.rendering.style) && !string.IsNullOrWhiteSpace(operation.color))
        {
            operation.rendering.style = operation.color;
        }

        AddNormalizedField("operations[0].op");
        AddNormalizedField("operations[0].rendering.style");
        UnityEngine.Debug.Log("VeriRender-GS repaired incompatible operation: modify_material + light target/category -> modify_light");
    }

    private void RepairApplyStyleOperationCompatibility(VeriRenderFlatJson flat, VeriRenderOperation operation)
    {
        if (operation == null)
        {
            return;
        }

        if (NormalizeToken(flat.intent) != "apply_style" || NormalizeToken(operation.op) != "set_postprocess")
        {
            return;
        }

        operation.op = "apply_style";
        if (operation.rendering != null && string.IsNullOrWhiteSpace(operation.rendering.style))
        {
            operation.rendering.style = FirstNonEmpty(operation.color, flat.color);
        }

        AddNormalizedField("operations[0].op");
        AddNormalizedField("operations[0].rendering.style");
        UnityEngine.Debug.Log("VeriRender-GS repaired apply_style transaction: set_postprocess -> apply_style");
    }

    private void RepairGroupOperationCompatibility(VeriRenderFlatJson flat, VeriRenderOperation operation)
    {
        if (operation == null)
        {
            return;
        }

        bool looksLikeGroup = NormalizeToken(operation.op) == "group_objects" ||
                              NormalizeToken(flat.intent) == "group_objects" ||
                              IsGroupingCategory(operation.category);

        if (!looksLikeGroup || !HasMultipleTargetObjects(flat))
        {
            return;
        }

        operation.op = "group_objects";
        operation.category = "group";
        if (string.IsNullOrWhiteSpace(operation.object_id))
        {
            operation.object_id = "group_01";
        }

        if (string.IsNullOrWhiteSpace(operation.target))
        {
            operation.target = flat.target_objects[0];
        }

        if (string.IsNullOrWhiteSpace(operation.anchor) && flat.target_objects.Count > 1)
        {
            operation.anchor = flat.target_objects[1];
        }

        AddNormalizedField("operations[0].op");
        AddNormalizedField("operations[0].category");
        AddNormalizedField("operations[0].object_id");
        AddNormalizedField("operations[0].target");
        AddNormalizedField("operations[0].anchor");
        UnityEngine.Debug.Log("VeriRender-GS repaired grouping transaction from structured target_objects.");
    }

    private void RepairPreconditions(VeriRenderTransaction transaction, VeriRenderOperation operation)
    {
        if (transaction.preconditions == null)
        {
            transaction.preconditions = new List<string>();
            AddNormalizedField("preconditions");
        }

        if (operation == null)
        {
            return;
        }

        string target = FirstNonEmpty(operation.target, operation.object_id);
        switch (NormalizeToken(operation.op))
        {
            case "add_object":
                AddPrecondition(transaction, "scene_can_add_object");
                break;
            case "move_object":
                if (!string.IsNullOrWhiteSpace(target))
                {
                    AddTargetExistencePreconditions(transaction, target);
                    AddPrecondition(transaction, "target_has_transform:" + target);
                    AddPrecondition(transaction, "target_has_collider:" + target);
                    AddPrecondition(transaction, "target_is_editable:" + target);
                }
                break;
            case "modify_material":
                if (!string.IsNullOrWhiteSpace(target))
                {
                    AddTargetExistencePreconditions(transaction, target);
                    AddPrecondition(transaction, "target_has_renderer:" + target);
                    AddPrecondition(transaction, "target_is_editable:" + target);
                }
                break;
            case "remove_object":
            case "place_relative":
            case "set_lod":
            case "edit_gaussian_color":
            case "add_gaussian_proxy":
            case "remove_gaussian_roi":
            case "repair_gaussian_roi":
            case "set_gaussian_interaction":
            case "rollback_object":
            case "preserve_state":
                if (!string.IsNullOrWhiteSpace(target))
                {
                    AddTargetExistencePreconditions(transaction, target);
                    AddPrecondition(transaction, "target_is_editable:" + target);
                }
                break;
            case "group_objects":
                if (!string.IsNullOrWhiteSpace(target) && !IsCollectionReference(target))
                {
                    AddTargetExistencePreconditions(transaction, target);
                    AddPrecondition(transaction, "target_is_editable:" + target);
                }
                break;
            case "modify_light":
                break;
        }
    }

    private void AddTargetExistencePreconditions(VeriRenderTransaction transaction, string target)
    {
        if (IsPronounReference(target))
        {
            AddPrecondition(transaction, "last_selected_object_exists");
            AddPrecondition(transaction, "last_selected_object_is_unique");
            return;
        }

        AddPrecondition(transaction, "target_exists:" + target);
    }

    private bool IsPronounReference(string value)
    {
        string normalized = NormalizeToken(value);
        return normalized == "it" || normalized == "this" || normalized == "that" || normalized == "the object" || normalized == "object";
    }

    private void AddPrecondition(VeriRenderTransaction transaction, string precondition)
    {
        if (string.IsNullOrWhiteSpace(precondition))
        {
            return;
        }

        foreach (string existing in transaction.preconditions)
        {
            if (NormalizeToken(existing) == NormalizeToken(precondition))
            {
                return;
            }
        }

        transaction.preconditions.Add(precondition);
        AddNormalizedField("preconditions");
    }

    private void AddNormalizedField(string fieldName)
    {
        if (!lastNormalizedFields.Contains(fieldName))
        {
            lastNormalizedFields.Add(fieldName);
        }
    }

    private string InferDirectionFromText(string text)
    {
        string normalized = NormalizeToken(text);
        if (normalized.Contains("left")) return "left";
        if (normalized.Contains("right")) return "right";
        if (normalized.Contains("up")) return "up";
        if (normalized.Contains("down")) return "down";
        if (normalized.Contains("forward")) return "forward";
        if (normalized.Contains("backward") || normalized.Contains("back")) return "back";
        return "";
    }

    private string NormalizeDirectionToken(string value)
    {
        switch (NormalizeToken(value))
        {
            case "left":
            case "right":
            case "up":
            case "down":
            case "forward":
                return NormalizeToken(value);
            case "back":
            case "backward":
                return "back";
            default:
                return "";
        }
    }

    private bool IsConcreteCategory(string value)
    {
        return SupportedConcreteCategories.Contains(NormalizeToken(value));
    }

    private bool IsGroupingCategory(string value)
    {
        string normalized = NormalizeToken(value);
        return normalized == "group" ||
               normalized == "furniture" ||
               normalized == "furniture_group" ||
               normalized == "object_group";
    }

    private bool IsCollectionReference(string value)
    {
        string normalized = NormalizeToken(value);
        return normalized == "furniture" ||
               normalized == "all_furniture" ||
               normalized == "decor" ||
               normalized == "decorations" ||
               normalized == "all_decor" ||
               normalized == "lights" ||
               normalized == "all_lights" ||
               normalized == "scene_lights";
    }

    private bool HasMultipleTargetObjects(VeriRenderFlatJson flat)
    {
        return flat != null && flat.target_objects != null && flat.target_objects.Count >= 2;
    }

    private List<string> CopyTargetObjects(List<string> targetObjects)
    {
        List<string> copied = new List<string>();
        if (targetObjects == null)
        {
            return copied;
        }

        foreach (string targetObject in targetObjects)
        {
            if (!string.IsNullOrWhiteSpace(targetObject))
            {
                copied.Add(targetObject);
            }
        }

        return copied;
    }

    private bool IsLightCategory(string value)
    {
        string normalized = NormalizeToken(value);
        return normalized == "light" ||
               normalized == "lights" ||
               normalized == "lamp" ||
               normalized == "ceiling_light" ||
               normalized == "desk_lamp" ||
               normalized == "floor_lamp" ||
               normalized.EndsWith("_light", StringComparison.Ordinal) ||
               normalized.EndsWith("_lamp", StringComparison.Ordinal);
    }

    private bool IsLightCollectionReference(string value)
    {
        string normalized = NormalizeToken(value);
        return normalized == "light" ||
               normalized == "lights" ||
               normalized == "all_lights" ||
               normalized == "scene_lights";
    }

    private bool RequiresPronounRepair(string operation)
    {
        switch (NormalizeToken(operation))
        {
            case "modify_material":
            case "remove_object":
            case "place_relative":
            case "group_objects":
            case "modify_light":
            case "set_lod":
            case "edit_gaussian_color":
            case "add_gaussian_proxy":
            case "remove_gaussian_roi":
            case "repair_gaussian_roi":
            case "set_gaussian_interaction":
            case "rollback_object":
            case "preserve_state":
                return true;
            default:
                return false;
        }
    }

    private string CanonicalOperationName(string operation)
    {
        switch (NormalizeToken(operation))
        {
            case "delete_object":
                return "remove_object";
            default:
                return NormalizeToken(operation);
        }
    }

    private string NormalizeToken(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
    }

    private string FirstNonEmpty(string first, string second)
    {
        return string.IsNullOrWhiteSpace(first) ? second : first;
    }

    private string InferOperationFromIntent(string intent)
    {
        switch (NormalizeToken(intent))
        {
            case "create_object":
                return "add_object";
            case "move_object":
                return "move_object";
            case "modify_material":
                return "modify_material";
            case "delete_object":
            case "remove_object":
                return "remove_object";
            case "place_relative":
                return "place_relative";
            case "group_objects":
                return "group_objects";
            case "modify_light":
                return "modify_light";
            case "apply_style":
                return "apply_style";
            case "set_postprocess":
                return "set_postprocess";
            case "set_lod":
                return "set_lod";
            case "edit_gaussian_color":
                return "edit_gaussian_color";
            case "add_gaussian_proxy":
                return "add_gaussian_proxy";
            case "remove_gaussian_roi":
                return "remove_gaussian_roi";
            case "repair_gaussian_roi":
                return "repair_gaussian_roi";
            case "set_gaussian_interaction":
                return "set_gaussian_interaction";
            case "undo":
                return "undo";
            case "rollback_object":
                return "rollback_object";
            case "preserve_state":
                return "preserve_state";
            default:
                return "";
        }
    }

    private string InferIntentFromOperation(string operation)
    {
        switch (NormalizeToken(operation))
        {
            case "add_object":
                return "create_object";
            case "move_object":
                return "move_object";
            case "modify_material":
                return "modify_material";
            case "remove_object":
                return "delete_object";
            case "place_relative":
                return "place_relative";
            case "group_objects":
                return "group_objects";
            case "modify_light":
                return "modify_light";
            case "apply_style":
                return "apply_style";
            case "set_postprocess":
                return "set_postprocess";
            case "set_lod":
                return "set_lod";
            case "edit_gaussian_color":
            case "add_gaussian_proxy":
            case "remove_gaussian_roi":
            case "repair_gaussian_roi":
            case "set_gaussian_interaction":
                return "gaussian_edit";
            case "undo":
            case "rollback_object":
            case "preserve_state":
                return "consistency_edit";
            default:
                return "unknown";
        }
    }

    private string StripMarkdownFence(string value)
    {
        if (!value.StartsWith("```"))
        {
            return value;
        }

        int firstNewline = value.IndexOf('\n');
        int lastFence = value.LastIndexOf("```", StringComparison.Ordinal);
        if (firstNewline >= 0 && lastFence > firstNewline)
        {
            return value.Substring(firstNewline + 1, lastFence - firstNewline - 1).Trim();
        }

        return value;
    }

    private string GenerateTransactionId()
    {
        return "tx_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
    }

    private void ResetLastError()
    {
        lastErrorStage = "None";
        lastErrorType = "None";
        lastMessage = "";
    }

    private void SetError(string stage, string type, string message)
    {
        lastErrorStage = stage;
        lastErrorType = type;
        lastMessage = message;
    }
}
