using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VeriRenderMemoryEntry
{
    public string object_id;
    public string name;
    public string category;
    public string color;
    public string identity_anchor;
    public string style_anchor;
    public string geometry_anchor;
    public string last_valid_state;
    public List<string> aliases = new List<string>();
    public List<string> edit_history = new List<string>();
}

public class VeriRenderMemory : MonoBehaviour
{
    public List<VeriRenderMemoryEntry> entries = new List<VeriRenderMemoryEntry>();
    public string last_selected_object_id = "";

    public void SyncFromSceneGraph(VeriRenderSceneGraph sceneGraph)
    {
        HashSet<string> liveObjectIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (VeriRenderSceneNode node in sceneGraph.nodes)
        {
            if (string.IsNullOrWhiteSpace(node.object_id))
            {
                continue;
            }

            liveObjectIds.Add(node.object_id);
            VeriRenderMemoryEntry entry = FindEntry(node.object_id);
            if (entry == null)
            {
                entry = new VeriRenderMemoryEntry
                {
                    object_id = node.object_id,
                    name = node.name,
                    category = node.category,
                    color = ColorToName(node.color)
                };
                entries.Add(entry);
            }

            entry.name = node.name;
            entry.category = string.IsNullOrWhiteSpace(entry.category) || entry.category == "unknown" ? node.category : entry.category;
            UpdateAnchors(entry, node, "");
            AddDefaultAliases(entry);
        }

        entries.RemoveAll(entry => entry == null || string.IsNullOrWhiteSpace(entry.object_id) || !liveObjectIds.Contains(entry.object_id));
        if (!string.IsNullOrWhiteSpace(last_selected_object_id) && !liveObjectIds.Contains(last_selected_object_id))
        {
            last_selected_object_id = "";
        }
    }

    public void RegisterObject(string objectId, string name, string category, string color, string rawText)
    {
        VeriRenderMemoryEntry entry = FindEntry(objectId);
        if (entry == null)
        {
            entry = new VeriRenderMemoryEntry();
            entries.Add(entry);
        }

        entry.object_id = objectId;
        entry.name = string.IsNullOrWhiteSpace(name) ? objectId : name;
        entry.category = category;
        entry.color = color;
        AddDefaultAliases(entry);
        AddHistory(entry, rawText);
        last_selected_object_id = objectId;
    }

    public void MarkSelected(string objectId, string rawText)
    {
        VeriRenderMemoryEntry entry = FindEntry(objectId);
        if (entry != null)
        {
            AddHistory(entry, rawText);
            last_selected_object_id = objectId;
        }
    }

    public void UpdateColor(string objectId, string color, string rawText)
    {
        VeriRenderMemoryEntry entry = FindEntry(objectId);
        if (entry != null)
        {
            entry.color = color;
            AddDefaultAliases(entry);
            AddHistory(entry, rawText);
            last_selected_object_id = objectId;
        }
    }

    public void CommitLastValidState(string objectId, VeriRenderSceneGraph sceneGraph, string transactionId)
    {
        if (sceneGraph == null || string.IsNullOrWhiteSpace(objectId))
        {
            return;
        }

        VeriRenderSceneNode node = sceneGraph.FindNode(objectId);
        if (node == null)
        {
            return;
        }

        VeriRenderMemoryEntry entry = FindEntry(objectId);
        if (entry == null)
        {
            entry = new VeriRenderMemoryEntry
            {
                object_id = objectId,
                name = node.name,
                category = node.category,
                color = ColorToName(node.color)
            };
            entries.Add(entry);
        }

        UpdateAnchors(entry, node, transactionId);
        AddDefaultAliases(entry);
        last_selected_object_id = objectId;
    }

