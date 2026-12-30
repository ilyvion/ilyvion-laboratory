// GameEndClearing.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>
/// Clears the fields with <see cref="ClearOnGameEndAttribute"/> and drops the values of
/// <see cref="GameScoped{T}"/> when a game ends.
/// </summary>
internal static class GameEndClearing
{
    private const BindingFlags AllDeclared =
        BindingFlags.DeclaredOnly
        | BindingFlags.Static
        | BindingFlags.Instance
        | BindingFlags.Public
        | BindingFlags.NonPublic;

    private static readonly Lock gate = new();
    private static List<IGameScoped> withValue = [];
    private static List<ClearedField>? runningFields;

    /// <summary>Has the value of <paramref name="scoped"/> dropped when the game ends.</summary>
    internal static void Register(IGameScoped scoped)
    {
        lock (gate)
        {
            withValue.Add(scoped);
        }
    }

    /// <summary>
    /// Clears everything in the running mods. Finds their fields the first time, which logs the
    /// ones that can't be cleared.
    /// </summary>
    internal static void ClearRunningMods()
    {
        DropValues();
        Clear(
            runningFields ??= FindFields(
                InjectedFieldShim.GetTypesToScan(InjectedFieldShim.GetRunningAssemblies())
            )
        );
    }

    /// <summary>Has the fields found again, because the game loads all mods again.</summary>
    internal static void Forget() => runningFields = null;

    internal static void DropValues()
    {
        List<IGameScoped> dropped;
        lock (gate)
        {
            dropped = withValue;
            withValue = [];
        }
        foreach (var scoped in dropped)
        {
            scoped.Drop();
        }
    }

    internal static void Clear(IEnumerable<ClearedField> fields)
    {
        foreach (var field in fields)
        {
            field.Clear();
        }
    }

    /// <summary>
    /// The fields in <paramref name="types"/> with <see cref="ClearOnGameEndAttribute"/>. Logs and
    /// leaves out the ones that it doesn't support.
    /// </summary>
    internal static List<ClearedField> FindFields(IEnumerable<Type> types)
    {
        List<ClearedField> found = [];
        foreach (var type in types)
        {
            try
            {
                foreach (var field in type.GetFields(AllDeclared))
                {
                    if (!field.IsDefined(typeof(ClearOnGameEndAttribute), inherit: false))
                    {
                        continue;
                    }
                    if (ProblemWith(field) is { } problem)
                    {
                        LogNotCleared(field, problem);
                    }
                    else
                    {
                        found.Add(new(field));
                    }
                }
            }
            catch (Exception e) when (InjectedFieldShim.IsLoadFailure(e))
            {
                // A class that can't be loaded, such as one for a mod that isn't active, holds
                // nothing to clear.
            }
        }
        return found;
    }

    private static string? ProblemWith(FieldInfo field) =>
        !field.IsStatic ? "it isn't static"
        : field.IsLiteral ? "it is a constant"
        : field.DeclaringType is { ContainsGenericParameters: true } ? "it is in a generic type"
        : field.IsDefined(typeof(ThreadStaticAttribute), inherit: false)
            ? "it has a value for each thread"
        : null;

    private static void LogNotCleared(FieldInfo field, string reason) =>
        Logger.LogError(
            $"{field.Module.Assembly.GetName().Name}: {field.DeclaringType?.FullName}.{ReadableNameExtensions.GetReadableFieldName(field)} "
                + $"has [ClearOnGameEnd], but could not be cleared: {reason}"
        );

    /// <summary>A static field that is cleared when a game ends.</summary>
    internal sealed class ClearedField(FieldInfo field)
    {
        private bool _hasLoggedFailure;

        /// <summary>Clears the field. Logs the first failure to do so, without throwing.</summary>
        internal void Clear()
        {
            try
            {
                var value = field.GetValue(null);
                if (value == null)
                {
                    return;
                }
                if (value is Array array)
                {
                    Array.Clear(array, 0, array.Length);
                }
                else if (FindClearMethod(value.GetType()) is { } clear)
                {
                    _ = clear.Invoke(value, null);
                }
                else if (field.IsInitOnly)
                {
                    LogFailure("it is readonly, and its value has no 'void Clear()' method");
                }
                else
                {
                    field.SetValue(null, DefaultOf(field.FieldType));
                }
            }
#pragma warning disable CA1031 // Do not catch general exception types - one broken field must not keep the others from being cleared
            catch (Exception e)
            {
                LogFailure(
                    (
                        e is TargetInvocationException { InnerException: { } inner } ? inner : e
                    ).ToString()
                );
            }
#pragma warning restore CA1031
        }

        private void LogFailure(string reason)
        {
            if (!_hasLoggedFailure)
            {
                _hasLoggedFailure = true;
                LogNotCleared(field, reason);
            }
        }

        // Reflection only sees a copy of a struct, so calling its method has no effect. The Clear
        // method of an immutable collection returns a new one, and has no effect either.
        private static MethodInfo? FindClearMethod(Type type) =>
            !type.IsValueType
            && type.GetMethod(
                "Clear",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                Type.EmptyTypes,
                null
            )
                is { } method
            && method.ReturnType == typeof(void)
                ? method
                : null;

        private static object? DefaultOf(Type type) =>
            type.IsValueType ? Array.CreateInstance(type, 1).GetValue(0) : null;
    }
}
