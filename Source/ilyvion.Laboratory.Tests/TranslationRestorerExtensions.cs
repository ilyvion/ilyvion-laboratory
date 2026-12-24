// TranslationRestorerExtensions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Tests;

internal static class TranslationRestorerExtensions
{
    /// <summary>
    /// Makes the active language translate <paramref name="key"/> as <paramref name="value"/> until
    /// <paramref name="restorer"/> is disposed.
    /// </summary>
    public static void SetTranslation(this StateRestorer restorer, string key, string value)
    {
        var translations = LanguageDatabase.activeLanguage.keyedReplacements;
        var hadOriginal = translations.TryGetValue(key, out var original);
        restorer.OnDispose(() =>
        {
            if (hadOriginal)
            {
                translations[key] = original;
            }
            else
            {
                _ = translations.Remove(key);
            }
        });
        translations[key] = new LoadedLanguage.KeyedReplacement { key = key, value = value };
    }
}
