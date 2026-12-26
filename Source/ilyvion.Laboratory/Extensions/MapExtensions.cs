// MapExtensions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

/// <summary>Extension methods for <see cref="Map"/>.</summary>
[SinceVersion(0, 37, 0)]
public static class MapExtensions
{
    /// <summary>
    /// Gets a component of a map like <see cref="Map.GetComponent{T}()"/>, which searches the list of
    /// all the map's components each time. This remembers the last component it found for each
    /// <typeparamref name="T"/>, so it only searches when it is called for another map than the last
    /// time.
    /// </summary>
    /// <remarks>
    /// Don't use it for a component that is removed from its map or replaced while the map is in use,
    /// since it can still return the old one.
    /// </remarks>
    /// <typeparam name="T">The type of the component.</typeparam>
    /// <param name="map">The map to get the component of.</param>
    /// <returns>the component, or <see langword="null"/> if the map has none of that type</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
    [SinceVersion(0, 37, 0)]
    public static T? GetCachedComponent<T>(this Map map)
        where T : MapComponent
    {
        ArgumentNullException.ThrowIfNull(map);

        return MapComponentCache<T>.Instance.Get(map);
    }
}
