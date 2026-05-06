using System.Collections.Generic;
using UnityEngine;

public class VeriRenderFrameBudgetMonitor : MonoBehaviour
{
    public float targetFrameTimeMs = 13.0f;
    public int maxSamples = 300;
    public int droppedFrameCount;

    private readonly List<float> frameTimeSamples = new List<float>();

    private void Update()
    {
        float frameTimeMs = Time.deltaTime * 1000.0f;
        frameTimeSamples.Add(frameTimeMs);
        if (frameTimeSamples.Count > maxSamples)
        {
            frameTimeSamples.RemoveAt(0);
        }

        if (frameTimeMs > targetFrameTimeMs)
        {
            droppedFrameCount++;
        }
    }

    public void ResetMetrics()
    {
        frameTimeSamples.Clear();
        droppedFrameCount = 0;
    }

    public float GetAverageFrameTimeMs()
    {
        if (frameTimeSamples.Count == 0)
        {
            return 0.0f;
        }

        float sum = 0.0f;
        foreach (float sample in frameTimeSamples)
        {
            sum += sample;
        }

        return sum / frameTimeSamples.Count;
    }

    public float GetMaxFrameTimeMs()
    {
        float max = 0.0f;
        foreach (float sample in frameTimeSamples)
        {
            if (sample > max)
            {
                max = sample;
            }
        }

        return max;
    }

    public float GetP95FrameTimeMs()
    {
        if (frameTimeSamples.Count == 0)
        {
            return 0.0f;
        }

        List<float> sorted = new List<float>(frameTimeSamples);
        sorted.Sort();
        int index = Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1);
        return sorted[index];
    }

    public bool IsBudgetExceeded()
    {
        return GetP95FrameTimeMs() > targetFrameTimeMs || droppedFrameCount > 0;
    }
}
