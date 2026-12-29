using System;

namespace Spruce.Linux.Workspace;

/// <summary>Lets the capture flow tell an open workspace window that the set of captures changed.</summary>
public static class WorkspaceEvents
{
    public static event Action? Changed;

    public static void RaiseChanged() => Changed?.Invoke();
}
