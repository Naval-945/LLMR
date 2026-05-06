using System.Collections.Generic;
using UnityEngine;

public class VeriRenderValidator : MonoBehaviour
{
    public VeriRenderPreconditionValidator preconditionValidator;
    public VeriRenderGeometryValidator geometryValidator;
    public VeriRenderPhysicsValidator physicsValidator;
    public VeriRenderRenderBudgetValidator renderBudgetValidator;
    public VeriRenderSafetyValidator safetyValidator;
    public VeriRenderConsistencyValidator consistencyValidator;
    public VeriRenderReferenceResolver referenceResolver;
    public VeriRenderObjectLibrary objectLibrary;

    private static readonly HashSet<string> AllowedOperations = new HashSet<string>
    {
        "add_object",
        "move_object",
        "remove_object",
        "place_relative",
        "group_objects",
        "modify_material",
        "modify_light",
        "apply_style",
        "set_postprocess",
        "set_lod",
        "edit_gaussian_color",
        "add_gaussian_proxy",
        "remove_gaussian_roi",
        "repair_gaussian_roi",
        "set_gaussian_interaction",
        "undo",
        "rollback_object",
        "preserve_state"
    };

    private static readonly HashSet<string> AllowedCategories = new HashSet<string>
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
        "lamp",
        "rug",
        "plant",
        "picture_frame",
        "book",
        "cup",
        "cube",
        "sphere",
        "cylinder",
        "group"
    };

    public VeriRenderValidationResult Validate(VeriRenderTransaction transaction, VeriRenderSceneGraph sceneGraph)
    {
        EnsureComponents();

        if (transaction == null)
        {
            return VeriRenderValidationResult.Fail("Schema", "null_transaction", "Transaction JSON could not be parsed.");
        }

        VeriRenderValidationResult schemaResult = ValidateSchema(transaction);
        if (!schemaResult.success)
        {
            return schemaResult;
        }

        referenceResolver.BeginTransaction(transaction.transaction_id);

        if (string.IsNullOrWhiteSpace(transaction.intent))
        {
            return VeriRenderValidationResult.Fail("Schema", "missing_intent", "Transaction intent is required.");
        }

        if (transaction.operations == null || transaction.operations.Count == 0)
        {
            return VeriRenderValidationResult.Fail("Schema", "missing_operations", "At least one operation is required.");
        }

        VeriRenderValidationResult preconditionResult = preconditionValidator.Validate(transaction, sceneGraph);
        if (!preconditionResult.success)
        {
            ApplyMetadata(preconditionResult, transaction);
            return preconditionResult;
        }

        VeriRenderValidationResult consistencyResult = consistencyValidator.ValidateScene(sceneGraph);
        if (!consistencyResult.success)
        {
            ApplyMetadata(consistencyResult, transaction);
            return consistencyResult;
        }

        VeriRenderValidationResult budgetResult = renderBudgetValidator.ValidateTransaction(transaction, sceneGraph);
        if (!budgetResult.success)
        {
            ApplyMetadata(budgetResult, transaction);
            return budgetResult;
        }

        foreach (VeriRenderOperation operation in transaction.operations)
        {
            VeriRenderValidationResult result = ValidateOperation(transaction, operation, sceneGraph);
            if (!result.success)
            {
                ApplyMetadata(result, transaction);
                return result;
            }

            VeriRenderValidationResult safetyResult = safetyValidator.ValidateOperation(operation, sceneGraph);
            if (!safetyResult.success)
            {
                ApplyMetadata(safetyResult, transaction);
                return safetyResult;
            }

            VeriRenderValidationResult geometryResult = geometryValidator.ValidateOperation(operation, sceneGraph);
            if (!geometryResult.success)
            {
                ApplyMetadata(geometryResult, transaction);
                return geometryResult;
            }

            VeriRenderValidationResult physicsResult = physicsValidator.ValidateOperation(operation, sceneGraph);
            if (!physicsResult.success)
            {
                ApplyMetadata(physicsResult, transaction);
                return physicsResult;
            }
        }

        VeriRenderValidationResult ok = VeriRenderValidationResult.Ok();
        ApplyMetadata(ok, transaction);
        return ok;
    }

    private VeriRenderValidationResult ValidateSchema(VeriRenderTransaction transaction)
    {
        if (string.IsNullOrWhiteSpace(transaction.transaction_id))
        {
            return BuildSchemaFailure(transaction, "missing_transaction_id", "TSGT transaction_id is required.", "Regenerate or repair the transaction_id before validation.");
        }

        if (transaction.target_objects == null)
        {
            return BuildSchemaFailure(transaction, "missing_target_objects", "TSGT target_objects list is required.", "Repair target_objects from operation targets.");
        }

        if (string.IsNullOrWhiteSpace(transaction.intent))
        {
            return BuildSchemaFailure(transaction, "missing_intent", "TSGT intent is required.", "Infer intent from the operation or ask the model to regenerate the transaction.");
        }

        if (transaction.preconditions == null)
        {
            return BuildSchemaFailure(transaction, "missing_preconditions", "TSGT preconditions list is required.", "Repair preconditions from operation type.");
        }

        if (transaction.operations == null || transaction.operations.Count == 0)
        {
            return BuildSchemaFailure(transaction, "missing_operations", "TSGT operations list must contain at least one operation.", "Ask the model to regenerate at least one executable operation.");
        }

        if (transaction.constraints == null)
        {
            return BuildSchemaFailure(transaction, "missing_constraints", "TSGT constraints are required.", "Repair constraints with safe defaults.");
        }

        if (transaction.rollback == null)
        {
            return BuildSchemaFailure(transaction, "missing_rollback", "TSGT rollback policy is required.", "Repair rollback with snapshot strategy.");
        }

        for (int i = 0; i < transaction.operations.Count; i++)
        {
            VeriRenderOperation operation = transaction.operations[i];
            if (operation == null)
            {
                return BuildSchemaFailure(transaction, "null_operation", "TSGT operation cannot be null.", "Regenerate the TSGT transaction without null operations.");
            }

            if (string.IsNullOrWhiteSpace(operation.operation_id))
            {
                operation.operation_id = "op_" + (i + 1).ToString("000");
                MarkRepair(transaction, "operations[" + i + "].operation_id");
            }
        }

        VeriRenderValidationResult result = VeriRenderValidationResult.Ok("TSGT schema validation passed.");
        ApplyMetadata(result, transaction);
        result.schemaValid = true;
        return result;
    }

    private VeriRenderValidationResult BuildSchemaFailure(VeriRenderTransaction transaction, string errorType, string message, string suggestedRepair)
    {
        VeriRenderValidationResult result = VeriRenderValidationResult.Fail("Schema", errorType, message);
        ApplyMetadata(result, transaction);
        result.schemaValid = false;
        result.executionRefused = true;
        result.refusalReason = message;
        result.severity = "error";
        result.validatorName = "Schema Validator";
        result.suggestedRepair = suggestedRepair;
        return result;
    }

    private void MarkRepair(VeriRenderTransaction transaction, string fieldName)
    {
        if (transaction.metadata == null)
        {
            transaction.metadata = new VeriRenderMetadata();
        }

        if (transaction.metadata.normalized_fields == null)
        {
            transaction.metadata.normalized_fields = new List<string>();
        }

        if (!transaction.metadata.normalized_fields.Contains(fieldName))
        {
            transaction.metadata.normalized_fields.Add(fieldName);
        }

        transaction.metadata.repair_attempted = true;
        transaction.metadata.repair_success = true;
    }

    private void ApplyMetadata(VeriRenderValidationResult result, VeriRenderTransaction transaction)
    {
        if (transaction == null || transaction.metadata == null)
        {
            return;
        }

        result.repairAttempted = transaction.metadata.repair_attempted;
        result.repairSuccess = transaction.metadata.repair_success;
        result.clarificationRequired = transaction.metadata.clarification_required || result.clarificationRequired || IsClarificationError(result.errorType);
        result.executionRefused = transaction.metadata.execution_refused || result.executionRefused || !result.success;
        result.refusalReason = !string.IsNullOrWhiteSpace(result.refusalReason)
            ? result.refusalReason
            : !string.IsNullOrWhiteSpace(transaction.metadata.refusal_reason)
                ? transaction.metadata.refusal_reason
                : !result.success
                    ? result.message
                    : "";
        result.normalizedFields = transaction.metadata.normalized_fields == null ? "" : string.Join("|", transaction.metadata.normalized_fields.ToArray());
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

    private string SuggestedReferenceRepair(string errorType)
    {
        switch (errorType)
        {
            case "missing_target":
                return "Repair the transaction with a target or ask the user to specify one.";
            case "no_last_selected_object":
                return "Ask the user to specify the object instead of using a pronoun.";
            case "ambiguous_target":
                return "Ask the user to choose one matching object_id.";
            case "target_not_found":
                return "Ask for an existing object_id or create the target first.";
            default:
                return "Clarify or repair the object reference.";
        }
    }

    private void EnsureComponents()
    {
        if (preconditionValidator == null)
        {
            preconditionValidator = GetComponent<VeriRenderPreconditionValidator>();
            if (preconditionValidator == null) preconditionValidator = gameObject.AddComponent<VeriRenderPreconditionValidator>();
        }

        if (geometryValidator == null)
        {
            geometryValidator = GetComponent<VeriRenderGeometryValidator>();
            if (geometryValidator == null) geometryValidator = gameObject.AddComponent<VeriRenderGeometryValidator>();
        }

        if (physicsValidator == null)
        {
            physicsValidator = GetComponent<VeriRenderPhysicsValidator>();
            if (physicsValidator == null) physicsValidator = gameObject.AddComponent<VeriRenderPhysicsValidator>();
        }

        if (renderBudgetValidator == null)
        {
            renderBudgetValidator = GetComponent<VeriRenderRenderBudgetValidator>();
            if (renderBudgetValidator == null) renderBudgetValidator = gameObject.AddComponent<VeriRenderRenderBudgetValidator>();
        }

        if (safetyValidator == null)
        {
            safetyValidator = GetComponent<VeriRenderSafetyValidator>();
            if (safetyValidator == null) safetyValidator = gameObject.AddComponent<VeriRenderSafetyValidator>();
        }

        if (consistencyValidator == null)
        {
            consistencyValidator = GetComponent<VeriRenderConsistencyValidator>();
            if (consistencyValidator == null) consistencyValidator = gameObject.AddComponent<VeriRenderConsistencyValidator>();
        }

        if (referenceResolver == null)
        {
            referenceResolver = GetComponent<VeriRenderReferenceResolver>();
            if (referenceResolver == null) referenceResolver = gameObject.AddComponent<VeriRenderReferenceResolver>();
        }

        if (objectLibrary == null)
        {
            objectLibrary = GetComponent<VeriRenderObjectLibrary>();
            if (objectLibrary == null) objectLibrary = gameObject.AddComponent<VeriRenderObjectLibrary>();
        }
    }

    private VeriRenderValidationResult ValidateOperation(VeriRenderTransaction transaction, VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        if (operation == null || string.IsNullOrWhiteSpace(operation.op))
        {
            return VeriRenderValidationResult
                .Fail("Schema", "missing_operation", "Operation op is required.")
                .WithReport("Schema Validator", operation == null ? "" : operation.operation_id, "Regenerate the TSGT operation with a supported op field.");
        }

        if (string.IsNullOrWhiteSpace(operation.color) && operation.rendering != null && !string.IsNullOrWhiteSpace(operation.rendering.color))
        {
            operation.color = operation.rendering.color;
        }

        if (!AllowedOperations.Contains(operation.op))
        {
            return VeriRenderValidationResult
                .Fail("Schema", "unsupported_operation", "Unsupported operation: " + operation.op)
                .WithReport("Schema Validator", operation.operation_id, "Use a supported operation or implement the operation before execution.");
        }

        if (operation.op == "add_object")
        {
            if (string.IsNullOrWhiteSpace(operation.category))
            {
                return VeriRenderValidationResult
                    .Fail("Semantic", "missing_category", "add_object requires category.")
                    .WithReport("Semantic Validator", operation.operation_id, "Repair add_object with a concrete category such as cube, sphere, or cylinder.");
            }

            string normalizedCategory = operation.category.ToLowerInvariant();
            bool supportedByLibrary = objectLibrary != null && objectLibrary.IsSupportedCategory(normalizedCategory);
            if (!AllowedCategories.Contains(normalizedCategory) && !supportedByLibrary)
            {
                return VeriRenderValidationResult
                    .Fail("Semantic", "unsupported_category", "Unsupported category: " + operation.category)
                    .WithReport("Semantic Validator", operation.operation_id, "Map the category to a supported asset or add it to the asset library.");
            }
        }

        if (operation.op == "group_objects")
        {
            return ValidateAndResolveGroupTargets(transaction, operation, sceneGraph);
        }

        if (RequiresTargetResolution(operation.op))
        {
            string target = string.IsNullOrWhiteSpace(operation.target) ? operation.object_id : operation.target;
            string resolvedObjectId;
            if (!referenceResolver.TryResolve("target", target, sceneGraph, out resolvedObjectId))
            {
                return referenceResolver
                    .BuildFailureResult()
                    .WithReport("Reference Resolver", operation.operation_id, SuggestedReferenceRepair(referenceResolver.lastErrorType));
            }

            operation.raw_target = string.IsNullOrWhiteSpace(operation.raw_target) ? target : operation.raw_target;
            operation.target = resolvedObjectId;
            UpdateResolvedTargetObjects(transaction, operation.raw_target, resolvedObjectId);
        }

        if (!string.IsNullOrWhiteSpace(operation.anchor))
        {
            string rawAnchor = operation.anchor;
            string resolvedAnchorId;
            if (!referenceResolver.TryResolve("anchor", rawAnchor, sceneGraph, out resolvedAnchorId))
            {
                return referenceResolver
                    .BuildFailureResult()
                    .WithReport("Reference Resolver", operation.operation_id, SuggestedReferenceRepair(referenceResolver.lastErrorType));
            }

            operation.raw_anchor = string.IsNullOrWhiteSpace(operation.raw_anchor) ? rawAnchor : operation.raw_anchor;
            operation.anchor = resolvedAnchorId;
            AddResolvedTargetObject(transaction, resolvedAnchorId);
        }

        return VeriRenderValidationResult.Ok("Operation valid: " + operation.op);
    }

    private VeriRenderValidationResult ValidateAndResolveGroupTargets(VeriRenderTransaction transaction, VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        List<string> rawReferences = CollectGroupReferences(transaction, operation);
        if (rawReferences.Count == 0)
        {
            return VeriRenderValidationResult
                .Fail("Reference", "missing_target", "group_objects requires at least two target objects.")
                .WithReport("Reference Resolver", operation.operation_id, "Repair target_objects with the objects to group.");
        }

        List<string> resolvedObjectIds = new List<string>();
        foreach (string rawReference in rawReferences)
        {
            List<string> collectionMatches = sceneGraph.FindObjectIdsByCollectionReference(rawReference);
            if (collectionMatches.Count > 0)
            {
                foreach (string objectId in collectionMatches)
                {
                    AddUnique(resolvedObjectIds, objectId);
                }
                continue;
            }

            string resolvedObjectId;
            if (!referenceResolver.TryResolve("group_member", rawReference, sceneGraph, out resolvedObjectId))
            {
                return referenceResolver
                    .BuildFailureResult()
                    .WithReport("Reference Resolver", operation.operation_id, SuggestedReferenceRepair(referenceResolver.lastErrorType));
            }

            AddUnique(resolvedObjectIds, resolvedObjectId);
        }

        if (resolvedObjectIds.Count < 2)
        {
            return VeriRenderValidationResult
                .Fail("Semantic", "insufficient_group_members", "group_objects requires at least two resolved objects.")
                .WithReport("Semantic Validator", operation.operation_id, "Select two or more concrete object_id values or a collection with at least two objects.");
        }

        transaction.target_objects = resolvedObjectIds;
        operation.raw_target = string.IsNullOrWhiteSpace(operation.raw_target) ? operation.target : operation.raw_target;
        operation.raw_anchor = string.IsNullOrWhiteSpace(operation.raw_anchor) ? operation.anchor : operation.raw_anchor;
        operation.target = resolvedObjectIds[0];
        operation.anchor = resolvedObjectIds[1];
        MarkRepair(transaction, "target_objects");
        MarkRepair(transaction, "operations[0].target");
        MarkRepair(transaction, "operations[0].anchor");
        return VeriRenderValidationResult.Ok("Operation valid: " + operation.op);
    }

    private List<string> CollectGroupReferences(VeriRenderTransaction transaction, VeriRenderOperation operation)
    {
        List<string> references = new List<string>();
        if (transaction != null && transaction.target_objects != null)
        {
            foreach (string targetObject in transaction.target_objects)
            {
                AddUnique(references, targetObject);
            }
        }

        AddUnique(references, operation.target);
        AddUnique(references, operation.anchor);
        return references;
    }

    private bool RequiresTargetResolution(string operation)
    {
        switch (operation)
        {
            case "move_object":
            case "remove_object":
            case "place_relative":
            case "group_objects":
            case "modify_material":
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

    private void UpdateResolvedTargetObjects(VeriRenderTransaction transaction, string rawReference, string resolvedObjectId)
    {
        if (transaction == null)
        {
            return;
        }

        if (transaction.target_objects == null)
        {
            transaction.target_objects = new List<string>();
        }

        for (int i = 0; i < transaction.target_objects.Count; i++)
        {
            if (string.Equals(transaction.target_objects[i], rawReference, System.StringComparison.OrdinalIgnoreCase))
            {
                transaction.target_objects[i] = resolvedObjectId;
                return;
            }
        }

        AddResolvedTargetObject(transaction, resolvedObjectId);
    }

    private void AddResolvedTargetObject(VeriRenderTransaction transaction, string resolvedObjectId)
    {
        if (transaction == null || string.IsNullOrWhiteSpace(resolvedObjectId))
        {
            return;
        }

        if (transaction.target_objects == null)
        {
            transaction.target_objects = new List<string>();
        }

        foreach (string existing in transaction.target_objects)
        {
            if (string.Equals(existing, resolvedObjectId, System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        transaction.target_objects.Add(resolvedObjectId);
    }

    private void AddUnique(List<string> values, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        foreach (string existing in values)
        {
            if (string.Equals(existing, value, System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        values.Add(value);
    }
}
