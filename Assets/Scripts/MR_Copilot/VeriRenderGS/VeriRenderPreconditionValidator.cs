using System;
using UnityEngine;

public class VeriRenderPreconditionValidator : MonoBehaviour
{
    public VeriRenderReferenceResolver referenceResolver;
    public VeriRenderMemory memory;

    public VeriRenderValidationResult Validate(VeriRenderTransaction transaction, VeriRenderSceneGraph sceneGraph)
    {
        if (transaction == null || transaction.preconditions == null || transaction.preconditions.Count == 0)
        {
            return VeriRenderValidationResult.Ok("No preconditions declared.");
        }

        EnsureComponents();

        foreach (string precondition in transaction.preconditions)
        {
            VeriRenderValidationResult result = ValidatePrecondition(precondition, sceneGraph);
            if (!result.success)
            {
                return result;
            }
        }

        return VeriRenderValidationResult.Ok("Preconditions satisfied.");
    }

    private VeriRenderValidationResult ValidatePrecondition(string precondition, VeriRenderSceneGraph sceneGraph)
    {
        if (string.IsNullOrWhiteSpace(precondition))
        {
            return VeriRenderValidationResult
                .Fail("Precondition", "empty_precondition", "Precondition cannot be empty.")
                .WithReport("Precondition Validator", "", "Remove the empty precondition or regenerate the TSGT transaction.");
        }

        string key;
        string value;
        SplitPrecondition(precondition, out key, out value);

        switch (Normalize(key))
        {
            case "scene_can_add_object":
                return VeriRenderValidationResult.Ok("Scene can add object.");
            case "target_exists":
                return ValidateTarget(precondition, value, sceneGraph, obj => true, "target_not_found", "Target object does not exist: ");
            case "target_has_transform":
                return ValidateTarget(precondition, value, sceneGraph, obj => obj.transform != null, "missing_transform", "Target object has no transform: ");
            case "target_has_renderer":
                return ValidateTarget(precondition, value, sceneGraph, obj => obj.GetComponentInChildren<Renderer>() != null, "missing_renderer", "Target object has no renderer: ");
            case "target_has_collider":
                return ValidateTarget(precondition, value, sceneGraph, obj => obj.GetComponent<Collider>() != null, "missing_collider", "Target object has no collider: ");
            case "target_is_editable":
                return ValidateTarget(precondition, value, sceneGraph, obj => !IsSystemObject(obj), "protected_system_object", "Target object is protected: ");
            case "last_selected_object_exists":
                return ValidateLastSelectedExists(sceneGraph);
            case "last_selected_object_is_unique":
                return ValidateLastSelectedUnique();
            default:
                return VeriRenderValidationResult
                    .Fail("Precondition", "unsupported_precondition", "Unsupported precondition: " + precondition)
                    .WithReport("Precondition Validator", "", "Use a supported precondition key or repair the transaction schema.");
        }
    }

    private VeriRenderValidationResult ValidateLastSelectedExists(VeriRenderSceneGraph sceneGraph)
    {
        if (memory == null || string.IsNullOrWhiteSpace(memory.last_selected_object_id))
        {
            return BuildClarificationFailure(
                "no_last_selected_object",
                "No last selected object exists for pronoun reference.");
        }

        GameObject obj = sceneGraph.FindObject(memory.last_selected_object_id);
        if (obj == null)
        {
            return BuildClarificationFailure(
                "last_selected_object_not_found",
                "Last selected object is no longer present: " + memory.last_selected_object_id);
        }

        return VeriRenderValidationResult.Ok("Last selected object exists: " + memory.last_selected_object_id);
    }

