namespace Spruce.Core.Annotations;

/// <summary>The editable properties an object type really shows when changed (the painters decide which ones).</summary>
[Flags]
public enum ObjectCapability
{
    None = 0,
    Color = 1,
    Width = 2,
    Dash = 4,
    Shadow = 8,
    Opacity = 16,
    Fill = 32,
    Heads = 64,
    Curved = 128,
    CornerRadius = 256,
    FontFamily = 512,
    FontSize = 1024,
    StepSize = 2048,
    Obfuscate = 4096,
    Border = 8192,
}

/// <summary>Declares on an object class which property-bar controls apply to it; a new object type states this here and nowhere else.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CapabilitiesAttribute(ObjectCapability capabilities) : Attribute
{
    public ObjectCapability Capabilities { get; } = capabilities;
}
