using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;

public class VeriRenderProgressiveExecutor : MonoBehaviour
{
    public int maxOperationsPerFrame = 1;
    public bool isRunning;
    public int lastFramesUsed;
    public int lastOperationCount;
    public int lastQueueWaitMs;
    public bool lastProgressiveCompleted;

    public void StartExecution(
        VeriRenderTransaction transaction,
        VeriRenderSceneGraph sceneGraph,
        VeriRenderExecutor executor,
        Action<VeriRenderExecutionResult, long> onComplete)
    {
        if (isRunning)
        {
            onComplete(
                VeriRenderExecutionResult.Fail("Execution", "progressive_executor_busy", "A progressive transaction is already running."),
                0);
            return;
        }

        StartCoroutine(RunExecution(transaction, sceneGraph, executor, onComplete));
    }

    private IEnumerator RunExecution(
        VeriRenderTransaction transaction,
        VeriRenderSceneGraph sceneGraph,
        VeriRenderExecutor executor,
        Action<VeriRenderExecutionResult, long> onComplete)
    {
        isRunning = true;
        Stopwatch stopwatch = Stopwatch.StartNew();
        lastFramesUsed = 0;
        lastQueueWaitMs = 0;
        lastProgressiveCompleted = false;
        lastOperationCount = transaction.operations == null ? 0 : transaction.operations.Count;

        if (transaction.operations == null || transaction.operations.Count == 0)
        {
            isRunning = false;
            stopwatch.Stop();
            onComplete(VeriRenderExecutionResult.Fail("Execution", "missing_operations", "No operations to execute progressively."), stopwatch.ElapsedMilliseconds);
            yield break;
        }

        VeriRenderExecutionResult lastResult = VeriRenderExecutionResult.Ok("No operation executed.", "");
        int executedThisFrame = 0;

        for (int index = 0; index < transaction.operations.Count; index++)
        {
            VeriRenderOperation operation = transaction.operations[index];
            lastResult = executor.ExecuteSingleOperation(operation, sceneGraph, transaction.raw_text);
            if (!lastResult.success)
            {
                lastProgressiveCompleted = false;
                isRunning = false;
                stopwatch.Stop();
                onComplete(lastResult, stopwatch.ElapsedMilliseconds);
                yield break;
            }

            if (!string.IsNullOrWhiteSpace(lastResult.affectedObject) && executor.memory != null)
            {
                sceneGraph.Refresh();
                executor.memory.CommitLastValidState(lastResult.affectedObject, sceneGraph, transaction.transaction_id);
            }

            executedThisFrame++;
            UnityEngine.Debug.Log("VeriRender-GS progressive executed operation " + (index + 1) + "/" + transaction.operations.Count + ": " + operation.op);

            if (executedThisFrame >= Mathf.Max(1, maxOperationsPerFrame) && index < transaction.operations.Count - 1)
            {
                executedThisFrame = 0;
                lastFramesUsed++;
                yield return null;
            }
        }

        sceneGraph.Refresh();
        lastFramesUsed++;
        stopwatch.Stop();
        isRunning = false;
        lastProgressiveCompleted = true;

        lastResult.message = "Progressive execution completed. operations=" + lastOperationCount + ", frames_used=" + lastFramesUsed;
        lastResult.consistencyChecked = true;
        onComplete(lastResult, stopwatch.ElapsedMilliseconds);
    }
}
