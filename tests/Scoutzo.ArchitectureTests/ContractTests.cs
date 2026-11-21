using System.Reflection;

namespace Scoutzo.ArchitectureTests;

/// <summary>
/// Contracts are what other modules call. Keeping them "remote-ready" means any module can later move to its own service
/// with an HTTP or gRPC client behind the same interface (docs/architecture.md): every operation is async, there are no
/// properties to read synchronously, and data crosses as plain records and enums.
/// </summary>
public class ContractTests
{
    private static readonly IReadOnlyList<Assembly> Contracts =
        [.. Directory.GetFiles(AppContext.BaseDirectory, "Scoutzo.Modules.*.Contracts.dll").Select(System.Reflection.Assembly.LoadFrom)];

    public static TheoryData<string> ContractNames() => [.. Contracts.Select(a => a.GetName().Name!)];

    [Theory]
    [MemberData(nameof(ContractNames))]
    public void Interface_members_are_async_methods(string contracts)
    {
        var problems = new List<string>();
        foreach (var type in Assembly(contracts).GetExportedTypes().Where(t => t.IsInterface))
        {
            problems.AddRange(type.GetProperties().Select(p => $"{type.Name}.{p.Name} is a property (make it an async method)"));
            problems.AddRange(type.GetMethods()
                .Where(m => !m.IsSpecialName && !IsAsync(m.ReturnType))
                .Select(m => $"{type.Name}.{m.Name} returns {m.ReturnType.Name} (return Task or ValueTask)"));
        }

        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    [Theory]
    [MemberData(nameof(ContractNames))]
    public void Types_are_interfaces_records_enums_or_constants(string contracts)
    {
        var problems = Assembly(contracts).GetExportedTypes()
            .Where(t => !(t.IsInterface || t.IsEnum || IsRecord(t) || IsConstantsClass(t)))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(problems.Count == 0, $"Use interfaces, records, enums or static classes of constants: {string.Join(", ", problems)}");
    }

    private static bool IsAsync(Type type) =>
        type == typeof(Task) || type == typeof(ValueTask)
        || (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(Task<>) || type.GetGenericTypeDefinition() == typeof(ValueTask<>)));

    /// <summary>Records get a compiler-generated <c>&lt;Clone&gt;$</c> method (classes) or <c>PrintMembers</c> (structs).</summary>
    private static bool IsRecord(Type type) =>
        type.GetMethod("<Clone>$") is not null
        || type.GetMethod("PrintMembers", BindingFlags.Instance | BindingFlags.NonPublic) is not null;

    private static bool IsConstantsClass(Type type) =>
        type is { IsClass: true, IsAbstract: true, IsSealed: true } // static class
        && type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Length == 0
        && type.GetFields(BindingFlags.Public | BindingFlags.Static).All(f => f.IsLiteral);

    private static Assembly Assembly(string name) => Contracts.Single(a => a.GetName().Name == name);
}
