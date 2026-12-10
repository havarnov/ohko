using System;
using System.Collections.Generic;
using nkast.Aether.Physics2D.Dynamics;

namespace Ohko.Core;

/// <summary>All playable heroes (personas). Add new ones here.</summary>
public static class HeroRoster
{
    private static readonly Dictionary<string, Func<World, Hero>> Factories = new()
    {
        ["Karate"] = world => new Karate(world),
    };

    public static IEnumerable<string> Names => Factories.Keys;

    public static Hero Create(string name, World world) =>
        Factories.TryGetValue(name, out var factory)
            ? factory(world)
            : throw new ArgumentException($"Unknown hero '{name}'.", nameof(name));
}
