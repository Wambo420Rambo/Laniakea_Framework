namespace Laniakea.Model;

/// <summary>Turns one attributed member into a <see cref="Row"/>, checking it can work.</summary>
internal static class Rows
{
    /// <summary>Settings file section for the developer's own class.</summary>
    public const string UserStore = "settings";

    /// <summary>Settings file section for Laniakea UI's built-in pages.</summary>
    public const string MenuStore = "menu";

    public static Row Create(object settings, SettingsMember member, ControlAttribute attribute, string store,
        MemberBinding? owner = null, string prefix = "", HashSet<Type>? listPath = null)
    {
        var binding = new MemberBinding(settings, member, owner, prefix);
        var where = Where(member, attribute);

        Control control;
        try
        {
            control = attribute is ListOfAttribute list
                ? list.CreateChecked(binding.Type, listPath ?? [])
                : attribute.CreateControl(binding.Type, settings);
        }
        catch (NotSupportedException reason)
        {
            throw new InvalidOperationException($"{where}: {reason.Message}.", reason);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A custom control whose constructor throws still names the member in the start-up message.
            throw new InvalidOperationException($"{where}: creating the control failed: {error.Message}", error);
        }

        if ((control.ReadOnly ? binding.ReadProblem : binding.Problem) is { } problem)
            throw new InvalidOperationException($"{where}: the member {problem}.");

        if (control.ValueType is { } expected && expected != binding.Type)
            throw new InvalidOperationException(
                $"{where}: needs {TypeNames.WithArticle(TypeNames.Friendly(expected))} member, " +
                $"but it is {TypeNames.WithArticle(TypeNames.Friendly(binding.Type))}.");

        return new Row(attribute.Label ?? Labels.FromName(member.Name), binding, control, Id(store, binding.Name))
        {
            Description = string.IsNullOrWhiteSpace(attribute.Description) ? null : attribute.Description.Trim(),
            ShowIf = Condition(settings, member, attribute.ShowIf, where, "ShowIf", owner),
            EnableIf = Condition(settings, member, attribute.EnableIf, where, "EnableIf", owner),
            OnChange = Callback(binding, attribute.OnChange, where),
            Hotkey = attribute switch
            {
                ToggleAttribute { Hotkey: not Key.None } toggle => new Hotkey(toggle.Hotkey),
                ButtonAttribute { Hotkey: not Key.None } button => new Hotkey(button.Hotkey),
                _ => null,
            },
            Store = store,
        };
    }

    public static Row Separator(SettingsMember member, SeparatorAttribute separator, string store, string prefix = "") =>
        new("", null, new SeparatorControl(separator.Title), Id(store, "separator." + prefix + member.Name)) { Store = store };

    /// <summary>
    /// The bool member a <c>ShowIf</c> / <c>EnableIf</c> names (<c>"Esp"</c> or
    /// <c>"!Esp"</c>), or null when <paramref name="spec"/> is empty.
    /// </summary>
    public static Condition? Condition(object settings, SettingsMember member, string? spec, string where, string property, MemberBinding? owner = null)
    {
        if (string.IsNullOrWhiteSpace(spec)) return null;
        var negate = spec.TrimStart().StartsWith('!');
        var name = spec.Trim().TrimStart('!').Trim();
        var binding = MemberBinding.Find(settings, name, owner);
        var type = settings.GetType().Name;
        if (binding is null)
            throw new InvalidOperationException(
                $"{where}: {property} = \"{spec}\", but {type} has no public field or property called {name}.");
        if (binding.Type != typeof(bool) || binding.ReadProblem is not null)
            throw new InvalidOperationException($"{where}: {property} needs a bool member, but {type}.{name} is " +
                $"{TypeNames.WithArticle(TypeNames.Friendly(binding.Type))}.");
        return new Condition(binding, negate);
    }

    /// <summary>The <c>OnChange</c> method: no parameters, or one the value fits.</summary>
    private static Action<object?>? Callback(MemberBinding binding, string? name, string where)
    {
        var valueType = binding.Type;
        if (string.IsNullOrWhiteSpace(name)) return null;
        name = name.Trim();
        var type = binding.Target.GetType();
        bool Fits(SettingsMember member) => member.CanCall && !member.IsStatic
            && (member.Parameters.Count == 0 || (member.Parameters.Count == 1 && member.Parameters[0].IsAssignableFrom(valueType)));
        var method = Shapes.FindCallback(type, name, Fits);
        if (method is null)
            throw new InvalidOperationException(
                $"{where}: OnChange = \"{name}\", but {type.Name} has no callable method {name}() or " +
                $"{name}({TypeNames.Friendly(valueType)} value)." +
                (!Fallback.Allowed
                    ? " For a private callback in a referenced base, build that library with the Laniakea source generator or make its callback protected."
                    : ""));

        return value => method.Call(binding.Target, value); // the live object, if it was replaced
    }

    // "[Toggle] on Settings.Enabled"
    public static string Where(SettingsMember member, string attribute) =>
        $"[{attribute}] on {member.DeclaringType.Name}.{member.Name}";

    public static string Where(SettingsMember member, ControlAttribute attribute) =>
        Where(member, attribute.GetType().Name.Replace("Attribute", ""));

    private static string Id(string store, string name) => store == UserStore ? name : store + "." + name;
}
