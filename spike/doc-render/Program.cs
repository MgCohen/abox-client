using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ABox.Morph;
using DocRender;
using DocRender.Catalog;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The doc-engine catalog — parsed once from the ABox.Api package (the published server contract) and
// used to derive the parser's block/doctype resolvers. Loaded here, before any component renders, so a
// missing/trimmed resource fails loud at startup.
var catalog = DocCatalogProvider.Load();
BlockCatalog.LoadFrom(catalog);
DoctypeCatalog.LoadFrom(catalog);
builder.Services.AddSingleton(catalog);

// Fetch the bundled sample docs from wwwroot (stand-in for the server doc endpoint).
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddMorph();

var host = builder.Build();
await host.Services.DetectReducedMotionAsync();
await host.RunAsync();
