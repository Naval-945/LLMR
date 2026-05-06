using UnityEngine;

public class VeriRenderPhysicsValidator : MonoBehaviour
{
    public bool requireColliderForEditableTargets = true;

    public VeriRenderValidationResult ValidateOperation(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        if (!requireColliderForEditableTargets || operation == null)
        {
            return VeriRenderValidationResult.Ok();
        }

        if (!RequiresEditableCollider(operation.op))
        {
            return VeriRenderValidationResult.Ok();
        }

        string target = string.IsNullOrWhiteSpace(operation.target) ? operation.object_id : operation.target;
        GameObject obj = sceneGraph.FindObject(target);
        if (obj == null)
        {
            return VeriRenderValidationResult.Ok();
        }

        if (obj.GetComponent<Collider>() == null)
        {
            return VeriRenderValidationResult.Fail(
                "Physics",
                "missing_collider",
                "Editable target requires a collider for proxy physics: " + target)
                .WithReport(
                    "Physics Validator",
                    operation.operation_id,
                    "Add a Collider component or refit a collider from the visual bounds.");
        }

        return VeriRenderValidationResult.Ok();
    }

    private bool RequiresEditableCollider(string operation)
    {
        switch (operation)
        {
            case "move_object":
            case "remove_object":
            case "place_relative":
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
}
