using System;
using System.Collections.Generic;
using UnityEngine;

public class VeriRenderReferenceResolver : MonoBehaviour
{
    public VeriRenderMemory memory;
    public string lastErrorStage = "None";
    public string lastErrorType = "None";
    public string lastMessage = "";
    private string activeTransactionId = "";
    private Dictionary<string, string> resolutionCache = new Dictionary<string, string>();

    public void BeginTransaction(string transactionId)
    {
        if (activeTransactionId == transactionId)
        {
            return;
        }

        activeTransactionId = transactionId;
        resolutionCache.Clear();
    }

    public bool TryResolve(string reference, VeriRenderSceneGraph sceneGraph, out string objectId)
    {
        return TryResolve("target", reference, sceneGraph, out objectId);
    }

    public bool TryResolve(string role, string reference, VeriRenderSceneGraph sceneGraph, out string objectId)
    {
        EnsureComponents();
        ResetLastError();
        objectId = "";

        string normalized = Normalize(reference);
        string cacheKey = Normalize(role) + ":" + normalized;
        if (string.IsNullOrWhiteSpace(normalized))
        {
            SetError("Reference", "missing_target", "Target reference is required.");
            return false;
        }

        if (resolutionCache.ContainsKey(cacheKey))
        {
            objectId = resolutionCache[cacheKey];
            return true;
        }

        if (normalized == "it" || normalized == "the object" || normalized == "object" || normalized == "this")
        {
            if (!string.IsNullOrWhiteSpace(memory.last_selected_object_id))
            {
                objectId = memory.last_selected_object_id;
                CacheAndLog(cacheKey, role, reference, objectId);
                return true;
            }

            SetError("Reference", "no_last_selected_object", "No last selected object exists for pronoun reference: " + reference);
            return false;
        }

        List<VeriRenderMemoryEntry> matches = new List<VeriRenderMemoryEntry>();
        foreach (VeriRenderMemoryEntry entry in memory.entries)
        {
            if (EntryMatches(entry, normalized))
            {
                matches.Add(entry);
            }
        }

        if (matches.Count == 1)
        {
            objectId = matches[0].object_id;
            CacheAndLog(cacheKey, role, reference, objectId);
            return true;
        }

        if (matches.Count > 1)
        {
            SetError("Reference", "ambiguous_target", "Reference matches multiple objects: " + reference);
            return false;
        }

        GameObject obj = sceneGraph.FindObject(reference);
        if (obj != null)
        {
            objectId = sceneGraph.GetObjectId(obj);
            CacheAndLog(cacheKey, role, reference, objectId);
            return true;
        }

        SetError("Reference", "target_not_found", "Target object not found: " + reference);
        return false;
    }

    private void CacheAndLog(string cacheKey, string role, string reference, string objectId)
    {
        resolutionCache[cacheKey] = objectId;
        UnityEngine.Debug.Log("VeriRender-GS resolved " + role + ": " + reference + " -> " + objectId);
    }

    public VeriRenderValidationResult BuildFailureResult()
    {
        return VeriRenderValidationResult.Fail(lastErrorStage, lastErrorType, lastMessage);
    }

    private bool EntryMatches(VeriRenderMemoryEntry entry, string normalized)
    {
        if (Normalize(entry.object_id) == normalized ||
            Normalize(entry.name) == normalized ||
            Normalize(entry.category) == normalized)
        {
            return true;
        }

        foreach (string alias in entry.aliases)
        {
            if (Normalize(alias) == normalized)
            {
                return true;
            }
        }

        return false;
    }

    private void EnsureComponents()
    {
        if (memory == null)
        {
            memory = GetComponent<VeriRenderMemory>();
            if (memory == null) memory = gameObject.AddComponent<VeriRenderMemory>();
        }
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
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