    private VeriRenderValidationResult ValidateLastSelectedUnique()
    {
        if (memory == null || string.IsNullOrWhiteSpace(memory.last_selected_object_id))
        {
            return BuildClarificationFailure(
                "no_last_selected_object",
                "No last selected object exists for pronoun reference.");
        }

        int count = 0;
        foreach (VeriRenderMemoryEntry entry in memory.entries)
        {
            if (string.Equals(entry.object_id, memory.last_selected_object_id, StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }
        }

        if (count > 1)
        {
            return BuildClarificationFailure(
                "ambiguous_last_selected_object",
                "Last selected object id appears multiple times in memory: " + memory.last_selected_object_id);
        }

        return VeriRenderValidationResult.Ok("Last selected object is unique: " + memory.last_selected_object_id);
    }

    private VeriRenderValidationResult BuildClarificationFailure(string errorType, string message)
    {
        VeriRenderValidationResult result = VeriRenderValidationResult.Fail("Precondition", errorType, message);
        result.clarificationRequired = true;
        result.executionRefused = true;
        result.refusalReason = message;
        result.WithReport("Precondition Validator", "", SuggestedRepairFor(errorType));
        return result;
    }

    private VeriRenderValidationResult ValidateTarget(
        string precondition,
        string reference,
        VeriRenderSceneGraph sceneGraph,
        Func<GameObject, bool> predicate,
        string errorType,
        string messagePrefix)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return VeriRenderValidationResult
                .Fail("Precondition", "missing_precondition_target", "Precondition target is missing: " + precondition)
                .WithReport("Precondition Validator", "", "Add a target reference to the precondition or repair the operation target.");
        }

        string objectId;
        if (!referenceResolver.TryResolve(reference, sceneGraph, out objectId))
        {
            VeriRenderValidationResult failure = referenceResolver.BuildFailureResult();
            failure.errorStage = "Precondition";
            failure.WithReport("Precondition Validator", "", SuggestedRepairFor(failure.errorType));
            return failure;
        }

        GameObject obj = sceneGraph.FindObject(objectId);
        if (obj == null || !predicate(obj))
        {
            return VeriRenderValidationResult
                .Fail("Precondition", errorType, messagePrefix + reference)
                .WithReport("Precondition Validator", "", SuggestedRepairFor(errorType));
        }

        return VeriRenderValidationResult.Ok("Precondition satisfied: " + precondition);
    }

    private string SuggestedRepairFor(string errorType)
    {
        switch (errorType)
        {
            case "missing_collider":
                return "Add or refit a collider for the target before executing.";
            case "missing_renderer":
                return "Select a renderable target or add a Renderer component.";
            case "missing_transform":
                return "Select a GameObject with a valid Transform.";
            case "protected_system_object":
                return "Choose an editable scene object instead of a system object.";
            case "target_not_found":
                return "Ask the user to specify an existing object_id or alias.";
            case "no_last_selected_object":
            case "last_selected_object_not_found":
                return "Ask the user to clarify the target object.";
            case "ambiguous_last_selected_object":
                return "Ask the user to choose one object_id.";
            default:
                return "Repair or clarify the precondition before execution.";
        }
    }

    private void SplitPrecondition(string precondition, out string key, out string value)
    {
        int separator = precondition.IndexOf(':');
        if (separator < 0)
        {
            key = precondition;
            value = "";
            return;
        }

        key = precondition.Substring(0, separator);
        value = precondition.Substring(separator + 1);
    }

    private bool IsSystemObject(GameObject obj)
    {
        if (obj.GetComponent<VeriRenderObjectId>() != null)
        {
            string editableName = obj.name.ToLowerInvariant();
            return editableName.Contains("manager") || editableName.Contains("compiler") || editableName.Contains("gpt-module");
        }

        string lowerName = obj.name.ToLowerInvariant();
        if (lowerName.Contains("camera") ||
            lowerName.Contains("light") ||
            lowerName.Contains("canvas") ||
            lowerName.Contains("eventsystem") ||
            lowerName.Contains("manager") ||
            lowerName.Contains("compiler") ||
            lowerName.Contains("gpt-module"))
        {
            return true;
        }

        return obj.GetComponent<Camera>() != null ||
               obj.GetComponent<Light>() != null ||
               obj.GetComponent<Canvas>() != null;
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
    }

    private void EnsureComponents()
    {
        if (referenceResolver == null)
        {
            referenceResolver = GetComponent<VeriRenderReferenceResolver>();
            if (referenceResolver == null) referenceResolver = gameObject.AddComponent<VeriRenderReferenceResolver>();
        }

        if (memory == null)
        {
            memory = GetComponent<VeriRenderMemory>();
            if (memory == null) memory = gameObject.AddComponent<VeriRenderMemory>();
        }
    }
}
