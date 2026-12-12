using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

// One disposable PostgreSQL database and one API host for the whole assembly. Tests run sequentially
// (shared clock and media-storage fake); concurrency tests start their own competing operations.
[assembly: AssemblyFixture(typeof(CatalogTestApp))]
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
