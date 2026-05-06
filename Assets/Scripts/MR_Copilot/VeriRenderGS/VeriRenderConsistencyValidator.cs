using System.Collections.Generic;
using UnityEngine;

public class VeriRenderConsistencyValidator : MonoBehaviour
{
    public bool rejectDuplicateObjectIds = true;

    public VeriRenderValidationResult ValidateScene(VeriRenderSceneGraph sceneGraph)
    {
        if (!rejectDuplicateObjectIds)
        {
            return VeriRenderValidationResult.Ok();
        }

        Dictionary<string, string> owners = new Dictionary<string, string>();
        VeriRenderObjectId[] objectIds = FindObjectsOfType<VeriRenderObjectId>();
        foreach (VeriRenderObjectId objectId in objectIds)
        {
            if (objectId == null || string.IsNullOrWhiteSpace(objectId.object_id))
            {
                continue;
            }

            string normalized = objectId.object_id.Trim().ToLowerInvariant();
            string ownerName = objectId.gameObject.name;
            if (owners.ContainsKey(normalized))
            {
                return VeriRenderValidationResult.Fail(
                    "Consistency",
                    "duplicate_object_id",
                    "Duplicate object_id found: " + objectId.object_id + " on " + owners[normalized] + " and " + ownerName)
                    .WithReport(
                        "Consistency Validator",
                        "",
                        "Regenerate or remap duplicate object IDs, then refresh SceneGraph and Memory.");
            }

            owners.Add(normalized, ownerName);
        }

        return VeriRenderValidationResult.Ok();
    }
}
