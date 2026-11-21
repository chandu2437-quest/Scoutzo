using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests;

/// <summary>
/// The API speaks DTOs only: no endpoint accepts or returns a business object, anywhere in the shape (members, lists,
/// pages). Business objects stay inside the modules (docs/architecture.md).
/// </summary>
public class ApiShapeTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public void No_endpoint_exposes_a_business_object()
    {
        factory.CreateClient().Dispose(); // start the host so endpoints are built
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        var leaks = new SortedSet<string>();
        var checkedTypes = 0;
        foreach (var endpoint in endpoints)
        {
            var name = endpoint.DisplayName ?? "?";
            var types = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().Select(m => m.Type)
                .Concat(endpoint.Metadata.OfType<IAcceptsMetadata>().Select(m => m.RequestType))
                .OfType<Type>();
            foreach (var type in types)
            {
                checkedTypes++;
                foreach (var t in Walk(type, []))
                {
                    if (t.Namespace?.EndsWith(".BusinessObjects", StringComparison.Ordinal) == true)
                    {
                        leaks.Add($"{name}: {t.FullName}");
                    }
                }
            }
        }

        Assert.True(checkedTypes > 50, "Expected to inspect the API's request and response types.");
        Assert.True(leaks.Count == 0, "Use a DTO from Endpoints/Dtos instead:\n" + string.Join("\n", leaks));
    }

    /// <summary>The type, its generic arguments and element types, and its public properties' types, recursively.</summary>
    private static IEnumerable<Type> Walk(Type type, HashSet<Type> seen)
    {
        if (!seen.Add(type) || type.IsPrimitive || type == typeof(string))
        {
            yield break;
        }

        yield return type;
        var inner = type.IsArray ? [type.GetElementType()!] : type.IsGenericType ? type.GetGenericArguments() : [];
        foreach (var t in inner.SelectMany(i => Walk(i, seen)))
        {
            yield return t;
        }

        if (type.Namespace?.StartsWith("Scoutzo", StringComparison.Ordinal) == true)
        {
            foreach (var t in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).SelectMany(p => Walk(p.PropertyType, seen)))
            {
                yield return t;
            }
        }
    }
}
