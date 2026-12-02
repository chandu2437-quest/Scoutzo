# Scoutzo.Modules.Analytics.Contracts

Public contracts of the **Analytics** module. Put here only what other modules need:
query/command interfaces, DTOs and integration events. No EF Core, no ASP.NET, no implementation.
Keep them remote-ready: async methods only (no properties), records/enums for data (tests/Scoutzo.ArchitectureTests/ContractTests.cs).
Implement them in the module's Managers.
