using UnityEngine;

public class VeriRenderRenderBudgetValidator : MonoBehaviour
{
    public int maxSceneObjects = 200;
    public int maxLights = 8;
    public int maxOperationsPerTransaction = 10;

    public VeriRenderValidationResult ValidateTransaction(VeriRenderTransaction transaction, VeriRenderSceneGraph sceneGraph)
    {
        if (transaction == null || transaction.operations == null)
        {
            return VeriRenderValidationResult.Ok();
        }

        if (transaction.operations.Count > maxOperationsPerTransaction)
        {
            return VeriRenderValidationResult.Fail(
                "RenderBudget",
                "too_many_operations",
                "Transaction operation count exceeds render budget: " + transaction.operations.Count)
                .WithReport(
                    "Render Budget Validator",
                    "",
                    "Split the transaction into smaller batches or use progressive execution.");
        }

        int projectedObjects = sceneGraph.nodes.Count;
        foreach (VeriRenderOperation operation in transaction.operations)
        {
            if (operation != null && operation.op == "add_object")
            {
                projectedObjects++;
            }
        }

        if (projectedObjects > maxSceneObjects)
        {
            return VeriRenderValidationResult.Fail(
                "RenderBudget",
                "too_many_scene_objects",
                "Projected scene object count exceeds render budget: " + projectedObjects)
                .WithReport(
                    "Render Budget Validator",
                    "",
                    "Reduce object count, simplify the scene, or execute in smaller stages.");
        }

        int lightCount = FindObjectsOfType<Light>().Length;
        if (lightCount > maxLights)
        {
            return VeriRenderValidationResult.Fail(
                "RenderBudget",
                "too_many_lights",
                "Scene light count exceeds render budget: " + lightCount)
                .WithReport(
                    "Render Budget Validator",
                    "",
                    "Reduce light count or degrade lighting complexity.");
        }

        return VeriRenderValidationResult.Ok();
    }
}
