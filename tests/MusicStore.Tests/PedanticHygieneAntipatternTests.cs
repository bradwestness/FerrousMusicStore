using System.Collections.Immutable;
using Ferrous;
using Ferrous.Testing;
using Xunit;

namespace MusicStore.Tests;

/// <summary>
/// Chapter 11 (TRPL Ch. 12 &amp; 14 — Production Web, Pedantic Hygiene &amp; Tooling):
/// Proves Ferrous 3.x pedantic guardrails for format-string mismatches (<c>FE0443</c>),
/// culture-dependent parsing (<c>FE0444</c>), ambient wall-clock reads (<c>FE0445</c>),
/// and reflection-based JSON serialization (<c>FE0446</c>).
/// </summary>
public sealed class PedanticHygieneAntipatternTests
{
    [Fact]
    public void FormatStringArityMismatchFailsWithFE0443()
    {
        const string badCode = """
            using System.Globalization;

            public static class Broken
            {
                public static string Bad(int id) =>
                    string.Format(CultureInfo.InvariantCulture, "Order {0} for album {1}", id);
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.FormatStringMismatch);
    }

    [Fact]
    public void CultureDependentParseFailsWithFE0444()
    {
        const string badCode = """
            public static class Broken
            {
                public static decimal Bad(string price) => decimal.Parse(price);
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.CultureDependentFormatting);
    }

    [Fact]
    public void AmbientDateTimeUtcNowFailsWithFE0445()
    {
        const string badCode = """
            using System;

            public static class Broken
            {
                public static bool IsExpired(DateTime expiresUtc) => DateTime.UtcNow > expiresUtc;
            }
            """;

        CompileAssert.Fails(badCode, FerrousDiagnostics.AmbientClockAccess);
    }

    [Fact]
    public void ReflectionJsonSerializerFailsWithFE0446()
    {
        const string badCode = """
            using System.Text.Json;

            public sealed record Payload(int Id);

            public static class Broken
            {
                public static string Bad(Payload payload) => JsonSerializer.Serialize(payload);
            }
            """;

        var options = new CompileAssertOptions
        {
            GlobalAnalyzerConfigOptions = ImmutableDictionary<string, string>.Empty
                .Add("build_property.PublishAot", "true"),
        };

        CompileAssert.Fails(badCode, options, FerrousDiagnostics.ReflectionJsonSerialization);
    }
}
