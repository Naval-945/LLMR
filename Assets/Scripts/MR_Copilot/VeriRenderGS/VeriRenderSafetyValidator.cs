using UnityEngine;

public class VeriRenderSafetyValidator : MonoBehaviour
{
    public bool protectSystemObjects = true;

    public VeriRenderValidationResult ValidateOperation(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        if (!protectSystemObjects || operation == null)
        {
            return VeriRenderValidationResult.Ok();
        }

        if (!RequiresEditableTarget(operation.op))
        {
            return VeriRenderValidationResult.Ok();
        }

        string target = string.IsNullOrWhiteSpace(operation.target) ? operation.object_id : operation.target;
        GameObject obj = sceneGraph.FindObject(target);
        if (obj == null)
        {
            return VeriRenderValidationResult.Ok();
        }

        if (IsSystemObject(obj))
        {
            return VeriRenderValidationResult.Fail(
                "Safety",
                "protected_system_object",
                "System object cannot be modified by a scene edit transaction: " + obj.name)
                .WithReport(
                    "Safety Validator",
                    operation.operation_id,
                    "Select an editable scene object instead of a camera, light, canvas, manager, or compiler object.");
        }

        return VeriRenderValidationResult.Ok();
    }

    private bool RequiresEditableTarget(string operation)
    {
        switch (operation)
        {
            case "move_object":
            case "remove_object":
            case "place_relative":
            case "modify_material":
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
}
