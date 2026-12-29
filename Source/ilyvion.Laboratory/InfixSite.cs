// InfixSite.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_7_OR_GREATER
using System.Reflection.Emit;

namespace ilyvion.Laboratory;

/// <summary>
/// Makes the instructions that replace an operation with infix patches.
/// </summary>
/// <param name="rewriter">What changes the method that the operation is in.</param>
/// <param name="generator">The generator of the method that the instructions are for.</param>
/// <param name="operation">The operation.</param>
/// <param name="outer">The method that the operation is in.</param>
/// <param name="patches">The patches.</param>
/// <param name="passed">
/// The arguments that refer to the variables of <paramref name="outer"/>, if the instructions are for
/// a method of their own.
/// </param>
internal sealed class InfixSite(
    InfixRewriter rewriter,
    ILGenerator generator,
    InfixOperation operation,
    InfixScope outer,
    List<InfixPatch> patches,
    Dictionary<InfixStorage, InfixStorage>? passed
)
{
    private const string ArgsName = "__args";
    private const string ExceptionName = "__exception";
    private const string InstanceName = "__instance";
    private const string OriginalMemberName = "__originalMember";
    private const string OriginalMethodName = "__originalMethod";
    private const string ResultName = "__result";
    private const string ResultRefName = "__resultRef";
    private const string RunOriginalName = "__runOriginal";
    private const string StateName = "__state";
    private const string FieldPrefix = "___";
    private const string LocalPrefix = "__var_";
    private const string IndexPrefix = "__";

    private readonly List<CodeInstruction> _codes = [];
    private readonly Dictionary<Type, InfixStorage> _states = [];
    private readonly List<InfixPatch> _prefixes = Having(patches, InfixRole.Prefix);
    private readonly List<InfixPatch> _postfixes = Having(patches, InfixRole.Postfix);
    private readonly List<InfixPatch> _finalizers = Having(patches, InfixRole.Finalizer);
    private InfixStorage? _result;
    private LocalBuilder? _runOriginal;
    private LocalBuilder? _exception;

    /// <summary>
    /// What a parameter of a patch refers to.
    /// </summary>
    /// <param name="Name">The name that tells what it is, or null if it's an argument.</param>
    /// <param name="Scope">The operation, or the method that it's in.</param>
    /// <param name="IsOuter">Whether it's the method.</param>
    /// <param name="Storage">The variable, or the object with the field.</param>
    /// <param name="Field">The field.</param>
    private readonly record struct Binding(
        string? Name,
        InfixScope Scope,
        bool IsOuter,
        InfixStorage? Storage = null,
        FieldInfo? Field = null
    );

    private InfixScope Inner => field ??= CreateInnerScope();

    private static List<InfixPatch> Having(List<InfixPatch> patches, InfixRole role) =>
        [.. patches.Where(patch => patch.Role == role)];

    private InfixScope CreateInnerScope()
    {
        var offset = operation.ReceiverType == null ? 0 : 1;
        var types = operation.ParameterTypes;
        return new(
            operation.Member,
            operation.Member is MethodBase method
                ? method.FullDescription()
                : operation.Member?.ToString() ?? "a constant",
            operation.DeclaringType,
            operation.ReceiverType is { } type ? Input(type, 0) : null,
            operation.ParameterNames,
            [.. types.Select((t, i) => Input(t, i + offset))]
        );

        InfixStorage Input(Type t, int index)
        {
            return passed == null
                ? InfixStorage.Local(generator.DeclareLocal(t))
                : InfixStorage.Argument(t, index);
        }
    }

    /// <summary>
    /// The variables of the method around the operation that the patches use.
    /// </summary>
    internal IEnumerable<InfixStorage> FindUsedOuterStorage() =>
        patches
            .SelectMany(patch => ParametersOf(patch).Where(IsOuter).Select(p => Bind(patch, p)))
            .SelectMany(binding =>
                binding.Name == ArgsName ? binding.Scope.Arguments
                : binding.Storage is { } storage ? [storage]
                : Enumerable.Empty<InfixStorage>()
            )
            .Distinct();

    /// <summary>
    /// The instructions. The first and the last one do nothing.
    /// </summary>
    /// <param name="loadsFromStack">
    /// Whether the values for the operation are on the evaluation stack, and not in arguments.
    /// </param>
    internal List<CodeInstruction> Emit(bool loadsFromStack)
    {
        Add(OpCodes.Nop);
        if (loadsFromStack)
        {
            foreach (var argument in Enumerable.Reverse(Inner.Arguments))
            {
                _codes.Add(argument.Store());
            }
            if (Inner.Receiver is { } receiver)
            {
                _codes.Add(receiver.Store());
            }
        }
        SetUpVariables();

        if (_finalizers.Count == 0)
        {
            EmitOperation();
            if (_result != null)
            {
                _codes.Add(_result.Load());
            }
            EmitPassthroughPostfixes();
        }
        else
        {
            EmitWithFinalizers();
        }
        Add(OpCodes.Nop);
        return _codes;
    }

    private void SetUpVariables()
    {
        var canSkip = _prefixes.Exists(patch => patch.Method.ReturnType == typeof(bool));
        if (operation.ReturnType != typeof(void))
        {
            _result = InfixStorage.Local(generator.DeclareLocal(operation.ReturnType));
            if (!_result.HoldsReference)
            {
                _codes.AddRange(_result.SetToDefault());
            }
            else if (canSkip || _prefixes.Exists(patch => Uses(patch, ResultName)))
            {
                throw new NotSupportedException(
                    "An operation that returns by reference can't be skipped, or have its result changed before it runs, on this RimWorld version."
                );
            }
        }

        if (_prefixes.Count > 0 || patches.Exists(patch => Uses(patch, RunOriginalName)))
        {
            _runOriginal = generator.DeclareLocal(typeof(bool));
            Add(OpCodes.Ldc_I4_1);
            Add(OpCodes.Stloc, _runOriginal);
        }

        if (
            patches.Exists(patch =>
                ParametersOf(patch).Any(p => NameOf(patch, p) == ArgsName && !IsOuter(p))
            )
        )
        {
            var parameters = (operation.Member as MethodBase)?.GetParameters() ?? [];
            foreach (var parameter in parameters.Where(p => p.IsOut && !p.IsIn))
            {
                _codes.AddRange(Inner.Arguments[parameter.Position].SetToDefault());
            }
        }

        foreach (var patch in patches)
        {
            foreach (var parameter in ParametersOf(patch))
            {
                if (NameOf(patch, parameter) != StateName || IsOuter(parameter))
                {
                    continue;
                }
                var type = ElementTypeOf(parameter);
                var owner = patch.Method.DeclaringType;
                if (!_states.TryGetValue(owner, out var state))
                {
                    _states[owner] = state = InfixStorage.Local(generator.DeclareLocal(type));
                    _codes.AddRange(state.SetToDefault());
                }
                else if (state.ValueType != type)
                {
                    throw new ArgumentException(
                        $"__state has the types {state.ValueType.FullDescription()} and {type.FullDescription()} in {owner.FullDescription()}."
                    );
                }
            }
        }
    }

    private void EmitOperation()
    {
        foreach (var prefix in _prefixes)
        {
            Label? skipped = AffectsOperation(prefix) ? generator.DefineLabel() : null;
            if (skipped is { } label)
            {
                Add(OpCodes.Ldloc, _runOriginal);
                Add(OpCodes.Brfalse, label);
            }
            EmitCall(prefix);
            if (prefix.Method.ReturnType == typeof(bool))
            {
                Add(OpCodes.Stloc, _runOriginal);
            }
            if (skipped is { } end)
            {
                Mark(end);
            }
        }

        Label? skip = _prefixes.Exists(patch => patch.Method.ReturnType == typeof(bool))
            ? generator.DefineLabel()
            : null;
        if (skip is { } skipLabel)
        {
            Add(OpCodes.Ldloc, _runOriginal);
            Add(OpCodes.Brfalse, skipLabel);
        }
        if (Inner.Receiver is { } receiver)
        {
            _codes.Add(receiver.Load());
        }
        _codes.AddRange(Inner.Arguments.Select(argument => argument.Load()));
        _codes.AddRange(
            operation.Instructions.Select(i => new CodeInstruction(i.opcode, i.operand))
        );
        if (_result != null)
        {
            _codes.Add(_result.Store());
        }
        if (skip is { } skipEnd)
        {
            Mark(skipEnd);
        }

        foreach (var postfix in _postfixes.Where(p => p.Method.ReturnType == typeof(void)))
        {
            EmitCall(postfix);
        }
    }

    /// <summary>
    /// Calls the postfixes that take the result as their first parameter and return a new one, with
    /// the result on the evaluation stack.
    /// </summary>
    private void EmitPassthroughPostfixes()
    {
        foreach (var postfix in _postfixes.Where(p => p.Method.ReturnType != typeof(void)))
        {
            if (postfix.Method.ReturnType != operation.ReturnType)
            {
                throw new ArgumentException(
                    $"{postfix.Method.FullDescription()} must return void or {operation.ReturnType.FullDescription()}."
                );
            }
            EmitCall(postfix);
        }
    }

    private void EmitWithFinalizers()
    {
        _exception = generator.DeclareLocal(typeof(Exception));
        var finalized = generator.DeclareLocal(typeof(bool));

        Block(ExceptionBlockType.BeginExceptionBlock);
        EmitOperation();
        if (_postfixes.Exists(p => p.Method.ReturnType != typeof(void)))
        {
            if (_result != null)
            {
                _codes.Add(_result.Load());
            }
            EmitPassthroughPostfixes();
            if (_result != null)
            {
                _codes.Add(_result.Store());
            }
        }
        foreach (var finalizer in _finalizers)
        {
            EmitFinalizer(finalizer);
        }
        Add(OpCodes.Ldc_I4_1);
        Add(OpCodes.Stloc, finalized);
        var succeeded = generator.DefineLabel();
        Add(OpCodes.Ldloc, _exception);
        Add(OpCodes.Brfalse, succeeded);
        Add(OpCodes.Ldloc, _exception);
        Add(OpCodes.Throw);
        Mark(succeeded);

        Block(ExceptionBlockType.BeginCatchBlock);
        Add(OpCodes.Stloc, _exception);
        var wasFinalized = generator.DefineLabel();
        Add(OpCodes.Ldloc, finalized);
        Add(OpCodes.Brtrue, wasFinalized);
        foreach (var finalizer in _finalizers)
        {
            // An exception in one finalizer must not keep the others from running.
            Block(ExceptionBlockType.BeginExceptionBlock);
            EmitFinalizer(finalizer);
            Block(ExceptionBlockType.BeginCatchBlock);
            Add(OpCodes.Pop);
            Block(ExceptionBlockType.EndExceptionBlock);
        }
        Mark(wasFinalized);
        var handled = generator.DefineLabel();
        Add(OpCodes.Ldloc, _exception);
        Add(OpCodes.Brfalse, handled);
        if (_finalizers.TrueForAll(patch => patch.Method.ReturnType == typeof(void)))
        {
            // Keeps the exception's stack trace.
            Add(OpCodes.Rethrow);
        }
        else
        {
            Add(OpCodes.Ldloc, _exception);
            Add(OpCodes.Throw);
        }
        Mark(handled);
        Block(ExceptionBlockType.EndExceptionBlock);
        if (_result != null)
        {
            _codes.Add(_result.Load());
        }
    }

    private void EmitFinalizer(InfixPatch finalizer)
    {
        EmitCall(finalizer);
        if (finalizer.Method.ReturnType != typeof(void))
        {
            Add(OpCodes.Stloc, _exception);
        }
    }

    /// <summary>
    /// Whether a prefix can change what the operation does, in which case it doesn't run after a
    /// prefix that skips the operation, as in Harmony.
    /// </summary>
    private static bool AffectsOperation(InfixPatch prefix) =>
        prefix.Method.ReturnType == typeof(bool)
        || prefix
            .Method.GetParameters()
            .Any(p =>
                NameOf(prefix, p)
                    is not (InstanceName or OriginalMethodName or OriginalMemberName or StateName)
                && (p.IsOut || p.ParameterType.IsByRef || !p.ParameterType.IsValueType)
            );

    private void EmitCall(InfixPatch patch)
    {
        var bindings = ParametersOf(patch).Select(p => (Parameter: p, To: Bind(patch, p))).ToList();
        Dictionary<bool, LocalBuilder> argumentArrays = [];
        foreach (var (parameter, to) in bindings.Where(b => b.To.Name == ArgsName))
        {
            if (argumentArrays.ContainsKey(to.IsOuter))
            {
                continue;
            }
            if (
                bindings.Exists(b =>
                    b.To.Name == null
                    && b.To.IsOuter == to.IsOuter
                    && b.Parameter.ParameterType.IsByRef
                )
            )
            {
                throw new ArgumentException(
                    $"{patch.Method.FullDescription()} can't have both __args and a ref parameter for an argument, since both would change it."
                );
            }
            argumentArrays[to.IsOuter] = EmitArgumentArray(to.Scope, parameter);
        }
        if (argumentArrays.Count > 1 && Inner.Arguments.Any(a => a.HoldsReference))
        {
            throw new ArgumentException(
                $"{patch.Method.FullDescription()} can't have __args for both methods, since the inner one takes arguments by reference and both could change the same one."
            );
        }

        List<(InfixStorage Storage, LocalBuilder Box)> boxes = [];
        foreach (var (parameter, to) in bindings)
        {
            try
            {
                EmitParameter(parameter, to, argumentArrays, boxes);
            }
            catch (ArgumentException e)
            {
                throw new ArgumentException(
                    $"Parameter {parameter.Name} of {patch.Method.FullDescription()}, for {to.Scope.Description}: {e.Message}",
                    e
                );
            }
        }
        Add(OpCodes.Call, patch.Method);

        foreach (var (isOuter, array) in argumentArrays.Select(a => (a.Key, a.Value)))
        {
            var arguments = (isOuter ? outer : Inner).Arguments;
            for (var i = 0; i < arguments.Length; i++)
            {
                var argument = Actual(arguments[i]);
                _codes.AddRange(
                    argument.StoreValue(
                        new(OpCodes.Ldloc, array),
                        new(OpCodes.Ldc_I4, i),
                        new(OpCodes.Ldelem_Ref),
                        new(OpCodes.Unbox_Any, argument.ValueType)
                    )
                );
            }
        }
        foreach (var (storage, box) in boxes)
        {
            _codes.AddRange(
                storage.StoreValue(
                    new(OpCodes.Ldloc, box),
                    new(OpCodes.Unbox_Any, storage.ValueType)
                )
            );
        }
    }

    private LocalBuilder EmitArgumentArray(InfixScope scope, ParameterInfo parameter)
    {
        if (parameter.ParameterType != typeof(object[]))
        {
            throw new ArgumentException(
                "__args must be an object[] that isn't passed by reference."
            );
        }
        var array = generator.DeclareLocal(typeof(object[]));
        Add(OpCodes.Ldc_I4, scope.Arguments.Length);
        Add(OpCodes.Newarr, typeof(object));
        Add(OpCodes.Stloc, array);
        for (var i = 0; i < scope.Arguments.Length; i++)
        {
            var argument = Actual(scope.Arguments[i]);
            CheckBoxable(argument.ValueType);
            Add(OpCodes.Ldloc, array);
            Add(OpCodes.Ldc_I4, i);
            _codes.AddRange(argument.LoadValue());
            // Does nothing for a class.
            Add(OpCodes.Box, argument.ValueType);
            Add(OpCodes.Stelem_Ref);
        }
        return array;
    }

    private void EmitParameter(
        ParameterInfo parameter,
        Binding to,
        Dictionary<bool, LocalBuilder> argumentArrays,
        List<(InfixStorage Storage, LocalBuilder Box)> boxes
    )
    {
        var type = parameter.ParameterType;
        switch (to.Name)
        {
            case ArgsName:
                Add(OpCodes.Ldloc, argumentArrays[to.IsOuter]);
                break;
            case RunOriginalName:
                CheckValue(typeof(bool), type, canConvert: false);
                Add(OpCodes.Ldloc, _runOriginal);
                break;
            case ExceptionName:
                CheckValue(typeof(Exception), type);
                Add(OpCodes.Ldloc, _exception);
                break;
            case OriginalMethodName:
                EmitMember(
                    to.Scope.Member as MethodBase
                        ?? throw new ArgumentException(
                            "The operation is not a method. Use __originalMember for a field."
                        ),
                    type
                );
                break;
            case OriginalMemberName:
                EmitMember(
                    to.Scope.Member ?? throw new ArgumentException("A constant has no member."),
                    type
                );
                break;
            case InstanceName when to.Storage == null:
                if (type.IsByRef || type.IsValueType)
                {
                    throw new ArgumentException("There is no instance.");
                }
                Add(OpCodes.Ldnull);
                break;
            case FieldPrefix:
                EmitField(to, type);
                break;
            default:
                var storage = to.Storage ?? throw new ArgumentException("There is nothing for it.");
                if (to.Name == ResultName && storage.HoldsReference && !type.IsByRef)
                {
                    throw new ArgumentException("The result is a reference, so this must be one.");
                }
                EmitStorage(Actual(storage), type, boxes);
                break;
        }
    }

    private void EmitStorage(
        InfixStorage storage,
        Type type,
        List<(InfixStorage Storage, LocalBuilder Box)> boxes
    )
    {
        if (!type.IsByRef)
        {
            CheckValue(storage.ValueType, type);
            _codes.AddRange(storage.LoadValue());
            BoxIfNeeded(storage.ValueType, type);
            return;
        }

        var requested = type.GetElementType();
        if (requested == storage.ValueType)
        {
            _codes.Add(storage.LoadReference());
            return;
        }
        if (!storage.ValueType.IsValueType || requested.IsValueType)
        {
            throw Incompatible(storage.ValueType, type);
        }
        CheckValue(storage.ValueType, requested);
        var box = generator.DeclareLocal(requested);
        _codes.AddRange(storage.LoadValue());
        Add(OpCodes.Box, storage.ValueType);
        Add(OpCodes.Stloc, box);
        Add(OpCodes.Ldloca, box);
        boxes.Add((storage, box));
    }

    private void EmitField(Binding to, Type type)
    {
        var field = to.Field!;
        if (type.IsByRef)
        {
            if (type.GetElementType() != field.FieldType)
            {
                throw Incompatible(field.FieldType, type);
            }
        }
        else
        {
            CheckValue(field.FieldType, type);
        }

        if (field.IsStatic)
        {
            Add(type.IsByRef ? OpCodes.Ldsflda : OpCodes.Ldsfld, field);
        }
        else
        {
            var receiver = Actual(
                to.Storage ?? throw new ArgumentException("There is no instance with the field.")
            );
            if (receiver.ValueType.IsValueType)
            {
                _codes.Add(receiver.LoadReference());
            }
            else
            {
                _codes.AddRange(receiver.LoadValue());
            }
            Add(type.IsByRef ? OpCodes.Ldflda : OpCodes.Ldfld, field);
        }
        if (!type.IsByRef)
        {
            BoxIfNeeded(field.FieldType, type);
        }
    }

    private void EmitMember(MemberInfo member, Type type)
    {
        CheckValue(
            member switch
            {
                MethodInfo => typeof(MethodInfo),
                ConstructorInfo => typeof(ConstructorInfo),
                _ => typeof(FieldInfo),
            },
            type
        );
        var isField = member is FieldInfo;
        Add(OpCodes.Ldtoken, member);
        Add(OpCodes.Ldtoken, member.DeclaringType);
        Add(
            OpCodes.Call,
            isField
                ? (
                    (Func<RuntimeFieldHandle, RuntimeTypeHandle, FieldInfo>)
                        FieldInfo.GetFieldFromHandle
                ).Method
                : (
                    (Func<RuntimeMethodHandle, RuntimeTypeHandle, MethodBase>)
                        MethodBase.GetMethodFromHandle
                ).Method
        );
    }

    private void BoxIfNeeded(Type source, Type requested)
    {
        if (source.IsValueType && !requested.IsValueType)
        {
            Add(OpCodes.Box, source);
        }
    }

    private static void CheckValue(Type source, Type requested, bool canConvert = true)
    {
        if (source == requested)
        {
            return;
        }
        if (!canConvert || requested.IsByRef || !requested.IsAssignableFrom(source))
        {
            throw Incompatible(source, requested);
        }
        if (source.IsValueType && !requested.IsValueType)
        {
            CheckBoxable(source);
        }
    }

    private static void CheckBoxable(Type type)
    {
        if (
            type.IsPointer
            || type == typeof(TypedReference)
            || type.GetCustomAttributes(inherit: false)
                .Any(a =>
                    a.GetType().FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute"
                )
        )
        {
            throw new ArgumentException($"{type.FullDescription()} can't be converted to object.");
        }
    }

    private static ArgumentException Incompatible(Type source, Type requested) =>
        new(
            $"The type is {source.FullDescription()}, which can't be used as {requested.FullDescription()}."
        );

    /// <summary>
    /// The variable to use in the instructions for <paramref name="storage"/>.
    /// </summary>
    private InfixStorage Actual(InfixStorage storage) =>
        passed != null && passed.TryGetValue(storage, out var argument) ? argument : storage;

    /// <summary>
    /// The parameters of <paramref name="patch"/>, without the one for the result of a postfix that
    /// returns a new one.
    /// </summary>
    private static IEnumerable<ParameterInfo> ParametersOf(InfixPatch patch) =>
        patch
            .Method.GetParameters()
            .Skip(
                patch.Role == InfixRole.Postfix && patch.Method.ReturnType != typeof(void) ? 1 : 0
            );

    private static Type ElementTypeOf(ParameterInfo parameter) =>
        parameter.ParameterType is { IsByRef: true } type
            ? type.GetElementType()
            : parameter.ParameterType;

    private static bool IsOuter(ParameterInfo parameter) =>
        parameter.IsDefined(typeof(HarmonyOuter), inherit: true);

    private static bool Uses(InfixPatch patch, string name) =>
        ParametersOf(patch).Any(parameter => NameOf(patch, parameter) == name);

    /// <summary>
    /// The name that a parameter refers to. As in Harmony, an attribute on the parameter gives it as
    /// <c>OriginalName</c>, and one on the method or class as <c>NewName</c>, with the parameter's
    /// own name as <c>OriginalName</c>.
    /// </summary>
    private static string NameOf(InfixPatch patch, ParameterInfo parameter)
    {
        var ownName = parameter.Name ?? "";
        var name = parameter.GetCustomAttribute<HarmonyArgument>(inherit: true) is { } argument
            ? argument.OriginalName
            : patch
                .Method.GetCustomAttributes<HarmonyArgument>(inherit: true)
                .Concat(
                    patch.Method.DeclaringType.GetCustomAttributes<HarmonyArgument>(inherit: true)
                )
                .FirstOrDefault(a => a.OriginalName == ownName)
                ?.NewName;
        return name is { Length: > 0 } ? name : ownName;
    }

    private Binding Bind(InfixPatch patch, ParameterInfo parameter)
    {
        var isOuter = IsOuter(parameter);
        var scope = isOuter ? outer : Inner;
        var name = NameOf(patch, parameter);
        if (
            parameter.GetCustomAttribute<HarmonyArgument>(inherit: true) is
            { OriginalName: null or "", Index: >= 0 and var renamed }
        )
        {
            return Argument(renamed);
        }
        switch (name)
        {
            case InstanceName:
                return new(name, scope, isOuter, scope.Receiver);
            case ArgsName:
            case OriginalMemberName:
            case OriginalMethodName:
                return new(name, scope, isOuter);
            case ResultName:
            case RunOriginalName:
            case ExceptionName:
            case StateName:
            case ResultRefName:
                break;
            default:
                if (name.StartsWith(FieldPrefix, StringComparison.Ordinal))
                {
                    var field = FindField(scope, name[FieldPrefix.Length..]);
                    return new(
                        FieldPrefix,
                        scope,
                        isOuter,
                        field.IsStatic ? null : scope.Receiver,
                        field
                    );
                }
                if (name.StartsWith(LocalPrefix, StringComparison.Ordinal))
                {
                    return isOuter
                        ? new(
                            LocalPrefix,
                            scope,
                            isOuter,
                            rewriter.GetOuterLocal(patch, name, ElementTypeOf(parameter))
                        )
                        : throw new ArgumentException($"{name} requires [HarmonyOuter].");
                }
                return Argument(
                    name.StartsWith(IndexPrefix, StringComparison.Ordinal)
                    && int.TryParse(
                        name[IndexPrefix.Length..],
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out var index
                    )
                        ? index
                        : Array.IndexOf(scope.ParameterNames, name)
                );
        }

        return name switch
        {
            _ when isOuter => throw new NotSupportedException(
                $"{name} can't be used with [HarmonyOuter]."
            ),
            ResultRefName => throw new NotSupportedException(
                $"{name} is not supported on this RimWorld version."
            ),
            ExceptionName when patch.Role != InfixRole.Finalizer => throw new ArgumentException(
                $"{name} can only be used in a finalizer."
            ),
            ResultName when operation.ReturnType == typeof(void) => throw new ArgumentException(
                $"{scope.Description} has no result."
            ),
            ResultName => new(name, scope, isOuter, _result),
            StateName => new(
                name,
                scope,
                isOuter,
                _states.TryGetValue(patch.Method.DeclaringType, out var state) ? state : null
            ),
            _ => new(name, scope, isOuter),
        };

        Binding Argument(int index)
        {
            return index >= 0 && index < scope.Arguments.Length
                ? new(null, scope, isOuter, scope.Arguments[index])
                : throw new ArgumentException(
                    $"{patch.Method.FullDescription()} has the parameter {parameter.Name}, but {scope.Description} has none like it."
                );
        }
    }

    private static FieldInfo FindField(InfixScope scope, string name)
    {
        var field =
            scope.DeclaringType == null ? null
            : name.Length > 0 && name.All(char.IsDigit)
                ? AccessTools.DeclaredField(
                    scope.DeclaringType,
                    int.Parse(name, CultureInfo.InvariantCulture)
                )
            : AccessTools.Field(scope.DeclaringType, name);
        return field
            ?? throw new ArgumentException(
                $"{scope.DeclaringType?.FullDescription() ?? "A constant"} has no field {name}."
            );
    }

    private void Add(OpCode opcode, object? operand = null) => _codes.Add(new(opcode, operand));

    private void Mark(Label label)
    {
        CodeInstruction nop = new(OpCodes.Nop);
        nop.labels.Add(label);
        _codes.Add(nop);
    }

    private void Block(ExceptionBlockType type)
    {
        CodeInstruction nop = new(OpCodes.Nop);
        nop.blocks.Add(
            new(type, type == ExceptionBlockType.BeginCatchBlock ? typeof(Exception) : null)
        );
        _codes.Add(nop);
    }
}
#endif
