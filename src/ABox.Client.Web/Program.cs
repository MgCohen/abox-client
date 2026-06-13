using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ABox.Morph;
using ABox.Client.Ui.Api;
using ABox.Client.Web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// In dev the WASM DevServer is a different origin than the ABox server, so HostBaseAddress
// (from appsettings.json) points at the Host. If the Host ever serves this bundle itself,
// drop the override and same-origin BaseAddress takes over.
var hostBase = builder.Configuration["HostBaseAddress"]
               ?? builder.HostEnvironment.BaseAddress;

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(hostBase) });
builder.Services.AddScoped<AboxApiClient>();

builder.Services.AddMorph(o => { o.LoadTimeout = 1500; o.SwapDelay = 0; });

var host = builder.Build();
await host.Services.DetectReducedMotionAsync();
await host.RunAsync();
