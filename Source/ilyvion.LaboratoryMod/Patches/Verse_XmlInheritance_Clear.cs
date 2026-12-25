namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(XmlInheritance), nameof(XmlInheritance.Clear))]
internal static class Verse_XmlInheritance_Clear
{
    private static void Postfix()
    {
        Verse_XmlInheritance_TryRegister.allRegisteredNodes.Clear();
        Verse_XmlInheritance_TryRegister.inheritanceNodes.Clear();
    }
}
