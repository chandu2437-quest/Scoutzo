using System.Reflection;
using BingeRadar.BuildingBlocks.Modules;

namespace BingeRadar.ArchitectureTests;

/// <summary>
/// Guards the rules that keep modules independent. If one of these fails, a module is reaching
/// into another module's internals: depend on its *.Contracts project instead.
/// </summary>
public class ModuleBoundaryTests
{
    private const string ModulePrefix = "BingeRadar.Modules.";

    private static readonly IReadOnlyList<Assembly> AllAssemblies = LoadSolutionAssemblies();

    private static bool IsModuleAssembly(string name) => name.StartsWith(ModulePrefix) && !name.EndsWith(".Contracts");
    private static bool IsContractsAssembly(string name) => name.StartsWith(ModulePrefix) && name.EndsWith(".Contracts");

    public static TheoryData<string> ModuleAssemblies() =>
        [.. AllAssemblies.Select(a => a.GetName().Name!).Where(IsModuleAssembly)];

    public static TheoryData<string> ContractsAssemblies() =>
        [.. AllAssemblies.Select(a => a.GetName().Name!).Where(IsContractsAssembly)];

    [Theory]
    [MemberData(nameof(ModuleAssemblies))]
    public void Module_does_not_reference_another_modules_implementation(string moduleName)
    {
        var offending = References(moduleName).Where(IsModuleAssembly).ToList();

        Assert.True(offending.Count == 0,
            $"{moduleName} references {string.Join(", ", offending)}. Reference the *.Contracts project instead.");
    }

    [Theory]
    [MemberData(nameof(ContractsAssemblies))]
    public void Contracts_only_depend_on_shared_kernel_and_other_contracts(string contractsName)
    {
        var offending = References(contractsName)
            .Where(r => r.StartsWith("BingeRadar.") && r != "BingeRadar.SharedKernel" && !IsContractsAssembly(r))
            .ToList();

        Assert.True(offending.Count == 0,
            $"{contractsName} references {string.Join(", ", offending)}. Contracts must stay implementation-free.");
    }

    [Theory]
    [MemberData(nameof(ModuleAssemblies))]
    public void Module_has_exactly_one_IModule_named_after_its_schema(string moduleName)
    {
        var assembly = AllAssemblies.Single(a => a.GetName().Name == moduleName);
        var moduleTypes = assembly.GetTypes().Where(t => typeof(IModule).IsAssignableFrom(t) && !t.IsAbstract).ToList();

        var moduleType = Assert.Single(moduleTypes);
        var instance = (IModule)Activator.CreateInstance(moduleType)!;
        Assert.Equal(moduleName[ModulePrefix.Length..].ToLowerInvariant(), instance.Name);
    }

    [Fact]
    public void Every_module_is_registered_in_the_host()
    {
        var hostReferences = References("BingeRadar.Api").Where(IsModuleAssembly).Order().ToList();
        var allModules = AllAssemblies.Select(a => a.GetName().Name!).Where(IsModuleAssembly).Order().ToList();

        Assert.NotEmpty(allModules);
        Assert.Equal(allModules, hostReferences);
    }

    [Fact]
    public void Shared_kernel_has_no_BingeRadar_dependencies()
    {
        Assert.DoesNotContain(References("BingeRadar.SharedKernel"), r => r.StartsWith("BingeRadar."));
    }

    private static IEnumerable<string> References(string assemblyName) =>
        AllAssemblies.Single(a => a.GetName().Name == assemblyName)
            .GetReferencedAssemblies()
            .Select(r => r.Name!);

    private static List<Assembly> LoadSolutionAssemblies()
    {
        var dir = AppContext.BaseDirectory;
        return Directory.GetFiles(dir, "BingeRadar.*.dll")
            .Where(f => !Path.GetFileName(f).Contains("Tests"))
            .Select(Assembly.LoadFrom)
            .ToList();
    }
}
