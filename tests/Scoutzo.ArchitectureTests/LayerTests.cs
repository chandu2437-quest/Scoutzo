using System.Reflection;
using System.Runtime.CompilerServices;
using NetArchTest.Rules;
using Scoutzo.BuildingBlocks.Modules;

namespace Scoutzo.ArchitectureTests;

/// <summary>
/// The layers inside every module (docs/architecture.md):
/// Endpoints → Managers → Repositories / ExternalServices, with BusinessObjects shared and DataObjects private to Repositories.
/// If one of these fails, code is in the wrong layer: move it, don't loosen the rule.
/// </summary>
public class LayerTests
{
    private const string ModulePrefix = "Scoutzo.Modules.";

    /// <summary>Every module type lives in one of these (or is the module class at the root).</summary>
    private static readonly string[] Layers = ["Endpoints", "Managers", "BusinessObjects", "DataObjects", "Repositories", "ExternalServices"];

    /// <summary>
    /// ASP.NET Core Identity is the account store: its UserManager/SignInManager work with the user row type, so the Users
    /// managers may use that one data object (and only that one).
    /// </summary>
    private static readonly string[] DataObjectsManagersMayUse = ["Scoutzo.Modules.Users.DataObjects.ScoutzoUser"];

    private const string EfCore = "Microsoft.EntityFrameworkCore";

    private static readonly IReadOnlyList<Assembly> Modules = LoadModules();

    public static TheoryData<string> ModuleNames() => [.. Modules.Select(a => a.GetName().Name!)];

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Every_type_is_in_a_layer(string module)
    {
        var misplaced = Assembly(module).GetTypes()
            .Where(t => !IsGenerated(t) && !typeof(IModule).IsAssignableFrom(t))
            .Where(t => !Layers.Any(layer => (t.Namespace ?? "").StartsWith($"{module}.{layer}", StringComparison.Ordinal)))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(misplaced.Count == 0, $"Put these in {string.Join(", ", Layers)}: {string.Join(", ", misplaced)}");
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Endpoints_only_talk_to_managers(string module) =>
        AssertNoDependency(module, "Endpoints", [Layer(module, "Repositories"), Layer(module, "DataObjects"), Layer(module, "ExternalServices"), EfCore]);

    /// <summary>The API's shapes (Endpoints/Dtos) are plain records: no business objects or anything deeper leaks into them.</summary>
    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Dtos_never_expose_business_objects(string module) =>
        AssertNoDependency(module, "Endpoints.Dtos",
            [EfCore, Layer(module, "BusinessObjects"), Layer(module, "Managers"), Layer(module, "Repositories"), Layer(module, "DataObjects"), Layer(module, "ExternalServices")]);

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Managers_never_touch_the_database_or_data_objects(string module) =>
        AssertNoDependency(module, "Managers", [EfCore, Layer(module, "Endpoints"), .. DataObjectTypes(module).Except(DataObjectsManagersMayUse)]);

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Business_objects_depend_on_no_other_layer(string module) =>
        AssertNoDependency(module, "BusinessObjects",
            [EfCore, Layer(module, "Endpoints"), Layer(module, "Managers"), Layer(module, "Repositories"), Layer(module, "DataObjects"), Layer(module, "ExternalServices")]);

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Data_objects_are_plain_rows(string module) =>
        AssertNoDependency(module, "DataObjects",
            [Layer(module, "Endpoints"), Layer(module, "Managers"), Layer(module, "Repositories"), Layer(module, "ExternalServices")]);

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Repositories_do_not_call_up_or_out(string module) =>
        AssertNoDependency(module, "Repositories", [Layer(module, "Endpoints"), Layer(module, "Managers"), Layer(module, "ExternalServices")]);

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void External_services_only_talk_to_the_outside_world(string module) =>
        AssertNoDependency(module, "ExternalServices",
            [EfCore, Layer(module, "Endpoints"), Layer(module, "Managers"), Layer(module, "Repositories"), Layer(module, "DataObjects")]);

    /// <summary>Other modules' calls land in managers, where the business rules are.</summary>
    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Contract_implementations_are_managers(string module)
    {
        var contracts = $"{module}.Contracts";
        var wrong = Assembly(module).GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && !IsGenerated(t))
            .Where(t => t.GetInterfaces().Any(i => i.Namespace == contracts))
            .Where(t => !(t.Namespace ?? "").StartsWith(Layer(module, "Managers"), StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(wrong.Count == 0, $"Implement {contracts} interfaces in Managers: {string.Join(", ", wrong)}");
    }

    private static void AssertNoDependency(string module, string layer, string[] forbidden)
    {
        if (forbidden.Length == 0)
        {
            return;
        }

        var result = Types.InAssembly(Assembly(module))
            .That().ResideInNamespace(Layer(module, layer))
            .ShouldNot().HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"{layer} in {module} must not depend on {string.Join(", ", forbidden)}. Offending: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    private static string Layer(string module, string layer) => $"{module}.{layer}";

    private static IEnumerable<string> DataObjectTypes(string module) =>
        Assembly(module).GetTypes()
            .Where(t => !IsGenerated(t) && t.Namespace == Layer(module, "DataObjects"))
            .Select(t => t.FullName!);

    private static bool IsGenerated(Type t) =>
        t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) || t.FullName!.Contains('<') || t.Name.StartsWith("<", StringComparison.Ordinal)
        || t.Namespace is null || t.FullName.StartsWith("Microsoft.", StringComparison.Ordinal) || t.FullName.StartsWith("System.", StringComparison.Ordinal);

    private static Assembly Assembly(string module) => Modules.Single(a => a.GetName().Name == module);

    private static List<Assembly> LoadModules() =>
        [.. Directory.GetFiles(AppContext.BaseDirectory, $"{ModulePrefix}*.dll")
            .Where(f => !Path.GetFileName(f).Contains(".Contracts"))
            .Select(System.Reflection.Assembly.LoadFrom)];
}
