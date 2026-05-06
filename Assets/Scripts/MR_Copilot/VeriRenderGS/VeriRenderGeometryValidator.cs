using UnityEngine;

public class VeriRenderGeometryValidator : MonoBehaviour
{
    public Vector3 minBounds = new Vector3(-10.0f, 0.0f, -10.0f);
    public Vector3 maxBounds = new Vector3(10.0f, 10.0f, 10.0f);
    public float defaultMoveDistance = 1.0f;

    public VeriRenderValidationResult ValidateOperation(VeriRenderOperation operation, VeriRenderSceneGraph sceneGraph)
    {
        if (operation == null || operation.op != "move_object")
        {
            return VeriRenderValidationResult.Ok();
        }

        string target = string.IsNullOrWhiteSpace(operation.target) ? operation.object_id : operation.target;
        GameObject obj = sceneGraph.FindObject(target);
        if (obj == null)
        {
            return VeriRenderValidationResult.Ok();
        }

        Vector3 delta = operation.transform != null ? operation.transform.ToVector3() : Vector3.zero;
        if (delta == Vector3.zero)
        {
            delta = DirectionToVector(operation.direction) * defaultMoveDistance;
        }

        Vector3 nextPosition = obj.transform.position + delta;
        if (!IsWithinBounds(nextPosition))
        {
            return VeriRenderValidationResult.Fail(
                "Geometry",
                "out_of_bounds",
                "Move operation would place target outside configured bounds: " + nextPosition)
                .WithReport(
                    "Geometry Validator",
                    operation.operation_id,
                    "Clamp the transform into bounds or reduce the move distance.");
        }

        return VeriRenderValidationResult.Ok();
    }

    private bool IsWithinBounds(Vector3 position)
    {
        return position.x >= minBounds.x && position.x <= maxBounds.x &&
               position.y >= minBounds.y && position.y <= maxBounds.y &&
               position.z >= minBounds.z && position.z <= maxBounds.z;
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
}
