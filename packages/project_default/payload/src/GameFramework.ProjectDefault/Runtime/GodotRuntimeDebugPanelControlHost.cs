using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Godot Control host for the Project Default runtime debug panel whitebox overlay.
/// </summary>
public sealed class GodotRuntimeDebugPanelControlHost : IProjectDefaultRuntimeDebugPanelHost
{
    private readonly Node _parent;
    private readonly Dictionary<Guid, Control> _panelsById = new();

    /// <summary>Creates a runtime debug panel host under a Godot parent node.</summary>
    public GodotRuntimeDebugPanelControlHost(Node parent)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
    }

    /// <inheritdoc />
    public string HostName => "godot.control.runtime_debug_panel";

    /// <inheritdoc />
    public int ActivePanelCount => _panelsById.Count;

    /// <inheritdoc />
    public Task<ProjectDefaultRuntimeDebugPanelHostResult> OpenAsync(
        Guid panelId,
        string panelTitle,
        RuntimeDebugPanelReport report,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        cancellationToken.ThrowIfCancellationRequested();

        if (_panelsById.ContainsKey(panelId))
        {
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Failed(
                "gf.debug.panel.host.duplicate",
                "Runtime debug panel host already owns the requested panel."));
        }

        var panel = CreatePanel(panelTitle);
        try
        {
            RenderReport(panel, panelTitle, report);
            _parent.AddChild(panel);
            _panelsById.Add(panelId, panel);
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Opened());
        }
        catch
        {
            if (panel.GetParent() == _parent)
            {
                _parent.RemoveChild(panel);
            }

            panel.QueueFree();
            throw;
        }
    }

    /// <inheritdoc />
    public Task<ProjectDefaultRuntimeDebugPanelHostResult> RefreshAsync(
        Guid panelId,
        RuntimeDebugPanelReport report,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_panelsById.TryGetValue(panelId, out var panel))
        {
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.UnknownPanel());
        }

        RenderReport(panel, panel.Name, report);
        return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Refreshed());
    }

    /// <inheritdoc />
    public Task<ProjectDefaultRuntimeDebugPanelHostResult> CloseAsync(Guid panelId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_panelsById.Remove(panelId, out var panel))
        {
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.UnknownPanel());
        }

        panel.QueueFree();
        return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Closed());
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var panel in _panelsById.Values)
        {
            panel.QueueFree();
        }

        _panelsById.Clear();
        return Task.CompletedTask;
    }

    private static PanelContainer CreatePanel(string panelTitle)
    {
        return new PanelContainer
        {
            Name = string.IsNullOrWhiteSpace(panelTitle)
                ? "GameFrameworkRuntimeDebugPanel"
                : panelTitle.Trim().Replace(' ', '_')
        };
    }

    private static void RenderReport(Control panel, string panelTitle, RuntimeDebugPanelReport report)
    {
        ClearChildren(panel);

        var scroll = new ScrollContainer { Name = "RuntimeDebugScroll" };
        var content = new VBoxContainer { Name = "RuntimeDebugContent" };
        scroll.AddChild(content);
        panel.AddChild(scroll);

        AddLabel(content, panelTitle);
        AddLabel(content, $"Source: {report.Source}");
        AddLabel(content, $"Captured UTC: {report.CapturedAtUtc:O}");

        foreach (var section in report.Sections)
        {
            AddLabel(content, $"[{section.Status}] {section.Title}");
            if (!string.IsNullOrWhiteSpace(section.Summary))
            {
                AddLabel(content, section.Summary);
            }

            foreach (var row in section.Rows)
            {
                AddLabel(content, $"  - [{row.Status}] {row.Label}");
                foreach (var value in row.Values)
                {
                    AddLabel(content, $"      {value.Label}: {value.DisplayValue}");
                }
            }
        }
    }

    private static void AddLabel(Container parent, string text)
    {
        parent.AddChild(new Label { Text = text });
    }

    private static void ClearChildren(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
