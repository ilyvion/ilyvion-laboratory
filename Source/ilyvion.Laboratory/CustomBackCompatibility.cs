using System.Xml;

namespace ilyvion.Laboratory;

[SinceVersion(0, 5, 0)]
public delegate Type? GetBackCompatibleType(Type baseType, string providedClassName, XmlNode node);

[SinceVersion(0, 5, 0)]
public static partial class CustomBackCompatibility
{
    internal static Dictionary<Type, Type> TypeReplacements = [];
    internal static Dictionary<string, Type> ProvidedClassNameReplacements = [];
    internal static List<GetBackCompatibleType> CustomReplacements = [];

    [SinceVersion(0, 5, 0)]
    public static void RegisterBaseTypeReplacement(Type baseType, Type newBaseType)
    {
        if (TypeReplacements.ContainsKey(baseType))
        {
            Logger.LogWarning(
                $"A base type replacement for '{baseType}' is already registered; overwriting it."
            );
        }
        TypeReplacements[baseType] = newBaseType;
    }

    [SinceVersion(0, 5, 0)]
    public static void RegisterProvidedClassNameReplacement(string providedClassName, Type newType)
    {
        if (ProvidedClassNameReplacements.ContainsKey(providedClassName))
        {
            Logger.LogWarning(
                $"A provided class name replacement for '{providedClassName}' is already "
                    + "registered; overwriting it."
            );
        }
        ProvidedClassNameReplacements[providedClassName] = newType;
    }

    [SinceVersion(0, 5, 0)]
    public static void RegisterCustomReplacement(GetBackCompatibleType customReplacement) =>
        CustomReplacements.Add(customReplacement);

    [SinceVersion(0, 5, 0)]
    public static void RegisterBaseTypeDummy(Type baseType) =>
        RegisterBaseTypeReplacement(baseType, typeof(ExposableDummy));

    [SinceVersion(0, 5, 0)]
    public static void RegisterProvidedClassNameDummy(string providedClassName) =>
        RegisterProvidedClassNameReplacement(providedClassName, typeof(ExposableDummy));
}