    public VeriRenderMemoryEntry FindEntry(string objectId)
    {
        foreach (VeriRenderMemoryEntry entry in entries)
        {
            if (string.Equals(entry.object_id, objectId, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    public VeriRenderMemorySnapshot Capture()
    {
        VeriRenderMemorySnapshot snapshot = new VeriRenderMemorySnapshot();
        snapshot.lastSelectedObjectId = last_selected_object_id;

        foreach (VeriRenderMemoryEntry entry in entries)
        {
            snapshot.entries.Add(CloneEntry(entry));
        }

        return snapshot;
    }

    public void Restore(VeriRenderMemorySnapshot snapshot)
    {
        entries.Clear();
        foreach (VeriRenderMemoryEntry entry in snapshot.entries)
        {
            entries.Add(CloneEntry(entry));
        }

        last_selected_object_id = snapshot.lastSelectedObjectId;
    }

    private void AddDefaultAliases(VeriRenderMemoryEntry entry)
    {
        AddAlias(entry, entry.object_id);
        AddAlias(entry, entry.name);
        AddAlias(entry, entry.category);

        if (!string.IsNullOrWhiteSpace(entry.color) && entry.color != "clear" && !string.IsNullOrWhiteSpace(entry.category))
        {
            AddAlias(entry, entry.color + " " + entry.category);
        }
    }

    private void AddAlias(VeriRenderMemoryEntry entry, string alias)
    {
        if (string.IsNullOrWhiteSpace(alias))
        {
            return;
        }

        string normalized = Normalize(alias);
        foreach (string existing in entry.aliases)
        {
            if (Normalize(existing) == normalized)
            {
                return;
            }
        }

        entry.aliases.Add(alias);
    }

    private void AddHistory(VeriRenderMemoryEntry entry, string rawText)
    {
        if (!string.IsNullOrWhiteSpace(rawText))
        {
            entry.edit_history.Add(rawText);
        }
    }

    private VeriRenderMemoryEntry CloneEntry(VeriRenderMemoryEntry entry)
    {
        return new VeriRenderMemoryEntry
        {
            object_id = entry.object_id,
            name = entry.name,
            category = entry.category,
            color = entry.color,
            identity_anchor = entry.identity_anchor,
            style_anchor = entry.style_anchor,
            geometry_anchor = entry.geometry_anchor,
            last_valid_state = entry.last_valid_state,
            aliases = new List<string>(entry.aliases),
            edit_history = new List<string>(entry.edit_history)
        };
    }

    private void UpdateAnchors(VeriRenderMemoryEntry entry, VeriRenderSceneNode node, string transactionId)
    {
        if (entry == null || node == null)
        {
            return;
        }

        entry.identity_anchor = string.Join("|", new string[]
        {
            "object_id=" + node.object_id,
            "name=" + node.name,
            "category=" + node.category,
            "proxy_mesh=" + node.proxy_mesh_type,
            "gs_anchor=" + node.gs_anchor_id,
            "roi=" + node.gaussian_roi_id
        });

        entry.style_anchor = string.Join("|", new string[]
        {
            "color=" + ColorToName(node.color),
            "material=" + node.material_style,
            "proxy_mesh=" + node.proxy_mesh_type,
            "quality=" + node.render_quality_score.ToString("F2"),
            "refinement=" + node.refinement_state
        });

        entry.geometry_anchor = string.Join("|", new string[]
        {
            "position=" + VectorToString(node.position),
            "scale=" + VectorToString(node.scale),
            "visual_center=" + VectorToString(node.visual_bounds_center),
            "visual_size=" + VectorToString(node.visual_bounds_size),
            "collider_center=" + VectorToString(node.collider_bounds_center),
            "collider_size=" + VectorToString(node.collider_bounds_size),
            "alignment=" + node.alignment_error.ToString("F3")
        });

        if (string.IsNullOrWhiteSpace(transactionId))
        {
            return;
        }

        entry.last_valid_state = string.Join("|", new string[]
        {
            "transaction=" + transactionId,
            entry.identity_anchor,
            entry.style_anchor,
            entry.geometry_anchor
        });
    }

    private string VectorToString(Vector3 value)
    {
        return value.x.ToString("F3") + ";" + value.y.ToString("F3") + ";" + value.z.ToString("F3");
    }

    private string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToLowerInvariant();
    }

    private string ColorToName(Color color)
    {
        if (color == Color.red) return "red";
        if (color == Color.green) return "green";
        if (color == Color.blue) return "blue";
        if (color == Color.yellow) return "yellow";
        if (color == Color.white) return "white";
        if (color == Color.black) return "black";
        if (color == Color.gray || color == Color.grey) return "gray";
        if (color == Color.clear) return "";
        return "";
    }
}

public class VeriRenderMemorySnapshot
{
    public string lastSelectedObjectId = "";
    public List<VeriRenderMemoryEntry> entries = new List<VeriRenderMemoryEntry>();
}
