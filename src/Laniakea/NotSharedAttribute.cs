namespace Laniakea;

/// <summary>
/// Keeps a setting out of config codes (Export and <c>app.Config.ToCode</c>):
/// things that belong to one machine, such as a file path or a monitor number.
/// It is still saved in the settings file and in saved configs.
/// <code>[Text, NotShared] public string LogFolder = "";</code>
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false)]
public sealed class NotSharedAttribute : Attribute;
