using OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

// One disposable PostgreSQL database and one API host for the whole assembly. Tests run
// sequentially because some advance the shared test clock.
[assembly: AssemblyFixture(typeof(AccountsTestApp))]
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
